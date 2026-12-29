using AstraFlow.Messaging;
using AstraFlow.Transport;
using AstraFlow.Outbox.EntityFrameworkCore;
using RabbitMQ.Client;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Recovery;

if (args is not ["crash" or "recover", _] and not ["crash" or "recover", _, "cancel" or "before-delete" or "after-delete"])
    throw new ArgumentException("Use crash or recover, a disposable SQLite path and optionally cancel, before-delete or after-delete.");

var crash = args[0] == "crash";
var scenario = args.Length == 3 ? args[2] : "cancel";
var path = Path.GetFullPath(args[1]);
if (crash == File.Exists(path))
    throw new InvalidOperationException("Use a new database for crash and the same existing file for recover.");

var connection = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ConnectionString;
var boundary = new SettlementBoundary(scenario);
var factory = new StoreFactory(connection, boundary);
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
var token = timeout.Token;
Run run;
await using (var db = factory.CreateDbContext())
{
    if (crash)
    {
        await db.Database.EnsureCreatedAsync(token);
        run = new Run(Guid.NewGuid(), Guid.NewGuid());
        db.Add(run);
        db.EnqueueMessage(run.Id, "accepted.v1", run.EventId.ToByteArray());
        await db.SaveChangesAsync(token);
    }
    else
    {
        run = await db.Set<Run>().SingleAsync(token);
        await VerifyEffect(db, run, token);
        await VerifyRows(db, scenario == "after-delete" ? 0 : 1, token);
    }
}

var probe = new Probe(run, crash, boundary);
var factorySettings = new ConnectionFactory
{
    HostName = "127.0.0.1",
    Port = int.Parse(Environment.GetEnvironmentVariable("RABBITMQ_PORT") ?? "5672"),
    VirtualHost = "astraflow-demo",
    UserName = Required("RABBITMQ_USER"),
    Password = Required("RABBITMQ_PASSWORD")
};
var endpoint = new RabbitMqEndpoint("af-recovery", $"af-recovery-{run.Id:N}", run.Id.ToString("N"))
{
    PrefetchCount = 1,
    UseQuorumQueues = scenario != "cancel"
};
await using var bus = new RabbitMqTransport<Attempt>(factorySettings, endpoint);
await bus.StartAsync(new Receiver(new TransactionalInbox<Store>(factory), probe), token);
try
{
    var relay = new OutboxRelay<Store>(factory, new Forwarder(bus, probe),
        new RelayOptions { LeaseDuration = TimeSpan.FromSeconds(5), MaxFailures = 1 });
    if (crash && scenario != "cancel")
    {
        await relay.DispatchAsync(token);
        throw new InvalidOperationException("Missed the expected settlement boundary.");
    }
    if (crash)
    {
        try
        {
            await relay.DispatchAsync(token);
            throw new InvalidOperationException("Expected independent transport cancellation to propagate.");
        }
        catch (OperationCanceledException) when (probe.First.Task.IsCompletedSuccessfully && !token.IsCancellationRequested)
        {
            // Deliberately terminate only this disposable worker, without acknowledging the delivery.
            Console.WriteLine("Committed one effect. Publish cancelled. Exiting before broker acknowledgement.");
            Environment.Exit(73);
        }
    }

    // No new publish can mask a lost original delivery.
    await probe.First.Task.WaitAsync(token);
    Console.WriteLine("Original unacknowledged delivery returned and matched the durable receipt.");
    if (scenario == "after-delete")
    {
        if (await relay.DispatchAsync(token) != RelayOutcome.Idle)
            throw new InvalidOperationException("A settled delivery was republished.");
        await using var settled = factory.CreateDbContext();
        await VerifyRows(settled, 0, token);
        await VerifyEffect(settled, run, token);
        Console.WriteLine("Settled outbox remained empty. One durable effect.");
        return;
    }
    RelayOutcome result;
    while ((result = await relay.DispatchAsync(token)) == RelayOutcome.Idle)
        await Task.Delay(100, token);
    if (result != RelayOutcome.Published)
        throw new InvalidOperationException("The abandoned outbox lease was not recovered.");
    await probe.Replay.Task.WaitAsync(token);
    if (await relay.DispatchAsync(token) != RelayOutcome.Idle)
        throw new InvalidOperationException("The recovered outbox did not drain.");
    await using var db = factory.CreateDbContext();
    await VerifyEffect(db, run, token);
    await VerifyRows(db, 0, token);
    Console.WriteLine("Recovered lease and republished. Both duplicates suppressed. One durable effect.");
}
finally
{
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await bus.StopAsync(stop.Token);
}

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");

