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

if (args is not ["--rabbitmq"]) throw new ArgumentException("Use --rabbitmq with a disposable broker.");
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
var token = timeout.Token;
var directory = Directory.CreateTempSubdirectory("astraflow-checkout-");
var key = Guid.NewGuid().ToString("N");
var factory = new ConnectionFactory
{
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
        new MessageMetadata(key, new Dictionary<string, string> { ["region"] = "west" }));
    await bus.PublishAsync(order, token);
    await probe.WaitAsync(order.MessageId, DeliveryOutcome.Completed, TimeSpan.FromSeconds(20), token);
    await transport.StopAsync(token);
    await bus.StopAsync(token);
    if (attempts != 2 || bus.Health.InFlight != 0) throw new InvalidOperationException("Retry or drain failed.");
    await workflow.ConsumeAsync(order, token);
    var scheduler = new MessageScheduler<Receipt>(new FileMessageStore<Receipt>(path));
    var sink = new Sink(key);
    var lease = TimeSpan.FromSeconds(10);
    if (await scheduler.DispatchAsync(sink, lease, token) != DispatchOutcome.Published ||
        await scheduler.DispatchAsync(sink, lease, token) != DispatchOutcome.Idle || sink.Count != 1)
        throw new InvalidOperationException("Expected exactly one staged receipt.");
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

internal sealed class Sink(string expected) : IMessagePublisher<Receipt>
{
    public int Count { get; private set; }

    public Task PublishAsync(MessageDelivery<Receipt> delivery, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (delivery.Metadata.CorrelationId != expected || delivery.Metadata.Headers["region"] != "west" ||
            delivery.Message.Number != "order-1") throw new InvalidOperationException("Receipt contract changed.");
        Count++;
        return Task.CompletedTask;
    }
}
