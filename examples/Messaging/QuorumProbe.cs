using AstraFlow.Outbox;
using AstraFlow.Workflows;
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

    internal static async Task MajorityAsync(ConnectionFactory factory, string directory)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var token = timeout.Token;
        const string queue = "af-quorum";
        var endpoint = new RabbitMqEndpoint(queue + ".exchange", queue, "accepted")
        {
            UseQuorumQueues = true, ContractName = "probe.order.v1"
        };
        // Keep the same publisher connected to the leader throughout the loss of its last follower.
        await using var publisher = new RabbitMqTransport<Order>(factory, endpoint);
        await publisher.StartAsync(cancellationToken: token);
        var committed = Guid.NewGuid();
        var uncertain = Guid.NewGuid();
        var recovered = Guid.NewGuid();
        await publisher.PublishAsync(new(committed, new("committed")), token);
        await SignalAsync("committed");
        await WaitAsync("minority");
        if (!publisher.IsReady) throw new InvalidOperationException("The client lost its connection before the probe.");
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                await publisher.PublishAsync(new(uncertain, new("uncertain")), deadline.Token)
                    .WaitAsync(TimeSpan.FromSeconds(15), token);
                throw new InvalidDataException("A minority confirmed a quorum write.");
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
            {
                Console.WriteLine("Minority publication reached its deadline without a confirmation.");
            }
            catch (RabbitMQ.Client.Exceptions.PublishException error) when (!error.IsReturn)
            {
                Console.WriteLine("Minority publication was negatively acknowledged.");
            }
        }
        await SignalAsync("unconfirmed");
        await WaitAsync("restored");
        await publisher.PublishAsync(new(uncertain, new("uncertain")), token);
        await publisher.PublishAsync(new(recovered, new("recovered")), token);
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var inspector = await connection.CreateChannelAsync(cancellationToken: token);
        var actual = new List<(Guid, string)>();
        var path = Path.Combine(directory, "quorum-receipts.json");
        var effects = 0;
        while (await inspector.BasicGetAsync(queue, false, token) is { } item)
        {
            var order = System.Text.Json.JsonSerializer.Deserialize<Order>(item.Body.Span)
                ?? throw new InvalidDataException("Missing quorum order.");
            var id = Guid.Parse(item.BasicProperties.MessageId!);
            actual.Add((id, order.Phase));
            if (actual.Count > 4) throw new InvalidDataException("Unexpected extra delivery.");
            // Reopen on each delivery so duplicate suppression depends on durable receipts.
            var workflow = new Workflow<Order, Order, Order>(new FileMessageStore<Order>(path),
                message => message.Phase, (_, input) => new(input.Message, true));
            if (await workflow.ApplyAsync(new(id, order), token)) effects++;
            await inspector.BasicAckAsync(item.DeliveryTag, false, token);
        }
        if (actual.Count < 3 || actual[0] != (committed, "committed") || actual[^1] != (recovered, "recovered") ||
            actual.Skip(1).SkipLast(1).Any(item => item != (uncertain, "uncertain")) ||
            effects != 3 || await inspector.MessageCountAsync(endpoint.DeadLetterQueue, token) != 0)
            throw new InvalidDataException("Unexpected order or number of durable transitions after recovery.");
        foreach (var phase in actual.Select(item => item.Item2).Distinct())
        {
            var store = new FileMessageStore<Order>(path);
            var state = await store.ReadAsync<Order>(phase, Guid.NewGuid(), "inspection", token);
            if (!state.Completed || state.Version != 1 || state.State?.Phase != phase)
                throw new InvalidDataException("Expected one completed workflow per order.");
        }
        Console.WriteLine($"Both confirmed orders survived majority loss. Unconfirmed order present: {actual.Count == 4}.");
        Console.WriteLine($"Verified {actual.Count} deliveries, three durable transitions and one effect for the retried ID.");

        Task SignalAsync(string name) => File.WriteAllTextAsync(Path.Combine(directory, name), name, token);
        async Task WaitAsync(string name)
        {
            while (!File.Exists(Path.Combine(directory, name))) await Task.Delay(100, token);
        }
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
