using AstraFlow.Messaging;
using AstraFlow.Transport;
using RabbitMQ.Client;

internal sealed class QuorumProbe : IMessageConsumer<QuorumProbe.Order>
{
    internal sealed record Order(string Phase);
    private static readonly Guid Before = Guid.Parse("fde35ea1-e1b8-4f70-b016-a893ccde3642");
    private static readonly Guid After = Guid.Parse("fc08aaea-b202-4958-b846-b6d73517b818");
    private readonly TaskCompletionSource received = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int count;

    public Task ConsumeAsync(MessageDelivery<Order> delivery, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var position = Interlocked.Increment(ref count);
        if ((position, delivery.MessageId, delivery.Message.Phase) != (1, Before, "before") &&
            (position, delivery.MessageId, delivery.Message.Phase) != (2, After, "after"))
        {
            received.TrySetException(new InvalidDataException("Unexpected delivery identity or order."));
            throw new InvalidDataException("Unexpected quorum delivery.");
        }
        if (position == 1) firstReceived.TrySetResult();
        if (position == 2) received.TrySetResult();
        return Task.CompletedTask;
    }

    private sealed class OrderedEndpoints(AmqpTcpEndpoint primary, AmqpTcpEndpoint fallback) : IEndpointResolver
    {
        public IEnumerable<AmqpTcpEndpoint> All() => [primary, fallback];
    }

    private readonly TaskCompletionSource firstReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal static async Task SwitchAsync(ConnectionFactory factory, int fallbackPort, string directory)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var primary = factory.Endpoint;
        var fallback = new AmqpTcpEndpoint(primary.HostName, fallbackPort, primary.Ssl);
        factory.EndpointResolverFactory = _ => new OrderedEndpoints(primary, fallback);
        // Bound failure detection and connect attempts on this isolated loopback network.
        factory.RequestedHeartbeat = TimeSpan.FromSeconds(10);
        factory.RequestedConnectionTimeout = TimeSpan.FromSeconds(5);
        factory.AutomaticRecoveryEnabled = true;
        factory.TopologyRecoveryEnabled = true;
        factory.ClientProvidedName = "astraflow-live-switch";
        var endpoint = new RabbitMqEndpoint("live-switch.exchange", "live-switch", "accepted")
        {
            UseQuorumQueues = true, PrefetchCount = 1, ContractName = "probe.order.v1"
        };
        var consumer = new QuorumProbe();
        await using var producer = new RabbitMqTransport<Order>(factory, endpoint);
        await using var receiver = new RabbitMqTransport<Order>(factory, endpoint);
        await receiver.StartAsync(consumer, token);
        await producer.StartAsync(cancellationToken: token);
        await producer.PublishAsync(new(Before, new("before")), token);
        await consumer.firstReceived.Task.WaitAsync(token);
        await File.WriteAllTextAsync(Path.Combine(directory, "ready"), "ready", token);
        var publisherDown = false;
        var receiverDown = false;
        while (true)
        {
            var publishing = producer.IsReady;
            var receiving = receiver.IsReady;
            if (!publishing && !publisherDown)
            {
                publisherDown = true;
                Console.WriteLine("Publisher detected endpoint loss.");
            }
            if (!receiving && !receiverDown)
            {
                receiverDown = true;
                Console.WriteLine("Consumer detected endpoint loss.");
            }
            if (publisherDown && receiverDown && publishing && receiving &&
                File.Exists(Path.Combine(directory, "elected"))) break;
            await Task.Delay(50, token);
        }
        Console.WriteLine("Both original transports report ready after election.");
        await producer.PublishAsync(new(After, new("after")), token);
        Console.WriteLine("Surviving node confirmed the post-election publication.");
        await consumer.received.Task.WaitAsync(token);
        Console.WriteLine("Consumer processed the post-election order.");
        await File.WriteAllTextAsync(Path.Combine(directory, "delivered"), "delivered", token);
        while (!File.Exists(Path.Combine(directory, "verified"))) await Task.Delay(100, token);
        if (consumer.count != 2) throw new InvalidDataException("Unexpected delivery across client recovery.");
        Console.WriteLine("Original publisher and consumer delivered before and after endpoint loss.");
    }

    internal static async Task RunAsync(ConnectionFactory factory, string queue, bool seed)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = timeout.Token;
        var endpoint = new RabbitMqEndpoint(queue + ".exchange", queue, "accepted")
        {
            UseQuorumQueues = true, PrefetchCount = 1, ContractName = "probe.order.v1"
        };
        await using var producer = new RabbitMqTransport<Order>(factory, endpoint);
        await producer.StartAsync(cancellationToken: token);
        if (seed)
        {
            await producer.PublishAsync(new(Before, new("before")), token);
            Console.WriteLine("Confirmed first order before leader loss.");
            return;
        }

        await producer.PublishAsync(new(After, new("after")), token);
        var consumer = new QuorumProbe();
        await using var receiver = new RabbitMqTransport<Order>(factory, endpoint);
        await receiver.StartAsync(consumer, token);
        await consumer.received.Task.WaitAsync(token);
        // The callback completes before the transport sends its final acknowledgement.
        await Task.Delay(500, token);
        await receiver.StopAsync(token);
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var inspector = await connection.CreateChannelAsync(cancellationToken: token);
        if (consumer.count != 2 || await inspector.MessageCountAsync(queue, token) != 0 ||
            await inspector.MessageCountAsync(endpoint.DeadLetterQueue, token) != 0)
            throw new InvalidDataException("Expected two settled orders and empty work and quarantine queues.");
        Console.WriteLine("Verified both confirmed orders in sequence and empty work and quarantine queues.");
    }
}
