using System.Runtime.CompilerServices;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Xunit;

namespace AstraFlow.Testing.Tests;

public sealed class StreamPipelineTestHarnessTests
{
    [Fact]
    public async Task Executes_in_registration_order_and_unwinds_each_enumeration()
    {
        var events = new List<string>();
        var behaviors = new List<IStreamPipelineBehavior<Export, int>>
        {
            new RecordingBehavior("outer", events),
            new RecordingBehavior("inner", events)
        };
        var harness = new StreamPipelineTestHarness<Export, int>(behaviors, Rows);
        behaviors.Clear();

        var stream = harness.Execute(new Export(2));
        events.Should().BeEmpty();

        for (var i = 0; i < 2; i++)
        {
            await stream.Should().EqualAsync(new[] { 0, 1 });
            events.Should().Equal("outer:start", "inner:start", "inner:end", "outer:end");
            events.Clear();
        }
    }

    [Fact]
    public async Task Short_circuit_can_return_an_empty_stream_without_calling_the_handler()
    {
        var harness = new StreamPipelineTestHarness<Export, int>(
            [new EmptyBehavior()],
            (_, _) => throw new InvalidOperationException("The terminal should not run."));

        await harness.Execute(new Export(1)).Should().BeEmptyAsync();
    }

    [Fact]
    public async Task Early_exit_disposes_the_pipeline_without_reading_remaining_items()
    {
        var events = new List<string>();
        var harness = new StreamPipelineTestHarness<Export, int>(
            [new RecordingBehavior("outer", events)], (_, _) => FailAfterFirst(new InvalidOperationException()));

        await harness.Execute(new Export(2)).Should().NotBeEmptyAsync();

        events.Should().Equal("outer:start", "outer:end");
    }

    [Fact]
    public async Task Preserves_the_original_producer_failure_after_a_yield()
    {
        var expected = new InvalidOperationException();
        var events = new List<string>();
        var harness = new StreamPipelineTestHarness<Export, int>(
            [new RecordingBehavior("outer", events)], (_, _) => FailAfterFirst(expected));

        var result = await harness.Execute(new Export(2)).Should().ThrowAsync<InvalidOperationException>();

        Assert.Same(expected, result.Which);
        events.Should().Equal("outer:start", "outer:end");
    }

    [Fact]
    public void Synchronous_terminal_failure_is_observable_before_enumeration()
    {
        var expected = new InvalidOperationException();
        var harness = new StreamPipelineTestHarness<Export, int>([], (_, _) => throw expected);

        var failure = Assert.Throws<InvalidOperationException>(() => harness.Execute(new Export(1)));

        Assert.Same(expected, failure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Forwards_the_dispatch_token_and_unwinds_on_cancellation(bool cancelBeforeStart)
    {
        using var source = new CancellationTokenSource();
        var events = new List<string>();
        var behavior = new RecordingBehavior("outer", events);
        var request = new Export(2);
        var harness = new StreamPipelineTestHarness<Export, int>([behavior], (query, token) =>
        {
            Assert.Same(request, query);
            Assert.Equal(source.Token, token);
            return Rows(query, token);
        });

        await using var iterator = harness.Execute(request, source.Token).GetAsyncEnumerator();
        if (!cancelBeforeStart)
            Assert.True(await iterator.MoveNextAsync());
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Equal(source.Token, behavior.Token);
        events.Should().Equal("outer:start", "outer:end");
    }

    [Fact]
    public void Rejects_missing_pipeline_inputs()
    {
        Assert.Throws<ArgumentNullException>("behaviors", () => new StreamPipelineTestHarness<Export, int>(null!, Rows));
        Assert.Throws<ArgumentException>("behaviors", () => new StreamPipelineTestHarness<Export, int>([null!], Rows));
        Assert.Throws<ArgumentNullException>("terminal", () => new StreamPipelineTestHarness<Export, int>([], null!));
        var harness = new StreamPipelineTestHarness<Export, int>([], Rows);
        Assert.Throws<ArgumentNullException>("request", () => harness.Execute(null!));
    }

    private sealed record Export(int Count) : IStreamRequest<int>;

    private static async IAsyncEnumerable<int> Rows(Export request, [EnumeratorCancellation] CancellationToken token)
    {
        for (var i = 0; i < request.Count; i++)
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            yield return i;
        }
    }

    private static async IAsyncEnumerable<int> FailAfterFirst(Exception failure)
    {
        await Task.Yield();
        yield return 1;
        throw failure;
    }

    private sealed class EmptyBehavior : IStreamPipelineBehavior<Export, int>
    {
        public IAsyncEnumerable<int> Handle(Export request, StreamHandlerDelegate<int> next, CancellationToken cancellationToken)
            => Rows(new Export(0), cancellationToken);
    }

    private sealed class RecordingBehavior(string name, List<string> events) : IStreamPipelineBehavior<Export, int>
    {
        public CancellationToken Token { get; private set; }

        public async IAsyncEnumerable<int> Handle(
            Export request,
            StreamHandlerDelegate<int> next,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            events.Add(name + ":start");
            try
            {
                await foreach (var value in next().WithCancellation(cancellationToken))
                    yield return value;
            }
            finally
            {
                events.Add(name + ":end");
            }
        }
    }
}
