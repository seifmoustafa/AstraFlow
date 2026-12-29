using System.Diagnostics;

namespace AstraFlow.Messaging;

/// <summary>A transport delivery. Business idempotency belongs to the message contract.</summary>
public sealed class MessageDelivery<T> where T : class
{
    /// <summary>Creates a delivery with the supplied non-empty transport identifier.</summary>
    public MessageDelivery(Guid messageId, T message)
        : this(messageId, message, MessageMetadata.Empty) { }

    /// <summary>Creates a delivery with immutable, explicitly selected transport metadata.</summary>
    [System.Text.Json.Serialization.JsonConstructor]
    public MessageDelivery(Guid messageId, T message, MessageMetadata metadata)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("A message ID is required.", nameof(messageId));
        ArgumentNullException.ThrowIfNull(message);
        MessageId = messageId;
        Message = message;
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    /// <summary>Transport context. Treat inbound values as untrusted.</summary>
    public MessageMetadata Metadata { get; }

    /// <summary>The transport ID, preserved across retries of this delivery.</summary>
    public Guid MessageId { get; }

    /// <summary>The payload. Treat published messages as immutable.</summary>
    public T Message { get; }
}

/// <summary>Publishes one typed message with an explicit delivery identity.</summary>
public interface IMessagePublisher<T> where T : class
{
    /// <summary>Publishes through the configured transport, propagating failures to the caller.</summary>
    Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default);
}

/// <summary>Handles a delivery. A successful task means processing completed.</summary>
public interface IMessageConsumer<T> where T : class
{
    /// <summary>Processes a message, propagating failures and cancellation.</summary>
    Task ConsumeAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default);
}

/// <summary>Records payload-free messaging spans using the current activity as parent.</summary>
public static class MessageTelemetry
{
    private static readonly ActivitySource Source = new("AstraFlow.Messaging");

    /// <summary>Traces one publish and preserves the original failure.</summary>
    public static Task PublishAsync(Func<CancellationToken, Task> publish, CancellationToken cancellationToken = default)
        => TraceAsync("messaging.publish", ActivityKind.Producer, publish, cancellationToken);

    /// <summary>Traces one consume and preserves the original failure.</summary>
    public static Task ConsumeAsync(Func<CancellationToken, Task> consume, CancellationToken cancellationToken = default)
        => TraceAsync("messaging.consume", ActivityKind.Consumer, consume, cancellationToken);

    private static async Task TraceAsync(string name, ActivityKind kind, Func<CancellationToken, Task> action,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(action);
        token.ThrowIfCancellationRequested();
        using var activity = Source.StartActivity(name, kind);
        try
        {
            await action(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            activity?.SetTag("messaging.cancelled", true);
            throw;
        }
        catch
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            throw;
        }
    }
}
