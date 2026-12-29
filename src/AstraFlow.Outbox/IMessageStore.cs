using AstraFlow.Messaging;

namespace AstraFlow.Outbox;

/// <summary>Stores a receipt in the same transaction as changes staged on a provider-specific context.</summary>
public interface ITransactionalInbox<TContext>
{
    /// <summary>Returns false on replay. A reused identifier with a different fingerprint must fail.</summary>
    Task<bool> ExecuteAsync(string partition, Guid eventId, string fingerprint,
        Func<TContext, CancellationToken, Task> stageChanges, CancellationToken cancellationToken = default);
}

/// <summary>An outgoing message with an optional UTC delivery deadline.</summary>
public sealed record PendingMessage<T>(MessageDelivery<T> Delivery, DateTimeOffset? DueAt = null) where T : class;

/// <summary>A snapshot. Version zero denotes a new key. Duplicate refers to the queried receipt.</summary>
public sealed record MessageState<TState>(long Version, TState? State, bool Completed, bool Duplicate) where TState : class;

/// <summary>Outcome of an atomic state, receipt and outgoing message write.</summary>
public enum CommitOutcome
{
    /// <summary>The write was committed.</summary>
    Committed,
    /// <summary>The event already committed with the same key and fingerprint.</summary>
    Duplicate,
    /// <summary>Another event moved the state forward. Reload before trying again.</summary>
    Conflict
}

/// <summary>Outcome of one delivery attempt.</summary>
public enum DispatchOutcome
{
    /// <summary>No message is currently eligible.</summary>
    Idle,
    /// <summary>The transport completed and the store recorded the acknowledgement.</summary>
    Published,
    /// <summary>The lease expired or another worker owns the message.</summary>
    LeaseLost
}

/// <summary>One trusted partition for independent state keys, receipt IDs and outgoing delivery IDs.</summary>
public interface IMessageStore<T> where T : class
{
    /// <summary>Reads state and checks an inbound receipt. A changed event key or fingerprint must fail.</summary>
    Task<MessageState<TState>> ReadAsync<TState>(string key, Guid eventId, string fingerprint,
        CancellationToken cancellationToken = default) where TState : class;

    /// <summary>Commits a transition only if the state version matches. Output IDs must be unique.</summary>
    Task<CommitOutcome> CommitAsync<TState>(string key, Guid eventId, string fingerprint, long expectedVersion,
        TState state, bool completed, IReadOnlyList<PendingMessage<T>> messages,
        CancellationToken cancellationToken = default) where TState : class;

    /// <summary>Queues a delivery. A repeated ID with identical content and deadline returns false.</summary>
    Task<bool> EnqueueAsync(MessageDelivery<T> delivery, DateTimeOffset? dueAt = null,
        CancellationToken cancellationToken = default);

    /// <summary>Cancels pending work before its first claim. Returns false once claimed, cancelled or unknown.</summary>
    Task<bool> CancelAsync(Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>Publishes one due message outside storage locks. Failed attempts remain leased until expiry.</summary>
    Task<DispatchOutcome> DispatchAsync(IMessagePublisher<T> publisher, TimeSpan leaseDuration,
        CancellationToken cancellationToken = default);
}
