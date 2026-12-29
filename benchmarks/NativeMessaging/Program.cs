using System.Diagnostics;
using System.Text.Json;
using AstraFlow.Bus;
using AstraFlow.Messaging;
using Microsoft.Extensions.DependencyInjection;

var sample = new MessageDelivery<string>(Guid.NewGuid(), "checkout");
var existing = new InMemoryMessageBus<string>([new Receiver()]);
await using var provider = new ServiceCollection().AddAstraFlowBus<string>()
    .AddAstraFlowConsumer<string, Receiver>().BuildServiceProvider();
var bus = provider.GetRequiredService<IMessageBus<string>>();
await bus.StartAsync();
await Measure("In-memory test bus", () => existing.PublishAsync(sample));
await Measure("Scoped consume", () => bus.ConsumeAsync(sample));
await Measure("Scoped send", () => bus.SendAsync(sample));
await Measure("Envelope JSON round trip", () =>
{
    var decoded = JsonSerializer.Deserialize<MessageDelivery<string>>(JsonSerializer.SerializeToUtf8Bytes(sample));
    if (decoded?.MessageId != sample.MessageId) throw new InvalidOperationException();
    return Task.CompletedTask;
});
await bus.StopAsync();

var correlation = new string('x', 32);
MeasureMetadata("Correlation only", correlation, null);
MeasureMetadata("Two ASCII headers", correlation, new() { ["region"] = "west", ["order-id"] = "12345678" });
MeasureMetadata("Unicode header", correlation, new() { ["name"] = "مرحبا😀" });
MeasureMetadata("1024-byte header", correlation, new() { ["name"] = new string('x', 1024) });

static void MeasureMetadata(string name, string correlation, Dictionary<string, string>? headers)
{
    const int count = 40000;
    for (int i = 0; i < 10000; i++) GC.KeepAlive(new MessageMetadata(correlation, headers));
    var elapsed = new double[7];
    var bytes = new double[7];
    for (int round = 0; round < elapsed.Length; round++)
    {
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++) GC.KeepAlive(new MessageMetadata(correlation, headers));
        elapsed[round] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / count;
        bytes[round] = (GC.GetAllocatedBytesForCurrentThread() - allocated) / (double)count;
    }
    Console.WriteLine($"Metadata ({name}) median {elapsed.Order().ElementAt(3):F1} ns/op, {bytes.Order().ElementAt(3):F1} B/op");
}

static async Task Measure(string name, Func<Task> action)
{
    const int count = 50000;
    for (int i = 0; i < 10000; i++) await action();
    var elapsed = new double[7];
    var bytes = new double[7];
    for (int round = 0; round < elapsed.Length; round++)
    {
        var allocated = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++) await action();
        elapsed[round] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / count;
        bytes[round] = (GC.GetTotalAllocatedBytes(true) - allocated) / (double)count;
    }
    Console.WriteLine($"{name} median {elapsed.Order().ElementAt(3):F1} ns/op, {bytes.Order().ElementAt(3):F1} B/op");
}

internal sealed class Receiver : IMessageConsumer<string>
{
    public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken) => Task.CompletedTask;
}