static async Task VerifyRows(Store db, int pending, CancellationToken token)
{
    var receipts = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM AstraFlowInbox").SingleAsync(token);
    var remaining = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM AstraFlowOutbox").SingleAsync(token);
    if (receipts != 1 || remaining != pending)
        throw new InvalidOperationException($"Expected one inbox receipt and {pending} pending messages.");
}

static async Task VerifyEffect(Store db, Run run, CancellationToken token)
{
    if ((await db.Set<Effect>().SingleAsync(token)).EventId != run.EventId)
        throw new InvalidOperationException("Expected one effect for the original event.");
}

namespace Recovery
{
    public sealed record Attempt(Guid EventId, bool Replay);
    internal sealed record Run(Guid Id, Guid EventId);
    internal sealed record Effect(Guid Id, Guid EventId);

    internal sealed class StoreFactory(string connection, SettlementBoundary boundary) : IDbContextFactory<Store>
    {
        public Store CreateDbContext() => new(new DbContextOptionsBuilder<Store>()
            .UseSqlite(connection).AddInterceptors(boundary).Options);
    }

    internal sealed class Store(DbContextOptions<Store> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            model.AddAstraFlowOutbox();
            model.Entity<Run>();
            model.Entity<Effect>();
        }
    }

    internal sealed record Probe(Run Run, bool Crash, SettlementBoundary Boundary)
    {
        public TaskCompletionSource First { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Replay { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    internal sealed class Forwarder(IMessagePublisher<Attempt> publisher, Probe probe) : IMessagePublisher<StoredMessage>
    {
        public async Task PublishAsync(MessageDelivery<StoredMessage> delivery, CancellationToken cancellationToken)
        {
            if (delivery.Message.Kind != "accepted.v1" || delivery.MessageId != probe.Run.Id)
                throw new InvalidOperationException("Unexpected outbox delivery.");
            var attempt = new Attempt(new Guid(delivery.Message.Payload.Span), !probe.Crash);
            await publisher.PublishAsync(new(delivery.MessageId, attempt), cancellationToken);
            if (!probe.Crash) return;
            await probe.First.Task.WaitAsync(cancellationToken);
            probe.Boundary.Confirmed = true;
            if (probe.Boundary.Scenario == "cancel")
                throw new OperationCanceledException(new CancellationToken(canceled: true));
        }
    }

    internal sealed class Receiver(TransactionalInbox<Store> inbox, Probe probe) : IMessageConsumer<Attempt>
    {
        public async Task ConsumeAsync(MessageDelivery<Attempt> delivery, CancellationToken cancellationToken)
        {
            var message = delivery.Message;
            if (delivery.MessageId != probe.Run.Id || message.EventId != probe.Run.EventId)
                throw new InvalidOperationException("Unexpected delivery identity.");
            // Replay is test instrumentation. The canonical business payload is the event ID alone.
            var applied = await inbox.ExecuteAsync("recovery-demo", message.EventId, message.EventId.ToString("N"),
                (db, _) =>
                {
                    db.Add(new Effect(Guid.NewGuid(), message.EventId));
                    return Task.CompletedTask;
                }, cancellationToken);
            if (applied != probe.Crash)
                throw new InvalidOperationException("Unexpected inbox result.");
            (message.Replay ? probe.Replay : probe.First).TrySetResult();
            if (probe.Crash)
                await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }
}
