#if NET8_0_OR_GREATER
namespace AstraFlow.Assertions;

/// <summary>Asserts changing conditions with a bounded wait.</summary>
public static class Eventually
{
    /// <summary>Polls immediately and retries false results until success or the deadline. The interval defaults to 50 ms.</summary>
    /// <remarks>Probe exceptions propagate. The probe must return a task promptly and respect cancellation.
    /// A timeout stops waiting and signals cancellation but cannot terminate an uncooperative probe.</remarks>
    public static async Task UntilAsync(
        Func<CancellationToken, Task<bool>> probe, TimeSpan timeout, TimeSpan? interval = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        var delay = interval ?? TimeSpan.FromMilliseconds(50);
        if (timeout.TotalMilliseconds < 1 || timeout.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeout));
        if (delay.TotalMilliseconds < 1 || delay.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(interval));

        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var token = deadline.Token;
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var operation = probe(token) ?? throw new InvalidOperationException("Probe returned a null task.");
                try
                {
                    var satisfied = await operation.WaitAsync(token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    if (satisfied) return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    _ = operation.ContinueWith(static task => { _ = task.Exception; },
                        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted
                        | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    throw;
                }
                await Task.Delay(delay, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new AstraFlowAssertionException(
                $"Expected the condition to become true within {AsyncTimeoutAssertions.FormatTimeout(timeout)}.");
        }
    }
}
#endif
