using System.Text.Json;
using System.Text.Json.Nodes;
using AstraFlow.Messaging;
using AstraFlow.Outbox;
using AstraFlow.Outbox.EntityFrameworkCore;
using AstraFlow.Scheduling;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AstraFlow.Workflows.Tests;

public sealed class WorkflowTests : IDbContextFactory<WorkflowTests.Database>, IAsyncLifetime
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("af-workflows-");
    private readonly Clock clock = new();
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);
    private string PathName => Path.Combine(root.FullName, "partition.json");

    public Database CreateDbContext() => new(new DbContextOptionsBuilder<Database>()
        .UseSqlite($"Data Source={Path.Combine(root.FullName, "state.db")};Pooling=False").Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync()
    {
        root.Delete(true);
        return Task.CompletedTask;
    }

    private IMessageStore<string> Open(bool relational) => relational
        ? new EfMessageStore<Database, string>(this, "partition", clock)
        : new FileMessageStore<string>(PathName, clock);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TransitionSurvivesRestartAndReplaysExactlyOneStagedDelivery(bool relational)
    {
        var id = Guid.NewGuid();
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "A", new("batch",
            new Dictionary<string, string> { ["region"] = "west" }));
        Workflow<Counter, string, string> Create() => new(Open(relational), message => message,
            (_, item) => new(new Counter(1), true, [new(new(id, "ok", item.Metadata), clock.Now + Lease)]),
            item => item.Message);
        Assert.True(await Create().ApplyAsync(delivery));
        Assert.False(await Create().ApplyAsync(delivery));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Create().ApplyAsync(new(delivery.MessageId, "B")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Create().ApplyAsync(new(Guid.NewGuid(), "A")));
        var snapshot = await Open(relational).ReadAsync<Counter>("A", delivery.MessageId, "A");
        Assert.True(snapshot.Completed && snapshot.Duplicate);
        Assert.Equal(new Counter(1), snapshot.State);
        Assert.Equal(1, snapshot.Version);
        var scheduler = new MessageScheduler<string>(Open(relational), clock);
        var receiver = new Sink(item =>
        {
            Assert.Equal("batch", item.Metadata.CorrelationId);
            Assert.Equal("west", item.Metadata.Headers["region"]);
            Assert.Equal("ok", item.Message);
            Assert.Equal(id, item.MessageId);
            return Task.CompletedTask;
        });
        Assert.Equal(DispatchOutcome.Idle, await scheduler.DispatchAsync(receiver, Lease));
        clock.Now += Lease;
        Assert.Equal(DispatchOutcome.Published, await scheduler.DispatchAsync(receiver, Lease));
        Assert.Equal(DispatchOutcome.Idle, await Open(relational).DispatchAsync(receiver, Lease));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedTransitionDoesNotWriteReceiptOrPartialOutput(bool relational)
    {
        var id = Guid.NewGuid();
        var output = new PendingMessage<string>(new(Guid.NewGuid(), "value"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Open(relational).CommitAsync("key", id, "event", 0,
            new Counter(1), false, [output, output]));
        Assert.False((await Open(relational).ReadAsync<Counter>("key", id, "event")).Duplicate);
        Assert.Equal(DispatchOutcome.Idle, await Open(relational).DispatchAsync(new Sink(_ => throw new Exception()), Lease));
        Assert.Equal(CommitOutcome.Committed, await Open(relational).CommitAsync("key", id, "event", 0,
            new Counter(1), false, [output]));
        Assert.Equal(CommitOutcome.Conflict, await Open(relational).CommitAsync("key", Guid.NewGuid(), "next", 0,
            new Counter(2), false, []));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Open(relational).ReadAsync<Counter>("key", id, "conflict"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SeparateWritersDoNotLoseUpdatesOrDoubleCountReplays(bool relational)
    {
        Workflow<Counter, string, string> Create() => new(Open(relational), _ => "key",
            (state, _) => new(new Counter((state?.Value ?? 0) + 1)));
        var shared = new MessageDelivery<string>(Guid.NewGuid(), "first");
        var tasks = Enumerable.Range(0, 6).Select(i => Task.Run(() => Create().ApplyAsync(
            i < 3 ? shared : new(Guid.NewGuid(), "next"))));
        var results = await Task.WhenAll(tasks);
        Assert.Equal(4, results.Count(value => value));
        var state = await Open(relational).ReadAsync<Counter>("key", Guid.NewGuid(), "unused");
        Assert.Equal(new Counter(4), state.State);
        Assert.Equal(4, state.Version);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedPublishIsRetriedAfterExpiryAndStaleOwnerCannotAcknowledge(bool relational)
    {
        var id = Guid.NewGuid();
        var first = Open(relational);
        var second = Open(relational);
        Assert.True(await first.EnqueueAsync(new(id, "value")));
        await Assert.ThrowsAsync<TimeoutException>(() => first.DispatchAsync(new Sink(_ => throw new TimeoutException()), Lease));
        Assert.False(await second.CancelAsync(id));
        var receiver = new Sink(item => { Assert.Equal(id, item.MessageId); return Task.CompletedTask; });
        Assert.Equal(DispatchOutcome.Idle, await second.DispatchAsync(receiver, Lease));
        clock.Now += Lease;
        var stale = await first.DispatchAsync(new Sink(async _ =>
        {
            clock.Now += Lease;
            Assert.Equal(DispatchOutcome.Published, await second.DispatchAsync(receiver, Lease));
        }), Lease);
        Assert.Equal(DispatchOutcome.LeaseLost, stale);
        Assert.False(await first.EnqueueAsync(new(id, "value")));
        Assert.Equal(DispatchOutcome.Idle, await second.DispatchAsync(receiver, Lease));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelBeforeClaimPreservesIdempotencyAndHonorsDeadlines(bool relational)
    {
        var scheduler = new MessageScheduler<string>(Open(relational), clock);
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "later");
        Assert.True(await scheduler.DelayAsync(delivery, Lease));
        var due = clock.Now + Lease;
        Assert.False(await scheduler.ScheduleAsync(delivery, due.ToOffset(TimeSpan.FromHours(2))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.ScheduleAsync(delivery, due + Lease));
        Assert.True(await scheduler.CancelAsync(delivery.MessageId));
        Assert.False(await scheduler.CancelAsync(delivery.MessageId));
        Assert.False(await scheduler.ScheduleAsync(delivery, due));
        clock.Now = due;
        Assert.Equal(DispatchOutcome.Idle, await scheduler.DispatchAsync(new Sink(_ => throw new Exception()), Lease));
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scheduler.DelayAsync(delivery, Lease, stop.Token));
    }

    [Fact]
    public async Task WindowsSnapshotReadersCanOverlapButReplacementWaits()
    {
        if (!OperatingSystem.IsWindows()) return;
        var store = Open(false);
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "scheduled");
        Assert.True(await store.EnqueueAsync(delivery, clock.Now + Lease));
        using (File.Open(PathName + ".lock", FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(DispatchOutcome.Idle, await store.DispatchAsync(new Sink(_ => throw new Exception()), Lease));
            using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CancelAsync(delivery.MessageId, stop.Token));
            Assert.False(File.Exists(PathName + ".gate"));
        }
        Assert.True(await store.CancelAsync(delivery.MessageId));
    }

    [Fact]
    public async Task LeftoverWriterHintDoesNotBlockOrGetOverwritten()
    {
        var marker = PathName + ".gate";
        await File.WriteAllTextAsync(marker, "existing");
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "scheduled");
        var store = Open(false);
        Assert.True(await store.EnqueueAsync(delivery, clock.Now + Lease));
        Assert.True(await store.CancelAsync(delivery.MessageId));
        Assert.Equal("existing", await File.ReadAllTextAsync(marker));
    }

    [Fact]
    public async Task WindowsSnapshotReadHonorsCancellationWhileWriterOwnsPartition()
    {
        if (!OperatingSystem.IsWindows()) return;
        var store = Open(false);
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "scheduled");
        Assert.True(await store.EnqueueAsync(delivery, clock.Now + Lease));
        using (File.Open(PathName + ".lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            using var stop = new CancellationTokenSource();
            var read = store.DispatchAsync(new Sink(_ => throw new Exception()), Lease, stop.Token);
            stop.CancelAfter(TimeSpan.FromMilliseconds(200));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        }
        Assert.True(await store.CancelAsync(delivery.MessageId));
    }

    [Fact]
    public async Task FileCancellationRacingDispatchHasOnlyOneWinnerAfterReopening()
    {
        var writer = new MessageScheduler<string>(Open(false), clock);
        var reader = new MessageScheduler<string>(Open(false), clock);
        for (var index = 0; index < 32; index++)
        {
            var delivery = new MessageDelivery<string>(Guid.NewGuid(), "due");
            Assert.True(await writer.ScheduleAsync(delivery, clock.Now));
            var calls = 0;
            var sink = new Sink(item =>
            {
                Assert.Equal(delivery.MessageId, item.MessageId);
                calls++;
                return Task.CompletedTask;
            });
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<bool> Cancel()
            {
                await start.Task;
                return await writer.CancelAsync(delivery.MessageId);
            }
            async Task<DispatchOutcome> Dispatch()
            {
                await start.Task;
                return await reader.DispatchAsync(sink, Lease);
            }
            var cancel = Cancel();
            var dispatch = Dispatch();
            start.SetResult();
            await Task.WhenAll(cancel, dispatch);
            var cancelled = await cancel;
            Assert.Equal(cancelled ? DispatchOutcome.Idle : DispatchOutcome.Published, await dispatch);
            var reopened = Open(false);
            Assert.False(await reopened.EnqueueAsync(delivery, clock.Now));
            Assert.Equal(DispatchOutcome.Idle, await reopened.DispatchAsync(sink, Lease));
            Assert.Equal(cancelled ? 0 : 1, calls);
        }
    }

    [Theory]
    [InlineData("States")]
    [InlineData("Receipts")]
    [InlineData("Pending")]
    [InlineData("Deliveries")]
    [InlineData("null-history")]
    [InlineData("missing-receipt-state")]
    [InlineData("missing-fingerprint")]
    [InlineData("changed-body")]
    [InlineData("changed-metadata")]
    [InlineData("changed-id")]
    [InlineData("missing-visible-at")]
    [InlineData("early-delivery")]
    [InlineData("missing-lease")]
    [InlineData("missing-receipts-for-state")]
    public async Task DamagedSnapshotCannotPublishOrReplaceHistory(string damage)
    {
        var id = Guid.NewGuid();
        var incoming = Guid.NewGuid();
        await Open(false).CommitAsync("order", incoming, "event", 0, new Counter(1), false,
            [new PendingMessage<string>(new(id, "original", new MessageMetadata("original")), clock.Now)]);
        var snapshot = JsonSerializer.Deserialize<StoreSnapshot>(await File.ReadAllBytesAsync(PathName))!;
        var data = JsonNode.Parse(snapshot.Content)!.AsObject();
        var row = data["Pending"]![id.ToString()]!.AsObject();
        switch (damage)
        {
            case "null-history": data["Receipts"] = null; break;
            case "missing-receipt-state": data["States"]!.AsObject().Clear(); break;
            case "missing-fingerprint": data["Deliveries"]!.AsObject().Clear(); break;
            case "changed-body": row["Message"] = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes("changed")); break;
            case "changed-metadata": row["Metadata"]!["CorrelationId"] = "changed"; break;
            case "changed-id": row["Id"] = Guid.NewGuid(); break;
            case "early-delivery": row["VisibleAt"] = clock.Now.UtcTicks - 1; break;
            case "missing-lease": row.Remove("Lease"); break;
            case "missing-receipts-for-state": data["Receipts"]!.AsObject().Clear(); break;
            case "missing-visible-at": row.Remove("VisibleAt"); break;
            default: Assert.True(data.Remove(damage)); break;
        }
        var damaged = JsonSerializer.SerializeToUtf8Bytes(snapshot with { Content = JsonSerializer.SerializeToUtf8Bytes(data) });
        await File.WriteAllBytesAsync(PathName, damaged);
        var calls = 0;
        var sink = new Sink(_ => { calls++; return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidDataException>(() => Open(false).DispatchAsync(sink, Lease));
        await Assert.ThrowsAsync<InvalidDataException>(() => Open(false).EnqueueAsync(new(Guid.NewGuid(), "new")));
        await Assert.ThrowsAsync<InvalidDataException>(() => Open(false).ReadAsync<Counter>("order", incoming, "event"));
        Assert.Equal(0, calls);
        Assert.Equal(damaged, await File.ReadAllBytesAsync(PathName));
    }

    [Fact]
    public async Task RelationalSnapshotWithMissingHistoryRejectsNewWork()
    {
        await Open(true).EnqueueAsync(new(Guid.NewGuid(), "original"));
        await using var db = CreateDbContext();
        var damaged = JsonSerializer.SerializeToUtf8Bytes(new { Contract = typeof(string).FullName });
        Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE AstraFlowMessageStore SET Content = {damaged} WHERE Partition = {"partition"}"));
        await Assert.ThrowsAsync<InvalidDataException>(() => Open(true).EnqueueAsync(new(Guid.NewGuid(), "new")));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Open(true).DispatchAsync(new Sink(_ => throw new Exception()), Lease));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MultiplePendingMessagesPreserveOriginalFingerprintFormat(bool relational)
    {
        var first = new MessageDelivery<string>(Guid.NewGuid(), "large", new("correlation",
            new Dictionary<string, string> { ["region"] = "west", ["lang"] = "العربية" }));
        var second = new MessageDelivery<string>(Guid.NewGuid(), "short");
        await Open(relational).EnqueueAsync(first);
        await Open(relational).EnqueueAsync(second);
        var seen = new HashSet<Guid>();
        var sink = new Sink(item => { Assert.True(seen.Add(item.MessageId)); return Task.CompletedTask; });
        Assert.Equal(DispatchOutcome.Published, await Open(relational).DispatchAsync(sink, Lease));
        Assert.Equal(DispatchOutcome.Published, await Open(relational).DispatchAsync(sink, Lease));
        Assert.Equal(2, seen.Count);
        Assert.False(await Open(relational).EnqueueAsync(first));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Open(relational).EnqueueAsync(new(first.MessageId, "changed", first.Metadata)));
    }

    [Fact]
    public async Task IncorrectContractAndMalformedSnapshotFailClosed()
    {
        await Open(false).EnqueueAsync(new(Guid.NewGuid(), "saved"));
        await Assert.ThrowsAsync<InvalidDataException>(() => new FileMessageStore<Counter>(PathName)
            .EnqueueAsync(new(Guid.NewGuid(), new Counter(3))));
        await File.WriteAllTextAsync(PathName, "{");
        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => Open(false).EnqueueAsync(new(Guid.NewGuid(), "change")));
        Assert.Equal("{", await File.ReadAllTextAsync(PathName));
    }

    public sealed class Database(DbContextOptions<Database> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddAstraFlowMessageStore();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiredWorkerDoesNotPublishAfterSlowDeserialization(bool relational)
    {
        IMessageStore<SlowPayload> OpenWorker() => relational
            ? new EfMessageStore<Database, SlowPayload>(this, "partition", clock)
            : new FileMessageStore<SlowPayload>(PathName, clock);
        var first = OpenWorker();
        var second = OpenWorker();
        var id = Guid.NewGuid();
        await first.EnqueueAsync(new(id, new SlowPayload("pending")));
        var sink = new RecordingSink();
        var decoding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var stale = Task.Run(async () =>
        {
            SlowPayload.OnRead.Value = () =>
            {
                decoding.SetResult();
                if (!resume.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException();
            };
            return await first.DispatchAsync(sink, Lease);
        });
        try
        {
            await decoding.Task.WaitAsync(TimeSpan.FromSeconds(10));
            clock.Now += Lease;
            Assert.Equal(DispatchOutcome.Published, await second.DispatchAsync(sink, Lease));
        }
        finally { resume.Set(); }
        Assert.Equal(DispatchOutcome.LeaseLost, await stale);
        Assert.Equal(id, Assert.Single(sink.Published));
        Assert.Equal(DispatchOutcome.Idle, await second.DispatchAsync(sink, Lease));
    }

    private sealed record SlowPayload(string Value) : System.Text.Json.Serialization.IJsonOnDeserialized
    {
        internal static readonly AsyncLocal<Action?> OnRead = new();
        public void OnDeserialized() => OnRead.Value?.Invoke();
    }

    private sealed class RecordingSink : IMessagePublisher<SlowPayload>
    {
        public List<Guid> Published { get; } = [];
        public Task PublishAsync(MessageDelivery<SlowPayload> delivery, CancellationToken cancellationToken)
        {
            Published.Add(delivery.MessageId);
            return Task.CompletedTask;
        }
    }

    private sealed record Counter(int Value);
    private sealed class Sink(Func<MessageDelivery<string>, Task> action) : IMessagePublisher<string>
    {
        public Task PublishAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken = default) =>
            action(delivery);
    }
}
