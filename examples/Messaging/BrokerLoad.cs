using System.Diagnostics;
using AstraFlow.Messaging;
using AstraFlow.Transport;
using RabbitMQ.Client;

internal sealed class BrokerLoad(int count) : IMessageConsumer<BrokerLoad.Order>
{
    internal sealed record Order(int Index, string Payload);
    private readonly Guid[] ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
    private readonly long[] started = new long[count];
    private readonly double[] milliseconds = new double[count];
    private readonly int[] attempts = new int[count];
    private readonly TaskCompletionSource drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int completed;

    private static string Payload(int index) => new((char)('a' + index % 26), index % 10 == 0 ? 8192 : 512);

    public Task ConsumeAsync(MessageDelivery<Order> delivery, CancellationToken cancellationToken)
    {
        var index = delivery.Message.Index;
        if ((uint)index >= count || delivery.MessageId != ids[index] || delivery.Message.Payload != Payload(index)
            || delivery.Metadata.CorrelationId != index.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            drained.TrySetException(new InvalidOperationException("Unexpected identity, metadata or payload."));
            throw new InvalidOperationException("Invalid order.");
        }
        int attempt = Interlocked.Increment(ref attempts[index]);
        if (index % 100 == 0 && attempt == 1) throw new TimeoutException("Injected transient failure.");
        milliseconds[index] = Stopwatch.GetElapsedTime(Volatile.Read(ref started[index])).TotalMilliseconds;
        if (Interlocked.Increment(ref completed) == count) drained.TrySetResult();
        return Task.CompletedTask;
    }

    internal static async Task RunAsync(ConnectionFactory factory, int count, int publisherCount)
    {
        if (count is < 100 or > 100000) throw new ArgumentOutOfRangeException(nameof(count));
        if (publisherCount is not (1 or 4)) throw new ArgumentOutOfRangeException(nameof(publisherCount));
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(15));
        var token = deadline.Token;
        var test = new BrokerLoad(count);
        string name = $"load-{Guid.NewGuid():N}";
        var endpoint = new RabbitMqEndpoint(name, name, "orders")
        {
            ContractName = "load.order.v1", MaxAttempts = 2, RetryDelay = TimeSpan.FromMilliseconds(5),
            PrefetchCount = 32, Concurrency = 8
        };
        await using var receiver = new RabbitMqTransport<Order>(factory, endpoint);
        await receiver.StartAsync(test, token);
        var publishers = Enumerable.Range(0, publisherCount)
            .Select(_ => new RabbitMqTransport<Order>(factory, endpoint)).ToArray();
        long start;
        TimeSpan elapsed;
        try
        {
            foreach (var publisher in publishers)
                await publisher.StartAsync(cancellationToken: token);
            start = Stopwatch.GetTimestamp();
            await Parallel.ForEachAsync(Enumerable.Range(0, count),
                new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = token },
                async (index, ct) =>
                {
                    var order = new Order(index, Payload(index));
                    var metadata = new MessageMetadata(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Volatile.Write(ref test.started[index], Stopwatch.GetTimestamp());
                    await publishers[index % publishers.Length].PublishAsync(new(test.ids[index], order, metadata), ct);
                });
            await test.drained.Task.WaitAsync(token);
            elapsed = Stopwatch.GetElapsedTime(start);
        }
        finally
        {
            await Task.WhenAll(publishers.Select(publisher => publisher.DisposeAsync().AsTask()));
        }
        // Allow the last delivery to settle before closing the receive channel.
        await Task.Delay(500, token);
        await receiver.StopAsync(token);
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        if (test.completed != count || await channel.MessageCountAsync(name, token) != 0 ||
            await channel.MessageCountAsync(endpoint.DeadLetterQueue, token) != 0)
            throw new InvalidOperationException("Expected all messages settled without backlog or quarantine.");
        for (int i = 0; i < count; i++)
            if (test.attempts[i] != (i % 100 == 0 ? 2 : 1))
                throw new InvalidOperationException($"Unexpected delivery attempts for order {i}.");
        Array.Sort(test.milliseconds);
        double Percentile(double p) => test.milliseconds[(int)Math.Ceiling(count * p) - 1];
        Console.WriteLine($"Verified {publisherCount} publisher(s), {count} orders and {test.attempts.Sum() - count} retries in {elapsed.TotalSeconds:F2}s. " +
            $"{count / elapsed.TotalSeconds:F1} orders/s. Delivery p50 {Percentile(.50):F2} ms, " +
            $"p95 {Percentile(.95):F2} ms, p99 {Percentile(.99):F2} ms.");
    }
}
