using AstraFlow.Messaging;
using AstraFlow.Outbox;

namespace AstraFlow.Scheduling;

/// <summary>One-shot delayed deliveries with durable IDs and best-effort cancellation before claim.</summary>
public sealed class MessageScheduler<T> where T : class
{
    private readonly IMessageStore<T> store;
    private readonly TimeProvider clock;

    /// <summary>Use the same UTC clock for scheduling and the store.</summary>
    public MessageScheduler(IMessageStore<T> store, TimeProvider? clock = null)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.clock = clock ?? TimeProvider.System;
    }

    /// <summary>Schedules a message. A deadline in the past is eligible immediately.</summary>
    public Task<bool> ScheduleAsync(MessageDelivery<T> delivery, DateTimeOffset dueAt,
        CancellationToken cancellationToken = default)
        => store.EnqueueAsync(delivery, dueAt.ToUniversalTime(), cancellationToken);

    /// <summary>Schedules a relative delay. Persist an absolute deadline for replayable scheduling commands.</summary>
    public Task<bool> DelayAsync(MessageDelivery<T> delivery, TimeSpan delay, CancellationToken cancellationToken = default)
    {
        if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay));
        return ScheduleAsync(delivery, clock.GetUtcNow().Add(delay), cancellationToken);
    }

    /// <summary>Returns false if the message is absent or dispatch has already started.</summary>
    public Task<bool> CancelAsync(Guid messageId, CancellationToken cancellationToken = default)
        => store.CancelAsync(messageId, cancellationToken);

    /// <summary>Attempts to send one due delivery, retaining the lease on publication failure.</summary>
    public Task<DispatchOutcome> DispatchAsync(IMessagePublisher<T> publisher, TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
        => store.DispatchAsync(publisher, leaseDuration, cancellationToken);

    /// <summary>Polls until cancellation or failure. The host controls restart and failure policy.</summary>
    public async Task RunAsync(IMessagePublisher<T> publisher, TimeSpan leaseDuration, TimeSpan pollInterval,
        CancellationToken cancellationToken)
    {
        if (pollInterval <= TimeSpan.Zero || pollInterval > TimeSpan.FromDays(30))
            throw new ArgumentOutOfRangeException(nameof(pollInterval));
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await DispatchAsync(publisher, leaseDuration, cancellationToken).ConfigureAwait(false);
            if (result != DispatchOutcome.Published)
                await Task.Delay(pollInterval, clock, cancellationToken).ConfigureAwait(false);
        }
    }
}
