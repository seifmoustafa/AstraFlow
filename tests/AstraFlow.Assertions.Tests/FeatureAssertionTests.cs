using Xunit;

namespace AstraFlow.Assertions.Tests;

public class FeatureAssertionTests
{
    [Fact]
    public void ResultAdapter_OnlyReadsSuccessValueWhenSuccessful()
    {
        var adapter = new ResultAdapter<Outcome, int>(r => r.Ok, r => r.Value);
        var failed = new Outcome(false);
        Assert.Equal(42, adapter.ShouldSucceed(new Outcome(true)));
        Assert.Same(failed, adapter.ShouldFail(failed));
        Assert.Throws<AstraFlowAssertionException>(() => adapter.ShouldSucceed(failed));
        Assert.Throws<AstraFlowAssertionException>(() => adapter.ShouldFail(new Outcome(true)));
    }

    [Fact]
    public void PerPathOrdering_PreservesOrderForOtherMembersAndSupportsNestedCollections()
    {
        var first = new { Rows = new[] { new { Tags = new[] { 1, 2, 1 } } }, History = new[] { "a", "b" } };
        var second = new { Rows = new[] { new { Tags = new[] { 2, 1, 1 } } }, first.History };
        var third = new { second.Rows, History = new[] { "b", "a" } };
        first.Should().BeEquivalentTo(second, o => o.IgnoringCollectionOrderAt("Rows.Tags"));
        Assert.Throws<AstraFlowAssertionException>(() =>
            first.Should().BeEquivalentTo(third, o => o.IgnoringCollectionOrderAt("Rows.Tags")));
        Assert.Throws<AstraFlowAssertionException>(() =>
            first.Should().BeEquivalentTo(third, o => o.IgnoringCollectionOrder().WithStrictOrderingAt("History")));
        Assert.Throws<AstraFlowAssertionException>(() =>
            first.Should().BeEquivalentTo(second, o => o.IgnoringCollectionOrderAt("Rows.Tags").WithStrictOrdering()));
    }

    [Fact]
    public async Task Eventually_RetriesFalseButPropagatesUnexpectedExceptions()
    {
        var attempts = 0;
        await Eventually.UntilAsync(_ => Task.FromResult(++attempts == 3),
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(1));
        Assert.Equal(3, attempts);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Eventually.UntilAsync(
            _ => throw new InvalidOperationException(), TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public async Task Eventually_TimesOutAnUncooperativeProbeAndDoesNotStartAnother()
    {
        var attempts = 0;
        var latch = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
                Eventually.UntilAsync(_ => { attempts++; return latch.Task; }, TimeSpan.FromMilliseconds(100))
                    .WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(1, attempts);
        }
        finally { latch.SetResult(true); }
    }

    [Fact]
    public async Task Eventually_PropagatesCancellationAndRejectsBusyLoops()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Eventually.UntilAsync(
            _ => throw new InvalidOperationException(), TimeSpan.FromSeconds(5),
            cancellationToken: new CancellationToken(true)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Eventually.UntilAsync(
            _ => Task.FromResult(true), TimeSpan.FromSeconds(5), TimeSpan.Zero));
    }

    private record Outcome(bool Ok)
    {
        public int Value => Ok ? 42 : throw new InvalidOperationException();
    }
}
