using AstraFlow.Mediator;

namespace AstraFlow.Testing;

/// <summary>
/// Executes pipeline behaviors around a supplied terminal delegate.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class PipelineTestHarness<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> behaviors;
    private readonly Func<TRequest, CancellationToken, Task<TResponse>> terminal;

    /// <summary>
    /// Initializes a new pipeline harness.
    /// </summary>
    public PipelineTestHarness(
        IEnumerable<IPipelineBehavior<TRequest, TResponse>> behaviors,
        Func<TRequest, CancellationToken, Task<TResponse>> terminal)
    {
        if (behaviors is null)
        {
            throw new ArgumentNullException(nameof(behaviors));
        }

        this.behaviors = behaviors.ToArray();
        this.terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
    }

    /// <summary>
    /// Executes the behavior chain in the provided order.
    /// </summary>
    public Task<TResponse> Execute(
        TRequest request,
        CancellationToken cancellationToken = default) => Run(request, cancellationToken, null, null);

    /// <summary>Executes the pipeline and records behavior entries and terminal calls, including retries.</summary>
    /// <remarks>Exceptions propagate. Each call has separate state. For concurrent calls to next, entries use observation order.</remarks>
    public async Task<PipelineExecution<TResponse>> ExecuteWithTraceAsync(
        TRequest request, CancellationToken cancellationToken = default)
    {
        var trace = new System.Collections.Concurrent.ConcurrentQueue<Type>();
        var terminals = 0;
        var response = await Run(request, cancellationToken, trace.Enqueue,
            () => Interlocked.Increment(ref terminals)).ConfigureAwait(false);
        return new PipelineExecution<TResponse>(response, Array.AsReadOnly(trace.ToArray()), terminals);
    }

    private Task<TResponse> Run(
        TRequest request, CancellationToken cancellationToken, Action<Type>? onEntry, Action? onTerminal)
    {
        RequestHandlerDelegate<TResponse> next = () =>
        {
            onTerminal?.Invoke();
            return terminal(request, cancellationToken);
        };

        for (var index = behaviors.Count - 1; index >= 0; index--)
        {
            var behavior = behaviors[index];
            var currentNext = next;
            next = () =>
            {
                onEntry?.Invoke(behavior.GetType());
                return behavior.Handle(request, currentNext, cancellationToken);
            };
        }

        return next();
    }
}
