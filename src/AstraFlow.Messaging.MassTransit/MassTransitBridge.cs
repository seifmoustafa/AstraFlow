using global::MassTransit;

namespace AstraFlow.Messaging.MassTransit;

/// <summary>Uses the host's scoped publish endpoint and preserves the delivery ID.</summary>
public sealed class MassTransitMessagePublisher<T> : IMessagePublisher<T> where T : class
{
    private readonly IPublishEndpoint endpoint;

    /// <summary>Uses an existing publish endpoint without creating or configuring a bus.</summary>
    public MassTransitMessagePublisher(IPublishEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        this.endpoint = endpoint;
    }

    /// <inheritdoc />
    public Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return MessageTelemetry.PublishAsync(token =>
            endpoint.Publish(delivery.Message, context => context.MessageId = delivery.MessageId, token),
            cancellationToken);
    }
}

/// <summary>Adapts one registered message consumer to a MassTransit receive endpoint.</summary>
public sealed class MassTransitMessageConsumer<T> : IConsumer<T> where T : class
{
    private readonly IMessageConsumer<T> consumer;

    /// <summary>Uses the consumer resolved by the host for this delivery.</summary>
    public MassTransitMessageConsumer(IMessageConsumer<T> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        this.consumer = consumer;
    }

    /// <summary>Rejects missing message IDs and propagates the receive cancellation token and exceptions.</summary>
    public Task Consume(ConsumeContext<T> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var id = context.MessageId ?? throw new InvalidOperationException("A transport message ID is required.");
        var delivery = new MessageDelivery<T>(id, context.Message);
        return MessageTelemetry.ConsumeAsync(token => consumer.ConsumeAsync(delivery, token), context.CancellationToken);
    }
}
