using System.Diagnostics;
using AstraFlow.Messaging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AstraFlow.Outbox.EntityFrameworkCore.Tests;

public sealed class OutboxTests : IAsyncLifetime, IDbContextFactory<OutboxTests.Store>
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.sqlite");
    private readonly Guid id = Guid.NewGuid();

    public Store CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<Store>().UseSqlite(
            new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ConnectionString).Options;
        return new Store(options);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task RollbackDiscardsReceiptOutboxAndBusinessChange()
    {
        var inbox = new TransactionalInbox<Store>(this);
        var relay = new OutboxRelay<Store>(this, new Publisher((_, _) => Task.CompletedTask));
        await Assert.ThrowsAsync<InvalidOperationException>(() => inbox.ExecuteAsync("one", id, "v1",
            async (db, token) =>
            {
                db.EnqueueMessage(id, "event.v1", [1]);
                db.Add(new Item { Id = id });
                await db.SaveChangesAsync(token);
                throw new InvalidOperationException("rollback");
            }));
        await using var check = CreateDbContext();
        Assert.Empty(await check.Set<Item>().ToListAsync());
        Assert.Equal(RelayOutcome.Idle, await relay.DispatchAsync());
        Assert.True(await inbox.ExecuteAsync("one", id, "v1", (_, _) => Task.CompletedTask));
    }

    [Fact]
    public async Task ReplayIsPartitionedAndRejectsChangedFingerprint()
    {
        var inbox = new TransactionalInbox<Store>(this);
        var calls = 0;
        Task Stage(Store db, CancellationToken token)
        {
            calls++;
            return Task.CompletedTask;
        }

        Assert.True(await inbox.ExecuteAsync("tenant1.orders", id, "version1", Stage));
        Assert.False(await new TransactionalInbox<Store>(this).ExecuteAsync("tenant1.orders", id, "version1", Stage));
        var conflict = await Assert.ThrowsAsync<InvalidOperationException>(
            () => inbox.ExecuteAsync("tenant1.orders", id, "private", Stage));
        Assert.DoesNotContain("private", conflict.Message);
        Assert.True(await inbox.ExecuteAsync("tenant2.orders", id, "version1", Stage));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task RacingDeliveriesCommitOneEffect()
    {
        var inbox = new TransactionalInbox<Store>(this);
        var calls = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable.Range(0, 8).Select(async _ =>
        {
            await start.Task;
            return await inbox.ExecuteAsync("one", id, "v1", (db, token) =>
            {
                Interlocked.Increment(ref calls);
                db.Add(new Item { Id = Guid.NewGuid() });
                return Task.CompletedTask;
            });
        }).ToArray();
        start.SetResult();
        Assert.Single(await Task.WhenAll(attempts), success => success);
        Assert.Equal(1, calls);
        await using var check = CreateDbContext();
        Assert.Single(await check.Set<Item>().ToListAsync());
    }

    [Fact]
    public async Task CancellationRollsBackReceipt()
    {
        var inbox = new TransactionalInbox<Store>(this);
        using var source = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            inbox.ExecuteAsync("one", id, "v1", (db, token) =>
            {
                db.Add(new Item { Id = id });
                source.Cancel();
                return Task.CompletedTask;
            }, source.Token));
        Assert.True(await inbox.ExecuteAsync("one", id, "v1", (_, _) => Task.CompletedTask));
    }

    [Fact]
    public async Task DispatchReadsCommittedSnapshotAndPreservesTrace()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "AstraFlow.Outbox" or "AstraFlow.Messaging",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);
        using var producer = new Activity("create").Start();
        var bytes = new byte[] { 42 };
        await using (var db = CreateDbContext())
        {
            db.EnqueueMessage(id, "event.v1", bytes);
            bytes[0] = 1;
            await db.SaveChangesAsync();
        }
        producer.Stop();

        MessageDelivery<StoredMessage>? observed = null;
        Activity? activity = null;
        var relay = new OutboxRelay<Store>(this, new Publisher((message, _) =>
        {
            observed = message;
            activity = Activity.Current;
            return Task.CompletedTask;
        }));
        Assert.Equal(RelayOutcome.Published, await relay.DispatchAsync());
        Assert.Equal(RelayOutcome.Idle, await relay.DispatchAsync());
        Assert.Equal(id, observed!.MessageId);
        Assert.Equal("event.v1", observed.Message.Kind);
        Assert.Equal(42, observed.Message.Payload.Span[0]);
        Assert.Equal(producer.TraceId, activity!.TraceId);
        Assert.Empty(activity.Tags);
    }

    [Fact]
    public async Task ExpiredLeaseCanBeReclaimedAndStaleCompletionIsRejected()
    {
        await EnqueueAsync();
        var clock = new Clock();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var slow = new OutboxRelay<Store>(this, new Publisher((_, _) =>
        {
            start.SetResult();
            return finish.Task;
        }), clock: clock);
        var other = new OutboxRelay<Store>(this, new Publisher((_, _) => Task.CompletedTask), clock: clock);
        var stalled = slow.DispatchAsync();
        await start.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(RelayOutcome.Idle, await other.DispatchAsync());
        clock.Now = clock.Now.AddMinutes(2);
        Assert.Equal(RelayOutcome.Published, await other.DispatchAsync());
        finish.SetResult();
        Assert.Equal(RelayOutcome.LeaseLost, await stalled);
    }

    [Fact]
    public async Task FailureLimitAndManualRedrivePreserveDeliveryIdentity()
    {
        await EnqueueAsync();
        var clock = new Clock();
        var ids = new List<Guid>();
        var relay = new OutboxRelay<Store>(this, new Publisher((message, _) =>
        {
            ids.Add(message.MessageId);
            if (ids.Count <= 2) throw new TimeoutException();
            return Task.CompletedTask;
        }), new RelayOptions { MaxFailures = 2, IsTransient = error => error is TimeoutException }, clock);
        Assert.Equal(RelayOutcome.Deferred, await relay.DispatchAsync());
        Assert.Equal(RelayOutcome.Idle, await relay.DispatchAsync());
        clock.Now = clock.Now.AddMinutes(1);
        Assert.Equal(RelayOutcome.Quarantined, await relay.DispatchAsync());
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(RelayOutcome.Idle, await relay.DispatchAsync());
        Assert.True(await relay.RequeueAsync(id));
        Assert.False(await relay.RequeueAsync(id));
        Assert.Equal(RelayOutcome.Published, await relay.DispatchAsync());
        Assert.Equal([id, id, id], ids);
    }

    [Fact]
    public async Task DueRetryRunsBeforeLaterArrivals()
    {
        await EnqueueAsync();
        var clock = new Clock();
        var observed = new List<Guid>();
        var relay = new OutboxRelay<Store>(this, new Publisher((message, _) =>
        {
            observed.Add(message.MessageId);
            if (observed.Count == 1)
            {
                // Place the retry deadline strictly before the next arrivals without a wall-clock wait.
                clock.Now = clock.Now.AddMinutes(-1);
                throw new TimeoutException();
            }
            return Task.CompletedTask;
        }), new RelayOptions { IsTransient = _ => true }, clock);
        Assert.Equal(RelayOutcome.Deferred, await relay.DispatchAsync());

        clock.Now = clock.Now.AddMinutes(2);
        await using var db = CreateDbContext();
        for (var i = 0; i < 4; i++)
        {
            db.EnqueueMessage(Guid.NewGuid(), "event.v1", [1]);
            await db.SaveChangesAsync();
            Assert.Equal(RelayOutcome.Published, await relay.DispatchAsync());
        }
        Assert.Equal(id, observed[1]);
    }

    [Fact]
    public async Task TransportCancellationPropagatesWithoutConsumingFailureBudget()
    {
        await EnqueueAsync();
        var clock = new Clock();
        var transport = new CancellationToken(true);
        var relay = new OutboxRelay<Store>(this, new Publisher((_, _) => Task.FromCanceled(transport)),
            new RelayOptions { MaxFailures = 1 }, clock);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => relay.DispatchAsync());
        Assert.Equal(transport, error.CancellationToken);
        clock.Now = clock.Now.AddMinutes(2);
        var retry = new OutboxRelay<Store>(this, new Publisher((_, _) => Task.CompletedTask), clock: clock);
        Assert.Equal(RelayOutcome.Published, await retry.DispatchAsync());
    }

    [Fact]
    public async Task CancelledDispatchIsRetriedAfterLeaseExpires()
    {
        await EnqueueAsync();
        var clock = new Clock();
        using var stop = new CancellationTokenSource();
        var relay = new OutboxRelay<Store>(this, new Publisher((_, token) =>
        {
            stop.Cancel();
            return Task.FromCanceled(token);
        }), clock: clock);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => relay.DispatchAsync(stop.Token));
        var retry = new OutboxRelay<Store>(this, new Publisher((_, _) => Task.CompletedTask), clock: clock);
        Assert.Equal(RelayOutcome.Idle, await retry.DispatchAsync());
        clock.Now = clock.Now.AddMinutes(2);
        Assert.Equal(RelayOutcome.Published, await retry.DispatchAsync());
    }

    [Fact]
    public async Task BackgroundLoopQuarantinesUnclassifiedErrorsAndStopsOnCancellation()
    {
        await EnqueueAsync();
        var relay = new OutboxRelay<Store>(this, new Publisher((_, _) => throw new FormatException()));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        List<RelayOutcome> observed = [];
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            relay.RunAsync(TimeSpan.FromSeconds(1), outcome =>
            {
                observed.Add(outcome);
                if (outcome == RelayOutcome.Idle) stop.Cancel();
            }, stop.Token));
        Assert.Equal([RelayOutcome.Quarantined, RelayOutcome.Idle], observed);
    }

    private async Task EnqueueAsync()
    {
        await using var db = CreateDbContext();
        db.EnqueueMessage(id, "event.v1", [1]);
        await db.SaveChangesAsync();
    }

    public sealed class Store(DbContextOptions<Store> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.AddAstraFlowOutbox();
            modelBuilder.Entity<Item>().HasKey(item => item.Id);
        }
    }

    private sealed class Item
    {
        public Guid Id { get; set; }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Publisher(Func<MessageDelivery<StoredMessage>, CancellationToken, Task> send)
        : IMessagePublisher<StoredMessage>
    {
        public Task PublishAsync(MessageDelivery<StoredMessage> delivery, CancellationToken cancellationToken) =>
            send(delivery, cancellationToken);
    }
}
