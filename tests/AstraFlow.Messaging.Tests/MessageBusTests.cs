using System.Collections.Concurrent;
using System.Diagnostics;
using Xunit;

namespace AstraFlow.Messaging.Tests;

public sealed class MessageBusTests
{
    [Fact]
    public void HeaderlessMetadataSharesOnlyTheReadOnlyHeaders()
    {
        var first = new MessageMetadata("order-one");
        var second = new MessageMetadata("order-two");
        Assert.Same(first.Headers, second.Headers);
        Assert.Equal("order-two", second.CorrelationId);
        var view = Assert.IsAssignableFrom<IDictionary<string, string>>(first.Headers);
        Assert.Throws<NotSupportedException>(() => view.Add("key", "value"));
        Assert.Empty(second.Headers);
        Assert.Throws<ArgumentException>("correlationId", () => new MessageMetadata("bad\nvalue"));
        Assert.Throws<ArgumentException>("traceParent", () => new MessageMetadata(traceParent: "bad"));
    }

    [Fact]
    public void MetadataAllowsAsciiTokenNamesAndRejectsControlsAnywhereInValues()
    {
        static MessageMetadata Header(string key, string value) =>
            new(headers: new Dictionary<string, string> { [key] = value });

        Assert.Equal("東京", Header("A-z_0.9", "東京").Headers["a-Z_0.9"]);
        foreach (var key in new[] { "a b", "x:", "é", "ok\n" })
            Assert.Throws<ArgumentException>("headers", () => Header(key, "valid"));

        foreach (var value in new[] { "\0start", "mid\r\nline", "end\u0085", "x\u007F" })
        {
            Assert.Throws<ArgumentException>("correlationId", () => new MessageMetadata(value));
            Assert.Throws<ArgumentException>("headers", () => Header("name", value));
        }
    }

    [Fact]
    public void MetadataRejectsUnpairedSurrogatesAndCountsWholeUnicodeScalars()
    {
        static MessageMetadata Header(string value) =>
            new(headers: new Dictionary<string, string> { ["name"] = value });

        foreach (var invalid in new[] { "x\uD800", "\uDC00x", "\uD800x\uDC00" })
        {
            Assert.Throws<ArgumentException>("correlationId", () => new MessageMetadata(invalid));
            Assert.Throws<ArgumentException>("headers", () => Header(invalid));
        }

        var id = new string('a', 251) + "\U0001F600";
        var header = new string('b', 1020) + "\U0001F600";
        Assert.Equal(id, new MessageMetadata(id).CorrelationId);
        Assert.Equal(header, Header(header).Headers["name"]);
        Assert.Throws<ArgumentException>("correlationId", () => new MessageMetadata(id + "x"));
        Assert.Throws<ArgumentException>("headers", () => Header(header + "x"));
    }

    [Fact]
    public async Task DeliveryPreservesOrderAndDoesNotHideReplays()
    {
        List<int> calls = [];
        var bus = new InMemoryMessageBus<string>(
            [new Consumer((_, _) => calls.Add(1)), new Consumer((_, _) => calls.Add(2))]);
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "private");
        await bus.PublishAsync(delivery);
        await bus.PublishAsync(delivery);
        Assert.Equal([1, 2, 1, 2], calls);
        Assert.Equal([delivery.MessageId, delivery.MessageId], bus.CompletedMessageIds);
    }

    [Fact]
    public async Task FailureStopsDeliveryAndDoesNotLeakIntoTelemetry()
    {
        ConcurrentQueue<Activity> spans = new();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "AstraFlow.Messaging",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Enqueue
        };
        ActivitySource.AddActivityListener(listener);
        using var root = new Activity("root").Start();
        var failure = new InvalidOperationException("private");
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "private");
        var bus = new InMemoryMessageBus<string>(
            [new Consumer((_, _) => throw failure), new Consumer((_, _) => Assert.Fail())]);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => bus.PublishAsync(delivery)));
        Assert.Empty(bus.CompletedMessageIds);
        var trace = spans.Where(a => a.TraceId == root.TraceId).ToArray();
        Assert.Equal(2, trace.Length);
        Assert.Equal(trace[1].SpanId, trace[0].ParentSpanId);
        Assert.All(trace, span =>
        {
            Assert.Equal(ActivityStatusCode.Error, span.Status);
            Assert.Null(span.StatusDescription);
            Assert.Empty(span.Tags);
            Assert.Empty(span.Events);
        });
    }

    [Fact]
    public async Task CancellationBetweenConsumersStopsDispatch()
    {
        using var source = new CancellationTokenSource();
        var bus = new InMemoryMessageBus<string>(
        [
            new Consumer((_, token) => { Assert.Equal(source.Token, token); source.Cancel(); }),
            new Consumer((_, _) => Assert.Fail())
        ]);
        var delivery = new MessageDelivery<string>(Guid.NewGuid(), "example");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => bus.PublishAsync(delivery, source.Token));
        Assert.Empty(bus.CompletedMessageIds);
    }

    [Fact]
    public void DeliveryRejectsInvalidInputs()
    {
        Assert.Throws<ArgumentException>(() => new MessageDelivery<string>(Guid.Empty, "example"));
        Assert.Throws<ArgumentNullException>(() => new MessageDelivery<string>(Guid.NewGuid(), null!));
        Assert.Throws<ArgumentException>(() => new InMemoryMessageBus<string>([null!]));
    }

    private sealed class Consumer(Action<MessageDelivery<string>, CancellationToken> callback) : IMessageConsumer<string>
    {
        public Task ConsumeAsync(MessageDelivery<string> delivery, CancellationToken cancellationToken)
        {
            callback(delivery, cancellationToken);
            return Task.CompletedTask;
        }
    }
}
