using AstraFlow.Messaging;
using AstraFlow.Messaging.MassTransit;
using AstraFlow.Outbox.EntityFrameworkCore;
using MassTransit;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Recovery;

if (args is not ["crash" or "recover", _])
    throw new ArgumentException("Use crash or recover followed by the path of a disposable SQLite database.");

var crash = args[0] == "crash";
var path = Path.GetFullPath(args[1]);
if (crash == File.Exists(path))
    throw new InvalidOperationException("Use a new database for crash and the same existing file for recover.");

var connection = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ConnectionString;
var factory = new StoreFactory(connection);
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
    }
}

var probe = new Probe(run, crash);
var services = new ServiceCollection();
services.AddSingleton(probe);
services.AddSingleton(new TransactionalInbox<Store>(factory));
services.AddScoped<IMessageConsumer<Attempt>, Receiver>();
services.AddScoped<IMessagePublisher<Attempt>, MassTransitMessagePublisher<Attempt>>();
services.AddMassTransit(bus =>
{
    bus.AddConsumer<MassTransitMessageConsumer<Attempt>>();
    bus.UsingRabbitMq((context, cfg) =>
    {
        var port = ushort.Parse(Environment.GetEnvironmentVariable("RABBITMQ_PORT") ?? "5672");
        cfg.Host("127.0.0.1", port, "astraflow-demo", host =>
        {
            host.Username(Required("RABBITMQ_USER"));
            host.Password(Required("RABBITMQ_PASSWORD"));
        });
        cfg.ReceiveEndpoint($"af-recovery-{run.Id:N}", endpoint =>
        {
            endpoint.Durable = true;
            endpoint.AutoDelete = false;
            endpoint.PrefetchCount = 1;
            endpoint.ConfigureConsumer<MassTransitMessageConsumer<Attempt>>(context);
        });
    });
});

await using var provider = services.BuildServiceProvider(validateScopes: true);
var bus = provider.GetRequiredService<IBusControl>();
await bus.StartAsync(token);
try
{
    await using var scope = provider.CreateAsyncScope();
    var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher<Attempt>>();
    var relay = new OutboxRelay<Store>(factory, new Forwarder(publisher, probe),
        new RelayOptions { LeaseDuration = TimeSpan.FromSeconds(5), MaxFailures = 1 });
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
    Console.WriteLine("Recovered lease and republished. Both duplicates suppressed. One durable effect.");
}
finally
{
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await bus.StopAsync(stop.Token);
}

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");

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

    internal sealed class StoreFactory(string connection) : IDbContextFactory<Store>
    {
        public Store CreateDbContext() => new(new DbContextOptionsBuilder<Store>().UseSqlite(connection).Options);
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

    internal sealed record Probe(Run Run, bool Crash)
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
            // Model an ambiguous publish outcome after the broker already accepted the message.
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
