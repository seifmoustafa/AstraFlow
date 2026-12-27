using System.Collections.Concurrent;
using AstraFlow;
using AstraFlow.Mediator;
using MassTransit;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ISender = AstraFlow.Mediator.ISender;

if (args.Length > 0 && args is not ["--rabbitmq"])
    throw new ArgumentException("Use --rabbitmq for an isolated local broker or omit for in-memory.");

var services = new ServiceCollection();
services.AddAstraFlow(validateRequestCoverage: true, assemblyMarkerTypes: typeof(ReceiptHandler));
services.AddSingleton<Receipts>();
services.AddMassTransit(bus =>
{
    bus.AddConsumer<OrderConsumer>();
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
    await transport.Publish(message, timeout.Token);
    await transport.Publish(message, timeout.Token);
    await receipts.Both.Task.WaitAsync(timeout.Token);
    if (receipts.Unique.Count != 1) throw new InvalidOperationException("Unexpected receipt count.");
    Console.WriteLine("Two deliveries, one in-memory receipt.");
}
finally
{
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await transport.StopAsync(stop.Token);
}

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");

public sealed record RecordReceipt(Guid EventId) : AstraFlow.Mediator.IRequest<bool>;

public sealed class OrderConsumer(ISender sender) : IConsumer<OrderAccepted>
{
    public async Task Consume(ConsumeContext<OrderAccepted> context) =>
        await sender.Send(new RecordReceipt(context.Message.EventId), context.CancellationToken);
}

public sealed class Receipts
{
    public Guid Expected { get; } = Guid.NewGuid();
    public ConcurrentDictionary<Guid, byte> Unique { get; } = new();
    public TaskCompletionSource Both { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int Deliveries;
}

public sealed class ReceiptHandler(Receipts receipts) : AstraFlow.Mediator.IRequestHandler<RecordReceipt, bool>
{
    public Task<bool> Handle(RecordReceipt request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.EventId != receipts.Expected) return Task.FromResult(false);
        var added = receipts.Unique.TryAdd(request.EventId, 0);
        if (Interlocked.Increment(ref receipts.Deliveries) == 2) receipts.Both.TrySetResult();
        return Task.FromResult(added);
    }
}
