using AstraFlow.Mediator;
using Xunit;

namespace AstraFlow.Testing.Tests;

public class ExecutionTraceTests
{
    [Fact]
    public async Task PublishedSequence_IsExactAndNeverFormatsThePayload()
    {
        var publisher = new FakePublisher();
        await publisher.Publish(new Started("secret"));
        await publisher.Publish(new Completed());
        publisher.Notifications.ShouldHavePublishedInOrder(typeof(Started), typeof(Completed));
        Assert.Throws<AstraFlowAssertionException>(() => publisher.Notifications.ShouldHavePublishedInOrder(typeof(Started)));
        var failure = Assert.Throws<AstraFlowAssertionException>(() =>
            publisher.Notifications.ShouldHavePublishedInOrder(typeof(Completed), typeof(Started)));
        Assert.DoesNotContain("secret", failure.Message);
    }

    [Fact]
    public async Task Trace_RecordsInvocationsRatherThanRegistrations()
    {
        var harness = new PipelineTestHarness<string, int>([new Twice(), new Guard()], (_, _) => Task.FromResult(1));
        var blocked = await harness.ExecuteWithTraceAsync("blocked");
        blocked.ShouldHaveEnteredInOrder(typeof(Twice), typeof(Guard), typeof(Guard));
        Assert.Equal(0, blocked.TerminalCalls);
        Assert.Equal(0, blocked.Response);
        var accepted = await harness.ExecuteWithTraceAsync("ok");
        Assert.Equal(2, accepted.TerminalCalls);
        Assert.Equal(2, accepted.Response);
        Assert.Throws<AstraFlowAssertionException>(() => accepted.ShouldHaveEnteredInOrder(typeof(Twice), typeof(Guard)));
        Assert.Throws<AstraFlowAssertionException>(() => accepted.ShouldHaveEnteredInOrder(typeof(Guard), typeof(Twice), typeof(Guard)));
    }

    private sealed record Started(string Value) : INotification;
    private sealed record Completed : INotification;

    private sealed class Twice : IPipelineBehavior<string, int>
    {
        public async Task<int> Handle(string request, RequestHandlerDelegate<int> next, CancellationToken token) =>
            await next() + await next();
    }

    private sealed class Guard : IPipelineBehavior<string, int>
    {
        public Task<int> Handle(string request, RequestHandlerDelegate<int> next, CancellationToken token) =>
            request == "blocked" ? Task.FromResult(0) : next();
    }
}
