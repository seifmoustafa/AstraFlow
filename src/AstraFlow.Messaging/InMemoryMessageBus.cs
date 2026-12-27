using System.Collections.Concurrent;

namespace AstraFlow.Messaging;

/// <summary>
/// An in-process publisher and test harness. Consumers run in order per publish.
/// Failures stop the remaining consumers. Parallel publishes may overlap.
/// </summary>
public sealed class InMemoryMessageBus<T> : IMessagePublisher<T> where T : class
{
    private readonly IMessageConsumer<T>[] consumers;
    private readonly ConcurrentQueue<Guid> completed = new();

    /// <summary>Captures a fixed set of consumers owned by the caller.</summary>
    public InMemoryMessageBus(IEnumerable<IMessageConsumer<T>> consumers)
    {
        ArgumentNullException.ThrowIfNull(consumers);
        this.consumers = consumers.ToArray();
        if (this.consumers.Any(c => c is null))
            throw new ArgumentException("Consumers cannot be null.", nameof(consumers));
    }

    /// <summary>Returns a snapshot of transport IDs that completed all consumers in completion order.</summary>
    public IReadOnlyList<Guid> CompletedMessageIds => completed.ToArray();

    /// <summary>Waits for every consumer before recording completion. No payloads are retained.</summary>
    public Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return MessageTelemetry.PublishAsync(async token =>
        {
            foreach (var consumer in consumers)
            {
                await MessageTelemetry.ConsumeAsync(ct => consumer.ConsumeAsync(delivery, ct), token)
                    .ConfigureAwait(false);
            }

            completed.Enqueue(delivery.MessageId);
        }, cancellationToken);
    }
}
