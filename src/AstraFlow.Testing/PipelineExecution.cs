namespace AstraFlow.Testing;

/// <summary>Response and entry order for a completed pipeline harness execution.</summary>
public sealed class PipelineExecution<TResponse>
{
    internal PipelineExecution(TResponse response, IReadOnlyList<Type> behaviors, int terminalCalls)
    {
        Response = response;
        Behaviors = behaviors;
        TerminalCalls = terminalCalls;
    }

    /// <summary>Gets the pipeline response.</summary>
    public TResponse Response { get; }

    /// <summary>Gets behavior types in invocation order, including repeated attempts.</summary>
    public IReadOnlyList<Type> Behaviors { get; }

    /// <summary>Gets the number of times the terminal delegate was invoked.</summary>
    public int TerminalCalls { get; }

    /// <summary>Asserts the exact sequence of entered behavior types.</summary>
    public void ShouldHaveEnteredInOrder(params Type[] expected)
    {
        if (expected is null) throw new ArgumentNullException(nameof(expected));
        if (!Behaviors.SequenceEqual(expected))
            throw new AstraFlowAssertionException(
                $"Expected {expected.Length} pipeline entries in the supplied order. Observed {Behaviors.Count} entries in a different sequence.");
    }
}
