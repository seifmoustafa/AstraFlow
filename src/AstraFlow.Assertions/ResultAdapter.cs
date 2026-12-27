namespace AstraFlow.Assertions;

/// <summary>Checks an application-defined result type without depending on a particular result library.</summary>
/// <remarks>Value access is deferred until success. Failures never format the result or its error.</remarks>
public sealed class ResultAdapter<TResult, TValue>
{
    private readonly Func<TResult, bool> isSuccess;
    private readonly Func<TResult, TValue> getValue;

    /// <summary>Defines how to test for success and extract a successful value.</summary>
    public ResultAdapter(Func<TResult, bool> isSuccess, Func<TResult, TValue> getValue)
    {
        this.isSuccess = isSuccess ?? throw new ArgumentNullException(nameof(isSuccess));
        this.getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
    }

    /// <summary>Asserts success and returns the value for further checks.</summary>
    public TValue ShouldSucceed(TResult result)
    {
        if (result is null || !isSuccess(result))
            throw new AstraFlowAssertionException("Expected a successful result.");
        return getValue(result);
    }

    /// <summary>Asserts failure and returns the result so the caller can inspect its error.</summary>
    public TResult ShouldFail(TResult result)
    {
        if (result is null || isSuccess(result))
            throw new AstraFlowAssertionException("Expected a failed result.");
        return result;
    }
}
