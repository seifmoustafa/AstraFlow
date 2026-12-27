using System.Collections.Concurrent;
using AstraFlow;
using AstraFlow.Mediator;
using AstraFlow.Messaging;
using AstraFlow.Messaging.MassTransit;
using MassTransit;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ISender = AstraFlow.Mediator.ISender;

if (args.Length > 0 && args is not ["--rabbitmq"])
    throw new ArgumentException("Use --rabbitmq for an isolated local broker or omit for in-memory.");

var services = new ServiceCollection();
services.AddAstraFlow(validateRequestCoverage: true, assemblyMarkerTypes: typeof(ReceiptHandler));
services.AddSingleton<Receipts>();
services.AddScoped<IMessagePublisher<OrderAccepted>, MassTransitMessagePublisher<OrderAccepted>>();
services.AddScoped<IMessageConsumer<OrderAccepted>, OrderConsumer>();
services.AddMassTransit(bus =>
{
    bus.AddConsumer<MassTransitMessageConsumer<OrderAccepted>>();
    if (args.Length == 0)
    {
        bus.UsingInMemory((context, cfg) => cfg.ConfigureEndpoints(context));
        return;
    }

    bus.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "astraflow-demo", host =>
        {
            host.Username(Required("RABBITMQ_USER"));
            host.Password(Required("RABBITMQ_PASSWORD"));
        });
        cfg.ConfigureEndpoints(context);
    });
});

await using var provider = services.BuildServiceProvider(validateScopes: true);
var transport = provider.GetRequiredService<IBusControl>();
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
await transport.StartAsync(timeout.Token);
try
{
    var receipts = provider.GetRequiredService<Receipts>();
    var message = new OrderAccepted(receipts.Expected);
    await using var scope = provider.CreateAsyncScope();
    var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher<OrderAccepted>>();
    await publisher.PublishAsync(new(receipts.First, message), timeout.Token);
    await publisher.PublishAsync(new(receipts.Second, message), timeout.Token);
    await receipts.Both.Task.WaitAsync(timeout.Token);
    if (receipts.Unique.Count != 1 || receipts.Results.Values.Count(added => added) != 1)
        throw new InvalidOperationException("Expected one insertion and one duplicate.");
    Console.WriteLine("Two distinct message IDs, one in-memory receipt, one duplicate.");
}
finally
{
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await transport.StopAsync(stop.Token);
}

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");

public sealed record RecordReceipt(Guid EventId) : AstraFlow.Mediator.IRequest<bool>;

public sealed class OrderConsumer(ISender sender, Receipts receipts) : IMessageConsumer<OrderAccepted>
{
    public async Task ConsumeAsync(MessageDelivery<OrderAccepted> delivery, CancellationToken cancellationToken)
    {
        var id = delivery.MessageId;
        if ((id != receipts.First && id != receipts.Second) || delivery.Message.EventId != receipts.Expected)
            return;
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
