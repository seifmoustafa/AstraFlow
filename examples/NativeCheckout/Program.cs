using AstraFlow.Bus;
using AstraFlow.Delivery;
using AstraFlow.Messaging;
using AstraFlow.Messaging.Diagnostics;
using AstraFlow.Messaging.Testing;
using AstraFlow.Outbox;
using AstraFlow.Scheduling;
using AstraFlow.Transport;
using AstraFlow.Workflows;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

if (args is not (["--rabbitmq"] or ["--restart", _])) throw new ArgumentException("Use --rabbitmq with a disposable broker.");
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
var token = timeout.Token;
var directory = Directory.CreateTempSubdirectory("astraflow-checkout-");
var key = Guid.NewGuid().ToString("N");
// Exercise the full UTF-8 budgets through both broker connections and the durable store.
var correlation = key + new string('c', 219) + "\U0001F600";
var header = new string('h', 1020) + "\U0001F600";
var factory = new ConnectionFactory
{
    NetworkRecoveryInterval = TimeSpan.FromSeconds(1),
    HostName = "127.0.0.1", VirtualHost = "astraflow-demo",
    Port = int.Parse(Required("RABBITMQ_PORT")),
    UserName = Required("RABBITMQ_USER"), Password = Required("RABBITMQ_PASSWORD")
};
try
{
    var path = Path.Combine(directory.FullName, "orders.json");
    var store = new FileMessageStore<Receipt>(path);
    var receiptId = Guid.NewGuid();
    var attempts = 0;
    var workflow = new Workflow<Order, Purchase, Receipt>(store, e => e.Number,
        (_, delivery) => new(new Order(delivery.Message.Amount), true,
            [new PendingMessage<Receipt>(new(receiptId, new Receipt(delivery.Message.Number), delivery.Metadata))]));
    var probe = new DeliveryProbe<Purchase>(workflow, fault: _ =>
        Interlocked.Increment(ref attempts) == 1 ? new TimeoutException() : null);
    await using var transport = new RabbitMqTransport<Purchase>(factory,
        new RabbitMqEndpoint("af-checkout-" + key, "orders-" + key, "purchase"));
    var services = new ServiceCollection();
    services.AddSingleton(probe);
    services.AddSingleton<IMessagePublisher<Purchase>>(transport);
    services.AddAstraFlowBus<Purchase>(options => options.Delivery = new DeliveryPolicy
    {
        MaxAttempts = 2,
        ShouldRetry = ex => ex is TimeoutException
    });
    services.AddAstraFlowConsumer<Purchase, DeliveryProbe<Purchase>>();
    await using var root = services.BuildServiceProvider(validateScopes: true);
    var bus = root.GetRequiredService<IMessageBus<Purchase>>();
    if (bus.Health.State != BusState.Running) throw new InvalidOperationException("Bus did not start.");
    await transport.StartAsync(bus, token);
    var order = new MessageDelivery<Purchase>(Guid.NewGuid(), new Purchase("order-1", 25),
        new MessageMetadata(correlation, new Dictionary<string, string> { ["boundary"] = header }));
    await bus.PublishAsync(order, token);
    await probe.WaitAsync(order.MessageId, DeliveryOutcome.Completed, TimeSpan.FromSeconds(20), token);
    await transport.StopAsync(token);
    await bus.StopAsync(token);
    if (attempts != 2 || bus.Health.InFlight != 0) throw new InvalidOperationException("Retry or drain failed.");
    await workflow.ConsumeAsync(order, token);
    var scheduler = new MessageScheduler<Receipt>(new FileMessageStore<Receipt>(path));
    var sink = new Sink(correlation, header, receiptId);
    var tracker = new DeliveryProbe<Receipt>(sink);
    var endpoint = new RabbitMqEndpoint("af-receipts-" + key, "receipts-" + key, "issued");
    await using var outbound = new RabbitMqTransport<Receipt>(factory, endpoint);
    await using var inbox = new RabbitMqTransport<Receipt>(factory, endpoint);
    await inbox.StartAsync(tracker, token);
    await outbound.StartAsync(cancellationToken: token);
    var lease = TimeSpan.FromSeconds(10);
    if (args is ["--restart", var marker])
    {
        await File.WriteAllTextAsync(marker, "ready", token);
        while (outbound.IsReady || inbox.IsReady) await Task.Delay(50, token);
        try
        {
            await scheduler.DispatchAsync(outbound, lease, token);
            throw new InvalidDataException("Offline dispatch unexpectedly succeeded.");
        }
        catch (InvalidOperationException) when (!outbound.IsReady)
        {
            Console.WriteLine("Broker unavailable during receipt dispatch. Reopening the durable store.");
        }
        scheduler = new MessageScheduler<Receipt>(new FileMessageStore<Receipt>(path));
        await File.WriteAllTextAsync(marker + ".offline", "failed dispatch", token);
        while (!outbound.IsReady || !inbox.IsReady) await Task.Delay(50, token);
    }
    DispatchOutcome outcome;
    do
    {
        outcome = await scheduler.DispatchAsync(outbound, lease, token);
        if (outcome == DispatchOutcome.Idle) await Task.Delay(100, token);
    } while (outcome == DispatchOutcome.Idle && args.Length == 2);
    if (outcome != DispatchOutcome.Published ||
        await scheduler.DispatchAsync(outbound, lease, token) != DispatchOutcome.Idle)
        throw new InvalidOperationException("Expected exactly one staged receipt.");
    await tracker.WaitAsync(receiptId, DeliveryOutcome.Completed, TimeSpan.FromSeconds(20), token);
    if (sink.Count != 1) throw new InvalidOperationException("Unexpected receipt count.");
    Console.WriteLine("Confirmed receipt arrived on a separate RabbitMQ connection.");
    Console.WriteLine("Nine packages passed broker publication, scoped retry, atomic transition, replay, receipt and drain.");
}
finally
{
    directory.Delete(recursive: true);
}

static string Required(string key) => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException(key);
public sealed record Purchase(string Number, int Amount);
public sealed record Order(int Amount);
public sealed record Receipt(string Number);

internal sealed class Sink(string expected, string expectedHeader, Guid receiptId) : IMessageConsumer<Receipt>
{
    public int Count { get; private set; }

    public Task ConsumeAsync(MessageDelivery<Receipt> delivery, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (delivery.MessageId != receiptId || delivery.Metadata.CorrelationId != expected || delivery.Metadata.Headers["boundary"] != expectedHeader ||
            delivery.Message.Number != "order-1") throw new InvalidOperationException("Receipt contract changed.");
        Count++;
        return Task.CompletedTask;
    }
}
