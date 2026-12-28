using System.Collections.Concurrent;
using AstraFlow.Messaging;
using AstraFlow.Transport;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

internal static class BrokerChecks
{
    private sealed record Example(string Value);
    private sealed class Consumer(Func<MessageDelivery<Example>, CancellationToken, Task> handle) : IMessageConsumer<Example>
    {
        public Task ConsumeAsync(MessageDelivery<Example> delivery, CancellationToken cancellationToken) =>
            handle(delivery, cancellationToken);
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
        var failed = Guid.NewGuid();
        await transport.PublishAsync(new(failed, new("poison"), meta), token);
        var dead = await ReadQuarantineAsync();
        if (counts[failed] != 2 || dead.BasicProperties.MessageId != failed.ToString() ||
            dead.BasicProperties.CorrelationId != "test" || !dead.Body.Span.SequenceEqual("{\"Value\":\"poison\"}"u8))
            throw new InvalidOperationException("Lost poison message content.");

        foreach (var type in new[] { "unrelated.v1", "accepted.v1" })
        {
            var id = Guid.NewGuid();
            var properties = new BasicProperties { Type = type, MessageId = id.ToString(), ContentType = "application/json" };
            var body = type == "accepted.v1" ? "{"u8.ToArray() : "{\"Value\":\"unexpected\"}"u8.ToArray();
            await inspector.BasicPublishAsync(name, endpoint.RoutingKey, true, properties, body, token);
            var rejected = await ReadQuarantineAsync();
            if (counts.ContainsKey(id) || rejected.BasicProperties.MessageId != id.ToString() ||
                !rejected.Body.Span.SequenceEqual(body)) throw new InvalidOperationException("Bad envelope handling.");
        }
        Console.WriteLine("Bounded retry, poison preservation, malformed JSON and foreign contract isolation verified.");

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
