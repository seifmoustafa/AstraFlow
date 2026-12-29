using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Messaging;
using AstraFlow.Outbox;

namespace AstraFlow.Workflows;

/// <summary>A new saga state with an optional terminal flag and atomically staged outgoing deliveries.</summary>
public sealed record WorkflowTransition<TState, TOutput>(TState State, bool Completed = false,
    IReadOnlyList<PendingMessage<TOutput>>? Messages = null) where TState : class where TOutput : class;

/// <summary>Correlates inbound events to versioned states. Transitions must be deterministic and free of external effects.</summary>
public sealed class Workflow<TState, TEvent, TOutput> : IMessageConsumer<TEvent>
    where TState : class where TEvent : class where TOutput : class
{
    private readonly IMessageStore<TOutput> store;
    private readonly Func<TEvent, string> key;
    private readonly Func<TState?, MessageDelivery<TEvent>, WorkflowTransition<TState, TOutput>> transition;
    private readonly Func<MessageDelivery<TEvent>, string> fingerprint;

    /// <summary>Supplies a trusted state key selector, pure transition and optional canonical event fingerprint.</summary>
    public Workflow(IMessageStore<TOutput> store, Func<TEvent, string> key,
        Func<TState?, MessageDelivery<TEvent>, WorkflowTransition<TState, TOutput>> transition,
        Func<MessageDelivery<TEvent>, string>? fingerprint = null)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.key = key ?? throw new ArgumentNullException(nameof(key));
        this.transition = transition ?? throw new ArgumentNullException(nameof(transition));
        this.fingerprint = fingerprint ?? (delivery =>
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(delivery.Message))));
    }

    /// <summary>Processes an event. Matching replays are successful no-ops.</summary>
    public async Task ConsumeAsync(MessageDelivery<TEvent> delivery, CancellationToken cancellationToken = default)
        => await ApplyAsync(delivery, cancellationToken).ConfigureAwait(false);

    /// <summary>Returns true for a committed transition and false for an identical event replay.</summary>
    public async Task<bool> ApplyAsync(MessageDelivery<TEvent> delivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        cancellationToken.ThrowIfCancellationRequested();
        var id = key(delivery.Message);
        var hash = fingerprint(delivery);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        for (var attempt = 0; attempt < 16; attempt++)
        {
            var snapshot = await store.ReadAsync<TState>(id, delivery.MessageId, hash, cancellationToken).ConfigureAwait(false);
            if (snapshot.Duplicate) return false;
            if (snapshot.Completed) throw new InvalidOperationException("Workflow already completed.");
            cancellationToken.ThrowIfCancellationRequested();
            var next = transition(snapshot.State, delivery) ?? throw new InvalidOperationException("Missing workflow transition.");
            var result = await store.CommitAsync(id, delivery.MessageId, hash, snapshot.Version,
                next.State, next.Completed, next.Messages ?? Array.Empty<PendingMessage<TOutput>>(), cancellationToken)
                .ConfigureAwait(false);
            if (result == CommitOutcome.Committed) return true;
            if (result == CommitOutcome.Duplicate) return false;
        }
        throw new InvalidOperationException("Concurrent transitions exhausted the workflow retry limit.");
    }
}
