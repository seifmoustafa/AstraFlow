using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Messaging;

namespace AstraFlow.Outbox;

/// <summary>Opaque partition content with a compare-and-swap token.</summary>
public sealed record StoreSnapshot(Guid Revision, byte[] Content);

/// <summary>Storage adapter for one partition. Implementations must atomically replace the entire snapshot.</summary>
public interface ISnapshotStore
{
    /// <summary>Reads an isolated copy, returning null only if the partition has never been written.</summary>
    Task<StoreSnapshot?> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Replaces a matching revision. Guid.Empty requires an absent partition.</summary>
    Task<bool> TryReplaceAsync(Guid expectedRevision, StoreSnapshot next, CancellationToken cancellationToken);
}

/// <summary>Versioned JSON state and an at-least-once delivery queue for small, isolated partitions.</summary>
public class DurableMessageStore<T> : IMessageStore<T> where T : class
{
    private readonly ISnapshotStore storage;
    private readonly TimeProvider clock;

    /// <summary>Uses the supplied atomic storage and UTC clock.</summary>
    public DurableMessageStore(ISnapshotStore storage, TimeProvider? clock = null)
    {
        this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
        this.clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<MessageState<TState>> ReadAsync<TState>(string key, Guid eventId, string fingerprint,
        CancellationToken cancellationToken = default) where TState : class
    {
        ValidateEvent(key, eventId, fingerprint);
        var (_, data) = await LoadAsync(cancellationToken).ConfigureAwait(false);
        var duplicate = IsReplay(data, key, eventId, fingerprint);
        if (!data.States.TryGetValue(key, out var current))
            return new(0, null, false, duplicate);
        ValidateContract<TState>(current);
        var state = JsonSerializer.Deserialize<TState>(current.Json)
            ?? throw new InvalidDataException("Missing workflow state.");
        return new(current.Version, state, current.Completed, duplicate);
    }

    /// <inheritdoc/>
    public Task<CommitOutcome> CommitAsync<TState>(string key, Guid eventId, string fingerprint, long expectedVersion,
        TState state, bool completed, IReadOnlyList<PendingMessage<T>> messages,
        CancellationToken cancellationToken = default) where TState : class
    {
        ValidateEvent(key, eventId, fingerprint);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedVersion);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(messages);
        cancellationToken.ThrowIfCancellationRequested();
        var pending = messages.Select(item => Encode(item.Delivery, item.DueAt)).ToArray();
        var json = JsonSerializer.SerializeToUtf8Bytes(state);
        return UpdateAsync<CommitOutcome>(data =>
        {
            if (IsReplay(data, key, eventId, fingerprint)) return (false, CommitOutcome.Duplicate);
            data.States.TryGetValue(key, out var current);
            if ((current?.Version ?? 0) != expectedVersion) return (false, CommitOutcome.Conflict);
            if (current is not null) ValidateContract<TState>(current);
            if (current?.Completed == true) throw new InvalidOperationException("Workflow already completed.");
            foreach (var message in pending)
                if (!Add(data, message)) throw new InvalidOperationException("Outgoing delivery IDs must be unique.");
            data.States[key] = new(checked(expectedVersion + 1), typeof(TState).FullName!, json, completed);
            data.Receipts.Add(eventId, new(key, fingerprint));
            return (true, CommitOutcome.Committed);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> EnqueueAsync(MessageDelivery<T> delivery, DateTimeOffset? dueAt = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var message = Encode(delivery, dueAt);
        return UpdateAsync<bool>(data => Add(data, message) ? (true, true) : (false, false), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> CancelAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("A delivery ID is required.", nameof(messageId));
        return UpdateAsync<bool>(data =>
        {
            if (!data.Pending.TryGetValue(messageId, out var row) || row.Lease != Guid.Empty)
                return (false, false);
            data.Pending.Remove(messageId);
            return (true, true);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DispatchOutcome> DispatchAsync(IMessagePublisher<T> publisher, TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        if (leaseDuration <= TimeSpan.Zero || leaseDuration > TimeSpan.FromDays(30))
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));
        var lease = Guid.NewGuid();
        var claim = await UpdateAsync<Row?>(data =>
        {
            var now = clock.GetUtcNow();
            var first = data.Pending.Values.Where(row => row.VisibleAt <= now.UtcTicks)
                .OrderBy(row => row.VisibleAt).ThenBy(row => row.Id).FirstOrDefault();
            if (first is null) return (false, null);
            var claimed = first with { Lease = lease, VisibleAt = now.Add(leaseDuration).UtcTicks };
            data.Pending[first.Id] = claimed;
            return (true, claimed);
        }, cancellationToken).ConfigureAwait(false);
        if (claim is null) return DispatchOutcome.Idle;
        cancellationToken.ThrowIfCancellationRequested();
        if (claim.VisibleAt <= clock.GetUtcNow().UtcTicks) return DispatchOutcome.LeaseLost;
        var payload = JsonSerializer.Deserialize<T>(claim.Message)
            ?? throw new InvalidDataException("Missing outgoing message.");
        var delivery = new MessageDelivery<T>(claim.Id, payload, claim.Metadata);
        await MessageTelemetry.PublishAsync(token => publisher.PublishAsync(delivery, token), cancellationToken)
            .ConfigureAwait(false);
        return await UpdateAsync<DispatchOutcome>(data =>
        {
            if (!data.Pending.TryGetValue(claim.Id, out var row) || row.Lease != lease ||
                row.VisibleAt <= clock.GetUtcNow().UtcTicks) return (false, DispatchOutcome.LeaseLost);
            data.Pending.Remove(claim.Id);
            return (true, DispatchOutcome.Published);
        }, cancellationToken).ConfigureAwait(false);
    }

    private Row Encode(MessageDelivery<T> delivery, DateTimeOffset? dueAt)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return new(delivery.MessageId, JsonSerializer.SerializeToUtf8Bytes(delivery.Message), delivery.Metadata,
            dueAt?.UtcTicks, dueAt?.UtcTicks ?? clock.GetUtcNow().UtcTicks, Guid.Empty);
    }

    private static bool Add(Partition data, Row message)
    {
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { message.Message, message.Metadata, message.DueAt })));
        if (data.Deliveries.TryGetValue(message.Id, out var existing))
        {
            if (!string.Equals(existing, hash, StringComparison.Ordinal))
                throw new InvalidOperationException("Conflicting outgoing delivery ID.");
            return false;
        }
        data.Deliveries.Add(message.Id, hash);
        data.Pending.Add(message.Id, message);
        return true;
    }

    private static void ValidateEvent(string key, Guid eventId, string fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        if (eventId == Guid.Empty) throw new ArgumentException("An event ID is required.", nameof(eventId));
    }

    private static void ValidateContract<TState>(State current)
    {
        if (current.Type != typeof(TState).FullName) throw new InvalidOperationException("State contract mismatch.");
    }

    private static bool IsReplay(Partition data, string key, Guid eventId, string fingerprint)
    {
        if (!data.Receipts.TryGetValue(eventId, out var prior)) return false;
        if (prior.Key != key || prior.Fingerprint != fingerprint)
            throw new InvalidOperationException("Conflicting incoming event ID.");
        return true;
    }

    private async Task<TResult> UpdateAsync<TResult>(Func<Partition, (bool Changed, TResult Result)> change,
        CancellationToken token)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var (revision, data) = await LoadAsync(token).ConfigureAwait(false);
            var (changed, result) = change(data);
            if (!changed) return result;
            var next = new StoreSnapshot(Guid.NewGuid(), JsonSerializer.SerializeToUtf8Bytes(data));
            token.ThrowIfCancellationRequested();
            if (await storage.TryReplaceAsync(revision, next, token).ConfigureAwait(false)) return result;
        }
        throw new InvalidOperationException("Concurrent writes exhausted the partition retry limit.");
    }

    private async Task<(Guid, Partition)> LoadAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var snapshot = await storage.LoadAsync(token).ConfigureAwait(false);
        if (snapshot is null) return (Guid.Empty, new Partition { Contract = typeof(T).FullName! });
        var data = JsonSerializer.Deserialize<Partition>(snapshot.Content);
        if (snapshot.Revision == Guid.Empty || data is null || data.Contract != typeof(T).FullName)
            throw new InvalidDataException("Invalid partition revision or message contract.");
        return (snapshot.Revision, data);
    }

    private sealed record Receipt(string Key, string Fingerprint);
    private sealed record State(long Version, string Type, byte[] Json, bool Completed);
    private sealed record Row(Guid Id, byte[] Message, MessageMetadata Metadata, long? DueAt, long VisibleAt, Guid Lease);
    private sealed class Partition
    {
        public required string Contract { get; init; }
        public Dictionary<string, State> States { get; init; } = new();
        public Dictionary<Guid, Receipt> Receipts { get; init; } = new();
        public Dictionary<Guid, Row> Pending { get; init; } = new();
        public Dictionary<Guid, string> Deliveries { get; init; } = new();
    }
}
