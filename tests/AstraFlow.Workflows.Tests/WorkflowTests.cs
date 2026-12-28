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

    private sealed record Counter(int Value);
    private sealed class Sink(Func<MessageDelivery<string>, Task> action) : IMessagePublisher<string>
    {
        public Task PublishAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken = default) =>
            action(delivery);
    }
}
