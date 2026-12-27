using AstraFlow.Mediator;

namespace AstraFlow.Resilience;

/// <summary>Per-dispatch policy. The default sends once with the caller's token.</summary>
public sealed class RequestPolicy
{
    /// <summary>Gets the cooperative deadline for all attempts and delays together.</summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>Gets the total attempt limit, including the first send. Defaults to one.</summary>
    public int MaxAttempts { get; init; } = 1;

    /// <summary>Gets the delay between eligible attempts.</summary>
    public TimeSpan RetryDelay { get; init; }

    /// <summary>Gets the predicate that identifies retryable exceptions. Cancellation is never retried.</summary>
    public Func<Exception, bool>? ShouldRetry { get; init; }

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxAttempts);
        if (MaxAttempts > 1 && ShouldRetry is null)
            throw new ArgumentException("Multiple attempts require an explicit retry predicate.", nameof(ShouldRetry));
        var maxDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        if (RetryDelay < TimeSpan.Zero || RetryDelay > maxDelay)
            throw new ArgumentOutOfRangeException(nameof(RetryDelay));
        if (Timeout.HasValue && (Timeout.Value <= TimeSpan.Zero || Timeout.Value > maxDelay))
            throw new ArgumentOutOfRangeException(nameof(Timeout));
    }
}

/// <summary>Applies a request policy around the complete mediator dispatch.</summary>
public static class ResilientSenderExtensions
{
    /// <summary>
    /// Sends the request. Each retry repeats the complete pipeline in the same scope.
    /// An optional final exception handler can supply a fallback via SetHandled.
    /// </summary>
    public static Task<TResponse> SendWithPolicyAsync<TResponse>(
        this ISender sender, IRequest<TResponse> request, RequestPolicy policy,
        CancellationToken cancellationToken = default,
        Action<Exception, RequestExceptionHandlerState<TResponse>>? onFailure = null)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(policy);
        policy.Validate();
        return Execute(token => sender.Send(request, token), policy, cancellationToken, onFailure);
    }

    /// <summary>Sends a void request. Only retry handlers that are safe to execute again.</summary>
    public static Task SendWithPolicyAsync(
        this ISender sender, IRequest request, RequestPolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(policy);
        policy.Validate();
        return Execute(async token =>
        {
            await sender.Send(request, token).ConfigureAwait(false);
            return true;
        }, policy, cancellationToken, null);
    }

    private static async Task<TResponse> Execute<TResponse>(
        Func<CancellationToken, Task<TResponse>> send,
        RequestPolicy policy,
        CancellationToken caller,
        Action<Exception, RequestExceptionHandlerState<TResponse>>? onFailure)
    {
        using var deadline = policy.Timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(caller);
        if (policy.Timeout is { } timeout)
            deadline!.CancelAfter(timeout);

        var token = deadline?.Token ?? caller;
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    return await send(token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    token.ThrowIfCancellationRequested();
                    if (attempt >= policy.MaxAttempts || !policy.ShouldRetry!(exception))
                    {
                        if (onFailure is not null)
                        {
                            var state = new RequestExceptionHandlerState<TResponse>();
                            onFailure(exception, state);
                            if (state.Handled)
                                return state.Response!;
                        }
                        throw;
                    }
                    await Task.Delay(policy.RetryDelay, token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException exception) when (deadline?.IsCancellationRequested == true && !caller.IsCancellationRequested)
        {
            throw new TimeoutException("The request exceeded its configured deadline.", exception);
        }
    }
}
