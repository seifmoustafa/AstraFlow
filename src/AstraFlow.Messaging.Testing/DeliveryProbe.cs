namespace AstraFlow.Messaging.Testing;

/// <summary>Terminal result of one invocation observed by a delivery probe.</summary>
public enum DeliveryOutcome
{
    /// <summary>The consumer returned normally.</summary>
    Completed,
    /// <summary>The consumer failed.</summary>
    Failed,
    /// <summary>The consumer threw a cancellation exception.</summary>
    Cancelled
}

/// <summary>One completion, without payload, headers or exception details.</summary>
public readonly record struct DeliveryObservation(Guid MessageId, long Attempt, DeliveryOutcome Outcome);

/// <summary>
/// A test-only consumer decorator and local publisher. Attempts are numbered globally in admission order.
/// History retains the latest completions. Waiters observe the retained window, not a durable journal.
/// </summary>
public sealed class DeliveryProbe<T> : IMessageConsumer<T>, IMessagePublisher<T> where T : class
{
    private readonly IMessageConsumer<T>? consumer;
    private readonly Func<long, Exception?>? fault;
    private readonly int capacity;
    private readonly Queue<DeliveryObservation> history = new();
    private TaskCompletionSource? changed;
    private long attempts;

    /// <summary>Optionally injects an exception before a given attempt. The delegate must be thread-safe.</summary>
    public DeliveryProbe(IMessageConsumer<T>? consumer = null, int capacity = 256, Func<long, Exception?>? fault = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        this.capacity = capacity;
        this.consumer = consumer;
        this.fault = fault;
    }

    /// <summary>Returns a snapshot in completion order.</summary>
    public IReadOnlyList<DeliveryObservation> Observations
    {
        get { lock (history) return history.ToArray(); }
    }

    /// <summary>Drives the local consumer without serializing or using a broker.</summary>
    public Task PublishAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default) =>
        ConsumeAsync(delivery, cancellationToken);

    /// <summary>Records the result and propagates the original failure or cancellation.</summary>
    public async Task ConsumeAsync(MessageDelivery<T> delivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        cancellationToken.ThrowIfCancellationRequested();
        var attempt = Interlocked.Increment(ref attempts);
        var outcome = DeliveryOutcome.Failed;
        try
        {
            if (fault?.Invoke(attempt) is { } failure) throw failure;
            if (consumer is not null)
                await consumer.ConsumeAsync(delivery, cancellationToken).ConfigureAwait(false);
            outcome = DeliveryOutcome.Completed;
        }
        catch (OperationCanceledException)
        {
            outcome = DeliveryOutcome.Cancelled;
            throw;
        }
        finally
        {
            TaskCompletionSource? signal;
            lock (history)
            {
                if (history.Count == capacity) history.Dequeue();
                history.Enqueue(new(delivery.MessageId, attempt, outcome));
                signal = changed;
                changed = null;
            }
            signal?.TrySetResult();
        }
    }

    /// <summary>Waits for a matching retained result within one overall timeout, including unrelated deliveries.</summary>
    public async Task<DeliveryObservation> WaitAsync(Guid messageId, DeliveryOutcome outcome,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("Expected a message ID.", nameof(messageId));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            while (true)
            {
                deadline.Token.ThrowIfCancellationRequested();
                Task signal;
                lock (history)
                {
                    foreach (var entry in history)
                        if (entry.MessageId == messageId && entry.Outcome == outcome) return entry;
                    signal = (changed ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
                }
                await signal.WaitAsync(deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("No matching delivery was observed before the deadline.");
        }
    }
}
