using AstraFlow.Messaging;

namespace AstraFlow.Delivery;

/// <summary>A terminal failure for one consumer. The error and delivery may contain sensitive data.</summary>
public sealed class DeliveryFailure<T> where T : class
{
    internal DeliveryFailure(MessageDelivery<T> delivery, Type consumerType, int attempts, Exception error)
    {
        Delivery = delivery;
        ConsumerType = consumerType;
        Attempts = attempts;
        Error = error;
    }

    /// <summary>The original envelope, including its transport identity.</summary>
    public MessageDelivery<T> Delivery { get; }

    /// <summary>The consumer whose attempt failed.</summary>
    public Type ConsumerType { get; }

    /// <summary>The number of attempts made for this consumer.</summary>
    public int Attempts { get; }

    /// <summary>The final exception reported by the operation.</summary>
    public Exception Error { get; }
}

/// <summary>Routes exhausted or non-retryable deliveries to a host-owned failure destination.</summary>
public interface IDeliveryFailureHandler<T> where T : class
{
    /// <summary>Return true only after durable acceptance. False propagates the original failure.</summary>
    Task<bool> HandleAsync(DeliveryFailure<T> failure, CancellationToken cancellationToken);
}

/// <summary>One attempt by default. Additional attempts require an explicit exception predicate.</summary>
public sealed class DeliveryPolicy
{
    /// <summary>Total attempts per consumer, including the initial invocation.</summary>
    public int MaxAttempts { get; init; } = 1;

    /// <summary>Delay between retries. The default is zero.</summary>
    public TimeSpan RetryDelay { get; init; }

    /// <summary>Classifies retryable exceptions. Cancellation always propagates.</summary>
    public Func<Exception, bool>? ShouldRetry { get; init; }

    /// <summary>Clock for retry delays.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Checks retry settings before accepting work.</summary>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxAttempts);
        ArgumentNullException.ThrowIfNull(Clock);
        if (MaxAttempts > 1 && ShouldRetry is null)
            throw new ArgumentException("Multiple attempts require a retry predicate.", nameof(ShouldRetry));
        if (RetryDelay < TimeSpan.Zero || RetryDelay > TimeSpan.FromMilliseconds(uint.MaxValue - 1))
            throw new ArgumentOutOfRangeException(nameof(RetryDelay));
    }

    /// <summary>
    /// Executes one consumer with a one-based attempt index. Returns true for success and false for
    /// a handled terminal failure. Missing or declining failure routes leave the original exception intact.
    /// </summary>
    public async Task<bool> ExecuteAsync<T>(
        MessageDelivery<T> delivery,
        Type consumerType,
        Func<int, CancellationToken, Task> attempt,
        Func<DeliveryFailure<T>, CancellationToken, Task<bool>>? routeFailure = null,
        CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(consumerType);
        ArgumentNullException.ThrowIfNull(attempt);
        Validate();
        for (var index = 1; ; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await attempt(index, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (index >= MaxAttempts || !ShouldRetry!(error))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (routeFailure is null) throw;
                    var failure = new DeliveryFailure<T>(delivery, consumerType, index, error);
                    bool handled;
                    try
                    {
                        handled = await routeFailure(failure, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception routeError) when (routeError is not OperationCanceledException)
                    {
                        throw new AggregateException("Both delivery and failure routing failed.", error, routeError);
                    }
                    if (!handled) throw;
                    return false;
                }
                if (RetryDelay > TimeSpan.Zero)
                    await Task.Delay(RetryDelay, Clock, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
