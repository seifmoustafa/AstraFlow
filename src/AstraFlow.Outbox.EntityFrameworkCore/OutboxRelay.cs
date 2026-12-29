using System.Diagnostics;
using AstraFlow.Messaging;
using Microsoft.EntityFrameworkCore;

namespace AstraFlow.Outbox.EntityFrameworkCore;

/// <summary>Application-encoded bytes and their allowlisted contract name.</summary>
public sealed class StoredMessage
{
    internal StoredMessage(string kind, byte[] payload)
    {
        Kind = kind;
        Payload = payload;
    }

    /// <summary>The host-defined contract used to select a serializer or destination.</summary>
    public string Kind { get; }

    /// <summary>Original message bytes. Never logged or added to spans by this relay.</summary>
    public ReadOnlyMemory<byte> Payload { get; }
}

/// <summary>Outcome of trying to relay a single outbox row.</summary>
public enum RelayOutcome
{
    /// <summary>Nothing was available, or another worker won the claim.</summary>
    Idle,
    /// <summary>The publish completed and this worker removed the row.</summary>
    Published,
    /// <summary>The row is scheduled for another attempt.</summary>
    Deferred,
    /// <summary>The row reached its failure limit or was classified as permanent.</summary>
    Quarantined,
    /// <summary>The lease expired or another worker took ownership before settlement.</summary>
    LeaseLost
}

/// <summary>Explicit lease and retry policy for one relay. By default a failed publish is quarantined.</summary>
public sealed class RelayOptions
{
    /// <summary>Time before an abandoned claim can be recovered.</summary>
    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Delay before a transient failure can be retried.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Maximum number of classified failures before quarantine.</summary>
    public int MaxFailures { get; init; } = 3;

    /// <summary>Host decision about which publish failures are safe to retry.</summary>
    public Func<Exception, bool> IsTransient { get; init; } = _ => false;
}

/// <summary>Relays committed rows with conditional leases and at-least-once semantics.</summary>
public sealed class OutboxRelay<TContext> where TContext : DbContext
{
    private static readonly ActivitySource Source = new("AstraFlow.Outbox");
    private readonly IDbContextFactory<TContext> factory;
    private readonly IMessagePublisher<StoredMessage> publisher;
    private readonly RelayOptions options;
    private readonly TimeProvider clock;

    /// <summary>Creates a relay with isolated contexts and a host-owned publisher.</summary>
    public OutboxRelay(IDbContextFactory<TContext> factory, IMessagePublisher<StoredMessage> publisher,
        RelayOptions? options = null, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(publisher);
        this.factory = factory;
        this.publisher = publisher;
        this.options = options ?? new RelayOptions();
        this.clock = clock ?? TimeProvider.System;
        if (this.options.LeaseDuration <= TimeSpan.Zero || this.options.LeaseDuration > TimeSpan.FromDays(30)
            || this.options.RetryDelay <= TimeSpan.Zero || this.options.RetryDelay > TimeSpan.FromDays(30)
            || this.options.MaxFailures < 1 || this.options.IsTransient is null)
            throw new ArgumentOutOfRangeException(nameof(options));
    }

    /// <summary>
    /// Publishes at most one row. Cancellation and database errors propagate.
    /// Only the current lease owner may complete, reschedule or quarantine a delivery.
    /// </summary>
    public async Task<RelayOutcome> DispatchAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var due = now.UtcTicks;
        var rows = db.Set<OutboxRow>();
        var ready = rows.Where(row => !row.Quarantined && row.VisibleAt <= due);
        var next = await ready.AsNoTracking().OrderBy(row => row.VisibleAt).ThenBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (next is null) return RelayOutcome.Idle;

        var lease = Guid.NewGuid();
        var expiry = now.Add(options.LeaseDuration).UtcTicks;
        var claimed = await ready.Where(row => row.Id == next.Id && row.Lease == next.Lease)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Lease, lease)
                .SetProperty(row => row.VisibleAt, expiry), cancellationToken).ConfigureAwait(false);
        if (claimed != 1) return RelayOutcome.Idle;
        cancellationToken.ThrowIfCancellationRequested();
        if (clock.GetUtcNow().UtcTicks >= expiry) return RelayOutcome.LeaseLost;

        // Check the local deadline before settlement. The token also fences a takeover
        // between sampling the clock and executing the database command.
        var owned = rows.Where(row => row.Id == next.Id && row.Lease == lease && row.VisibleAt == expiry);
        ActivityContext.TryParse(next.TraceParent, null, out var parent);
        using var activity = Source.StartActivity("outbox.dispatch", ActivityKind.Internal, parent);
        var delivery = new MessageDelivery<StoredMessage>(next.Id, new StoredMessage(next.Kind, next.Payload));
        try
        {
            await MessageTelemetry.PublishAsync(token => publisher.PublishAsync(delivery, token), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            if (clock.GetUtcNow().UtcTicks >= expiry) return RelayOutcome.LeaseLost;
            var failures = next.Failures + 1;
            var quarantine = failures >= options.MaxFailures || !options.IsTransient(error);
            cancellationToken.ThrowIfCancellationRequested();
            var settledAt = clock.GetUtcNow();
            if (settledAt.UtcTicks >= expiry) return RelayOutcome.LeaseLost;
            var retry = settledAt.Add(options.RetryDelay).UtcTicks;
            var updated = await owned.ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Failures, failures)
                .SetProperty(row => row.Quarantined, quarantine)
                .SetProperty(row => row.VisibleAt, retry), cancellationToken).ConfigureAwait(false);
            if (updated == 0) return RelayOutcome.LeaseLost;
            return quarantine ? RelayOutcome.Quarantined : RelayOutcome.Deferred;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (clock.GetUtcNow().UtcTicks >= expiry) return RelayOutcome.LeaseLost;
        var removed = await owned.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        return removed == 1 ? RelayOutcome.Published : RelayOutcome.LeaseLost;
    }

    /// <summary>Requeues a quarantined row by ID after the host has verified the cause of failure.</summary>
    public async Task<bool> RequeueAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var lease = Guid.NewGuid();
        var visibleAt = clock.GetUtcNow().UtcTicks;
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var changed = await db.Set<OutboxRow>().Where(row => row.Id == messageId && row.Quarantined)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Failures, 0)
                .SetProperty(row => row.Quarantined, false)
                .SetProperty(row => row.VisibleAt, visibleAt)
                .SetProperty(row => row.Lease, lease), cancellationToken).ConfigureAwait(false);
        return changed == 1;
    }

    /// <summary>
    /// Polls until cancellation, suitable for awaiting in a background service.
    /// Storage failures propagate. Use a scope-safe publisher for the lifetime of this loop.
    /// </summary>
    public async Task RunAsync(TimeSpan idleDelay, Action<RelayOutcome> observe, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(observe);
        if (idleDelay <= TimeSpan.Zero || idleDelay > TimeSpan.FromDays(30))
            throw new ArgumentOutOfRangeException(nameof(idleDelay));
        while (true)
        {
            var outcome = await DispatchAsync(stoppingToken).ConfigureAwait(false);
            observe(outcome);
            if (outcome == RelayOutcome.Idle)
                await Task.Delay(idleDelay, clock, stoppingToken).ConfigureAwait(false);
        }
    }
}
