using AstraFlow.Mediator;

namespace AstraFlow.Testing;

/// <summary>
/// Executes stream pipeline behaviors around a supplied handler without a service provider.
/// </summary>
/// <typeparam name="TRequest">The stream request type.</typeparam>
/// <typeparam name="TResponse">The stream element type.</typeparam>
public sealed class StreamPipelineTestHarness<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    private readonly IStreamPipelineBehavior<TRequest, TResponse>[] behaviors;
    private readonly Func<TRequest, CancellationToken, IAsyncEnumerable<TResponse>> terminal;

    /// <summary>
    /// Initializes a stream pipeline with the first behavior outermost.
    /// </summary>
    /// <param name="behaviors">Behaviors in registration order, captured at construction.</param>
    /// <param name="terminal">The handler method or test delegate that produces the stream.</param>
    public StreamPipelineTestHarness(
        IEnumerable<IStreamPipelineBehavior<TRequest, TResponse>> behaviors,
        Func<TRequest, CancellationToken, IAsyncEnumerable<TResponse>> terminal)
    {
        if (behaviors is null)
            throw new ArgumentNullException(nameof(behaviors));

        this.behaviors = behaviors.ToArray();
        if (this.behaviors.Any(behavior => behavior is null))
            throw new ArgumentException("Stream behaviors cannot contain null entries.", nameof(behaviors));

        this.terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
    }

    /// <summary>
    /// Invokes the typed pipeline and returns its stream without enumerating it.
    /// </summary>
    /// <param name="request">The request passed to each invoked stage.</param>
    /// <param name="cancellationToken">The token passed to behaviors and the terminal delegate.</param>
    /// <returns>The resulting stream. The caller controls enumeration and disposal.</returns>
    public IAsyncEnumerable<TResponse> Execute(TRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        StreamHandlerDelegate<TResponse> next = () => terminal(request, cancellationToken);
        for (var index = behaviors.Length - 1; index >= 0; index--)
        {
            var behavior = behaviors[index];
            var currentNext = next;
            next = () => behavior.Handle(request, currentNext, cancellationToken);
        }

        return next();
    }
}
