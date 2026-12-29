using System.Collections.Concurrent;
using AstraFlow;
using AstraFlow.Mediator;
using AstraFlow.Messaging;
using AstraFlow.Transport;
using RabbitMQ.Client;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ISender = AstraFlow.Mediator.ISender;

if (args is ["--majority", var markers])
{
    await QuorumProbe.MajorityAsync(CreateFactory(), markers);
    return;
}
if (args is ["--switch", var fallback, var directory])
{
    await QuorumProbe.SwitchAsync(CreateFactory(), int.Parse(fallback), directory);
    return;
}
if (args is ["--quorum", "seed" or "recover", var queue])
{
    await QuorumProbe.RunAsync(CreateFactory(), queue, args[1] == "seed");
    return;
}
if (args is ["--load", var count, var publishers])
{
    await BrokerLoad.RunAsync(CreateFactory(), int.Parse(count), int.Parse(publishers));
    return;
}
if (args is ["--verify"] or ["--reconnect", _])
{
    await BrokerChecks.RunAsync(CreateFactory(), args.Length == 2 ? args[1] : null);
    return;
}
if (args.Length > 0 && args is not ["--rabbitmq"])
    throw new ArgumentException("Use --rabbitmq for an isolated local broker or omit for in-memory.");

var services = new ServiceCollection();
services.AddAstraFlow(validateRequestCoverage: true, assemblyMarkerTypes: typeof(ReceiptHandler));
services.AddSingleton<Receipts>();
await using var provider = services.BuildServiceProvider(validateScopes: true);
var receipts = provider.GetRequiredService<Receipts>();
var receiver = new OrderConsumer(provider.GetRequiredService<IServiceScopeFactory>(), receipts);
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
if (args.Length == 0)
{
    await ExerciseAsync(new InMemoryMessageBus<OrderAccepted>([receiver]));
}
else
{
    var key = receipts.Expected.ToString("N");
    await using var transport = new RabbitMqTransport<OrderAccepted>(CreateFactory(), new("orders", "orders-" + key, key));
    await transport.StartAsync(receiver, timeout.Token);
    await ExerciseAsync(transport);
}

async Task ExerciseAsync(IMessagePublisher<OrderAccepted> publisher)
{
    var message = new OrderAccepted(receipts.Expected);
    await publisher.PublishAsync(new(receipts.First, message), timeout.Token);
    await publisher.PublishAsync(new(receipts.Second, message), timeout.Token);
    await receipts.Both.Task.WaitAsync(timeout.Token);
    if (receipts.Unique.Count != 1 || receipts.Results.Values.Count(added => added) != 1)
        throw new InvalidOperationException("Expected one insertion and one duplicate.");
    Console.WriteLine("Two distinct message IDs, one in-memory receipt, one duplicate.");
}

static ConnectionFactory CreateFactory() => new()
{
    HostName = "127.0.0.1",
    Port = int.Parse(Environment.GetEnvironmentVariable("RABBITMQ_PORT") ?? "5672"),
    VirtualHost = "astraflow-demo",
    UserName = Required("RABBITMQ_USER"),
    Password = Required("RABBITMQ_PASSWORD"),
    NetworkRecoveryInterval = TimeSpan.FromSeconds(1)
};

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");

public sealed record RecordReceipt(Guid EventId) : AstraFlow.Mediator.IRequest<bool>;

public sealed class OrderConsumer(IServiceScopeFactory scopes, Receipts receipts) : IMessageConsumer<OrderAccepted>
{
    public async Task ConsumeAsync(MessageDelivery<OrderAccepted> delivery, CancellationToken cancellationToken)
    {
        var id = delivery.MessageId;
        if ((id != receipts.First && id != receipts.Second) || delivery.Message.EventId != receipts.Expected)
            return;
        await using var scope = scopes.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var added = await sender.Send(new RecordReceipt(delivery.Message.EventId), cancellationToken);
        receipts.Results.TryAdd(id, added);
        if (receipts.Results.Count == 2) receipts.Both.TrySetResult();
    }
}

public sealed class Receipts
{
    public Guid Expected { get; } = Guid.NewGuid();
    public Guid First { get; } = Guid.NewGuid();
    public Guid Second { get; } = Guid.NewGuid();
    public ConcurrentDictionary<Guid, bool> Results { get; } = new();
    public ConcurrentDictionary<Guid, byte> Unique { get; } = new();
    public TaskCompletionSource Both { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public sealed class ReceiptHandler(Receipts receipts) : AstraFlow.Mediator.IRequestHandler<RecordReceipt, bool>
{
    public Task<bool> Handle(RecordReceipt request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.EventId != receipts.Expected) return Task.FromResult(false);
        var added = receipts.Unique.TryAdd(request.EventId, 0);
        return Task.FromResult(added);
    }
}
