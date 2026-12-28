using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using AstraFlow.Messaging;
using AstraFlow.Transport;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

internal static class BrokerChecks
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(ReferenceRemoved), "removed")]
    [JsonDerivedType(typeof(ReferenceAssigned), "assigned")]
    private abstract record ReferenceChange(Guid Target);
    private sealed record ReferenceRemoved(Guid Target, string Reason) : ReferenceChange(Target);
    private sealed record ReferenceAssigned(Guid Target, Guid Owner) : ReferenceChange(Target);

    private sealed class ChangeConsumer : IMessageConsumer<ReferenceChange>
    {
        internal readonly ConcurrentDictionary<Guid, ReferenceChange> Received = new();

        public Task ConsumeAsync(MessageDelivery<ReferenceChange> delivery, CancellationToken cancellationToken)
        {
            Received.TryAdd(delivery.MessageId, delivery.Message);
            return Task.CompletedTask;
        }
    }

    private static async Task VerifyDerivedContractsAsync(ConnectionFactory factory, IChannel inspector, string name,
        CancellationToken token)
    {
        var endpoint = new RabbitMqEndpoint(name + "-changes", name + "-references", "change")
        {
            ContractName = "reference-change.v1"
        };
        var consumer = new ChangeConsumer();
        await using var transport = new RabbitMqTransport<ReferenceChange>(factory, endpoint);
        await transport.StartAsync(consumer, token);

        async Task RoundTripAsync(ReferenceChange change)
        {
            var id = Guid.NewGuid();
            await transport.PublishAsync(new(id, change), token);
            while (!consumer.Received.ContainsKey(id)) await Task.Delay(50, token);
            if (consumer.Received[id] != change) throw new InvalidDataException("Derived event lost data.");
        }

        var target = Guid.NewGuid();
        await RoundTripAsync(new ReferenceAssigned(target, Guid.NewGuid()));
        var unknown = Guid.NewGuid();
        var properties = new BasicProperties
        {
            Type = endpoint.ContractName, MessageId = unknown.ToString(), ContentType = "application/json"
        };
        var body = "{\"kind\":\"unregistered\"}"u8.ToArray();
        await inspector.BasicPublishAsync(name + "-changes", endpoint.RoutingKey, true, properties, body, token);
        BasicGetResult? rejected;
        while ((rejected = await inspector.BasicGetAsync(endpoint.DeadLetterQueue, true, token)) is null)
            await Task.Delay(50, token);
        if (rejected.BasicProperties.MessageId != properties.MessageId || !rejected.Body.Span.SequenceEqual(body))
            throw new InvalidDataException("Unknown event was not preserved in quarantine.");
        await RoundTripAsync(new ReferenceRemoved(target, "expired"));
        if (consumer.Received.Count != 2 || consumer.Received.ContainsKey(unknown))
            throw new InvalidDataException("An unregistered event reached the consumer.");
        Console.WriteLine("Two registered derived events retained their fields around an unknown discriminator in quarantine.");
    }

    private sealed record Example(string Value)
    {
        public string Value { get; init; } = Value == "rejected"
            ? throw new InvalidOperationException("Contract rejected the supplied value.")
            : Value;
    }
    private sealed class Consumer(Func<MessageDelivery<Example>, CancellationToken, Task> handle) : IMessageConsumer<Example>
    {
        public Task ConsumeAsync(MessageDelivery<Example> delivery, CancellationToken cancellationToken) =>
            handle(delivery, cancellationToken);
    }

    private static async Task VerifyRoutingAsync(ConnectionFactory factory, IChannel inspector, string name,
        CancellationToken token)
    {
        RabbitMqTransport<Example> Topic(string queue, string route, string binding) =>
            new(factory, new RabbitMqEndpoint(name + "-topic", queue, route)
            {
                ExchangeKind = RabbitMqExchangeKind.Topic, BindingKey = binding
            });

        var single = name + "-single";
        var many = name + "-many";
        await using var exact = Topic(single, "order.created", "order.*");
        await using var deep = Topic(many, "order.eu.created", "order.#");
        await using var root = Topic(many, "order", "order.#");
        await using var unrelated = Topic(many, "payment.created", "order.#");
        foreach (var transport in new[] { exact, deep, root, unrelated })
            await transport.StartAsync(cancellationToken: token);
        var created = await SendAsync(exact);
        var regional = await SendAsync(deep);
        var parent = await SendAsync(root);
        try
        {
            await SendAsync(unrelated);
            throw new InvalidDataException("An unmatched topic was accepted.");
        }
        catch (PublishException error) when (error.IsReturn) { }
        await ExpectAsync(single, created);
        await ExpectAsync(many, created, regional, parent);
        Console.WriteLine("Topic bindings matched one, many and zero suffix words and returned an unmatched key.");

        var broadcast = name + "-fanout";
        RabbitMqTransport<Example> Subscriber(string queue, string key) =>
            new(factory, new RabbitMqEndpoint(broadcast, queue, key)
            {
                ExchangeKind = RabbitMqExchangeKind.Fanout, UseQuorumQueues = true
            });

        var first = name + "-first";
        var second = name + "-second";
        await using var a = Subscriber(first, "a");
        await using var b = Subscriber(second, "b");
        await a.StartAsync(cancellationToken: token);
        await b.StartAsync(cancellationToken: token);
        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };
        foreach (var queue in new[] { first, second, first + ".error", second + ".error" })
            await inspector.QueueDeclareAsync(queue, true, false, false, quorum, cancellationToken: token);
        var left = await SendAsync(a);
        var right = await SendAsync(b);
        await ExpectAsync(first, left, right);
        await ExpectAsync(second, left, right);
        Console.WriteLine("Fanout delivered both publications to both quorum queues regardless of routing key.");

        async Task<Guid> SendAsync(RabbitMqTransport<Example> transport)
        {
            var id = Guid.NewGuid();
            await transport.PublishAsync(new(id, new("topology")), token);
            return id;
        }

        async Task ExpectAsync(string queue, params Guid[] expected)
        {
            var pending = expected.ToHashSet();
            while (pending.Count > 0)
            {
                var item = await inspector.BasicGetAsync(queue, true, token);
                if (item is null || !Guid.TryParse(item.BasicProperties.MessageId, out var id) || !pending.Remove(id))
                    throw new InvalidDataException("Missing, duplicate or unexpected routed delivery.");
            }
            if (await inspector.BasicGetAsync(queue, true, token) is not null)
                throw new InvalidDataException("Unexpected extra message in the routed queue.");
        }
    }

    internal static async Task RunAsync(ConnectionFactory factory, string? restartMarker)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var token = timeout.Token;
        var name = $"probe-{Guid.NewGuid():N}";
        var endpoint = new RabbitMqEndpoint(name, name, "accepted")
        {
            ContractName = "accepted.v1", MaxAttempts = 2, RetryDelay = TimeSpan.FromMilliseconds(50),
            Concurrency = 4, PrefetchCount = 4
        };
        await using var transport = new RabbitMqTransport<Example>(factory, endpoint);
        if (restartMarker is not null)
        {
            var seen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await transport.StartAsync(new Consumer((_, _) => { seen.TrySetResult(); return Task.CompletedTask; }), token);
            await File.WriteAllTextAsync(restartMarker, "ready", token);
            while (transport.IsReady) await Task.Delay(100, token);
            while (!transport.IsReady) await Task.Delay(100, token);
            await transport.PublishAsync(new(Guid.NewGuid(), new("reconnected")), token);
            await seen.Task.WaitAsync(token);
            Console.WriteLine("Reconnected a live publisher and consumer after broker restart.");
            return;
        }

        await using var connection = await factory.CreateConnectionAsync(token);
        await using var inspector = await connection.CreateChannelAsync(cancellationToken: token);
        await VerifyRoutingAsync(factory, inspector, name, token);
        await VerifyDerivedContractsAsync(factory, inspector, name, token);
        var counts = new ConcurrentDictionary<Guid, int>();
        var received = new ConcurrentDictionary<Guid, MessageMetadata>();
        var concurrent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var redelivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var receiver = new Consumer(async (message, ct) =>
        {
            var count = counts.AddOrUpdate(message.MessageId, 1, (_, old) => old + 1);
            switch (message.Message.Value)
            {
                case "hold" when count == 1:
                    entered.TrySetResult();
                    try { await Task.Delay(Timeout.Infinite, ct); }
                    finally { cancelled.TrySetResult(); }
                    break;
                case "hold":
                    redelivered.TrySetResult();
                    break;
                case "timeout":
                    throw new TaskCanceledException("Independent consumer deadline.");
                case "retry" when count == 1:
                case "poison":
                    throw new InvalidOperationException("Deliberate consumer failure.");
                case "parallel":
                    if (counts.Count >= 4) concurrent.TrySetResult();
                    await concurrent.Task.WaitAsync(ct);
                    break;
            }
            received.TryAdd(message.MessageId, message.Metadata);
        });
        await transport.StartAsync(receiver, token);

        const string trace = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";
        var meta = new MessageMetadata("test", new Dictionary<string, string> { ["x-death"] = "دليل" }, trace);
        var parallel = Enumerable.Range(0, 12).Select(_ => Guid.NewGuid()).ToArray();
        await Task.WhenAll(parallel.Select(id => transport.PublishAsync(new(id, new("parallel"), meta), token)));
        while (received.Count < parallel.Length) await Task.Delay(50, token);
        foreach (var id in parallel)
        {
            if (counts[id] != 1 || received[id].CorrelationId != "test" || received[id].TraceParent != trace ||
                received[id].Headers["x-death"] != "دليل") throw new InvalidOperationException("Metadata mismatch.");
        }
        Console.WriteLine("Concurrent delivery, message IDs, headers, correlation and trace verified.");

        // A second durable binding on the same routing key must receive its own copy.
        var secondSeen = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (var other = new RabbitMqTransport<Example>(factory,
            new RabbitMqEndpoint(name, name + "-other", endpoint.RoutingKey) { ContractName = "accepted.v1" }))
        {
            await other.StartAsync(new Consumer((message, _) =>
            {
                secondSeen.TrySetResult(message.MessageId);
                return Task.CompletedTask;
            }), token);
            var fanout = Guid.NewGuid();
            await transport.PublishAsync(new(fanout, new("both")), token);
            if (await secondSeen.Task.WaitAsync(token) != fanout) throw new InvalidOperationException("Unexpected routed ID.");
            while (!received.ContainsKey(fanout)) await Task.Delay(50, token);
            await inspector.QueueUnbindAsync(name + "-other", name, endpoint.RoutingKey, cancellationToken: token);
            Console.WriteLine("Two independent consumers received the same routed publication.");
        }

        var retry = Guid.NewGuid();
        await transport.PublishAsync(new(retry, new("retry")), token);
        while (!received.ContainsKey(retry)) await Task.Delay(50, token);
        if (counts[retry] != 2) throw new InvalidOperationException("Retry count mismatch.");
        var expired = Guid.NewGuid();
        await transport.PublishAsync(new(expired, new("timeout")), token);
        var timedOut = await ReadQuarantineAsync().WaitAsync(TimeSpan.FromSeconds(15), token);
        if (counts[expired] != endpoint.MaxAttempts || timedOut.BasicProperties.MessageId != expired.ToString())
            throw new InvalidOperationException("Consumer timeout bypassed retry limits.");
        Console.WriteLine("Independent consumer timeout quarantined within retry budget.");
        await inspector.QueueDeleteAsync(endpoint.DeadLetterQueue, ifUnused: false, ifEmpty: true, cancellationToken: token);
        var failed = Guid.NewGuid();
        await transport.PublishAsync(new(failed, new("poison"), meta), token);
        while (counts.GetValueOrDefault(failed) < endpoint.MaxAttempts) await Task.Delay(20, token);
        await Task.Delay(1200, token);
        await inspector.QueueDeclareAsync(endpoint.DeadLetterQueue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: token);
        var dead = await ReadQuarantineAsync().WaitAsync(TimeSpan.FromSeconds(15), token);
        if (counts[failed] != 2 || dead.BasicProperties.MessageId != failed.ToString() ||
            dead.BasicProperties.CorrelationId != "test" || !dead.Body.Span.SequenceEqual("{\"Value\":\"poison\"}"u8))
            throw new InvalidOperationException("Lost poison message content.");

        foreach (var (type, body) in new[]
        {
            ("unrelated.v1", "{\"Value\":\"unexpected\"}"u8.ToArray()),
            ("accepted.v1", "{"u8.ToArray()),
            ("accepted.v1", "{\"Value\":\"rejected\"}"u8.ToArray())
        })
        {
            var id = Guid.NewGuid();
            var properties = new BasicProperties { Type = type, MessageId = id.ToString(), ContentType = "application/json" };
            await inspector.BasicPublishAsync(name, endpoint.RoutingKey, true, properties, body, token);
            var rejected = await ReadQuarantineAsync().WaitAsync(TimeSpan.FromSeconds(15), token);
            if (counts.ContainsKey(id) || rejected.BasicProperties.MessageId != id.ToString() ||
                !rejected.Body.Span.SequenceEqual(body)) throw new InvalidOperationException("Bad envelope handling.");
        }
        Console.WriteLine("Bounded retry, poison preservation, malformed JSON, constructor rejection and foreign contract isolation verified.");
        // A valid body must not reach the application when its metadata is ambiguous or over budget.
        foreach (var headers in new[]
        {
            new Dictionary<string, object?> { ["af-header-name"] = new byte[] { 0xff } },
            new Dictionary<string, object?> { ["af-header-role"] = "one"u8.ToArray(), ["af-header-Role"] = "two"u8.ToArray() },
            Enumerable.Range(0, 33).ToDictionary(i => $"af-header-k{i}", _ => (object?)"v"u8.ToArray()),
            Enumerable.Range(0, 8).ToDictionary(i => $"af-header-k{i}", _ => (object?)new string('a', 1024))
        })
        {
            var id = Guid.NewGuid();
            var properties = new BasicProperties
            {
                Type = "accepted.v1", MessageId = id.ToString(), ContentType = "application/json", Headers = headers
            };
            var body = "{\"Value\":\"unexpected\"}"u8.ToArray();
            await inspector.BasicPublishAsync(name, endpoint.RoutingKey, true, properties, body, token);
            var rejected = await ReadQuarantineAsync().WaitAsync(TimeSpan.FromSeconds(15), token);
            if (counts.ContainsKey(id) || rejected.BasicProperties.MessageId != properties.MessageId ||
                !rejected.Body.Span.SequenceEqual(body)) throw new InvalidDataException("Invalid header isolation failed.");
        }
        Console.WriteLine("Invalid UTF-8, duplicate names, excess count and aggregate header overflow quarantined.");

        var held = Guid.NewGuid();
        await transport.PublishAsync(new(held, new("hold")), token);
        await entered.Task.WaitAsync(token);
        await transport.StopAsync(token);
        await cancelled.Task.WaitAsync(token);
        await transport.StartAsync(receiver, token);
        await redelivered.Task.WaitAsync(token);
        if (counts[held] != 2) throw new InvalidOperationException("Cancelled delivery was lost.");
        await inspector.QueueUnbindAsync(name, name, endpoint.RoutingKey, cancellationToken: token);
        try
        {
            await transport.PublishAsync(new(Guid.NewGuid(), new("unroutable")), token);
            throw new InvalidOperationException("Unroutable publication returned success.");
        }
        catch (PublishException error) when (error.IsReturn)
        {
            Console.WriteLine("Shutdown cancellation, redelivery and mandatory routing failure verified.");
        }

        // Delete only this disposable probe queue. The broker cancels its consumer
        // without necessarily closing the channel or the connection.
        await inspector.QueueDeleteAsync(name, ifUnused: false, ifEmpty: false, cancellationToken: token);
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            limit.CancelAfter(TimeSpan.FromSeconds(10));
            while (transport.IsReady) await Task.Delay(50, limit.Token);
        }
        try
        {
            await transport.PublishAsync(new(Guid.NewGuid(), new("cancelled")), token);
            throw new InvalidDataException("Cancelled subscription accepted a publication.");
        }
        catch (InvalidOperationException) when (!transport.IsReady)
        {
            Console.WriteLine("Cancelled subscription rejected publication before routing.");
        }
        await transport.StopAsync(token);
        await transport.StartAsync(receiver, token);
        if (!transport.IsReady) throw new InvalidOperationException("Restart did not restore readiness.");
        var restored = Guid.NewGuid();
        await transport.PublishAsync(new(restored, new("restored")), token);
        while (!received.ContainsKey(restored)) await Task.Delay(50, token);
        if (counts[restored] != 1) throw new InvalidOperationException("Unexpected delivery after topology repair.");
        Console.WriteLine("Broker cancellation cleared readiness and restart restored delivery.");

        async Task<BasicGetResult> ReadQuarantineAsync()
        {
            while (true)
            {
                var message = await inspector.BasicGetAsync(endpoint.DeadLetterQueue, true, token);
                if (message is not null) return message;
                await Task.Delay(50, token);
            }
        }
    }
}
