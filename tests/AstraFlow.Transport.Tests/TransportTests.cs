using System.Text.Json;
using AstraFlow.Messaging;
using RabbitMQ.Client;
using Xunit;

namespace AstraFlow.Transport.Tests;

public class TransportTests
{
    [Fact]
    public void EndpointRejectsMalformedNamesBeforeDeclaringTopology()
    {
        Assert.Throws<ArgumentException>("exchange", () => new RabbitMqEndpoint("ex\uD800", "q", "key"));
        Assert.Throws<ArgumentException>("queue", () => new RabbitMqEndpoint("ex", "\uDC00q", "key"));
        Assert.Throws<ArgumentException>("routingKey", () => new RabbitMqEndpoint("ex", "q", "\uD800x\uDC00"));
        var name = new string('a', 251) + "\U0001F600";
        Assert.Equal(name, new RabbitMqEndpoint(name, "q", "key").Exchange);
        Assert.Throws<ArgumentException>("exchange", () => new RabbitMqEndpoint(name + "x", "q", "key"));
    }

    private static readonly RabbitMqWire<TestEvent> Wire = new("event.v1", 128, new JsonSerializerOptions());
    private static readonly MessageDelivery<TestEvent> Delivery = new(Guid.NewGuid(), new TestEvent("example"),
        new MessageMetadata("id", new Dictionary<string, string> { ["traceparent"] = "مرحبا", ["x-death"] = "test" },
            "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"));

    [Fact]
    public void WirePreservesMetadataAndSeparatesBrokerFields()
    {
        var (properties, body) = Wire.Encode(Delivery);
        Assert.True(properties.Persistent);
        Assert.False(properties.Headers!.ContainsKey("x-death"));
        properties.Headers.Add("x-death", new object[] { "broker" });
        var result = Wire.Decode(properties, body);
        Assert.Equal(Delivery.MessageId, result.MessageId);
        Assert.Equal(Delivery.Message, result.Message);
        Assert.Equal(Delivery.Metadata.Headers, result.Metadata.Headers);
        Assert.Equal(Delivery.Metadata.TraceParent, result.Metadata.TraceParent);
        Assert.Equal(Delivery.Metadata.CorrelationId, result.Metadata.CorrelationId);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("id")]
    [InlineData("content")]
    [InlineData("oversize")]
    [InlineData("utf8")]
    [InlineData("trace")]
    public void InvalidWireDataIsRejected(string error)
    {
        var (properties, body) = Wire.Encode(Delivery);
        switch (error)
        {
            case "type": properties.Type = "wrong"; break;
            case "id": properties.MessageId = Guid.Empty.ToString(); break;
            case "content": properties.ContentType = "text/plain"; break;
            case "oversize": body = new byte[129]; break;
            case "utf8": properties.Headers!["af-header-name"] = new byte[] { 255 }; break;
            case "trace": properties.Headers!["af-traceparent"] = new byte[] { 65 }; break;
        }
        var exception = Record.Exception(() => Wire.Decode(properties, body));
        Assert.True(exception is FormatException or ArgumentException);
    }

    [Fact]
    public void InvalidTopologyFailsBeforeConnecting()
    {
        var factory = new ConnectionFactory();
        Assert.Throws<ArgumentException>(() => new RabbitMqEndpoint("amq.direct", "q", "r"));
        Assert.Throws<ArgumentException>(() => new RabbitMqEndpoint("events", new string('é', 128), "r"));
        Assert.Throws<ArgumentException>(() => new RabbitMqTransport<TestEvent>(factory, new("e", "q", "r") { DeadLetterQueue = "q" }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RabbitMqTransport<TestEvent>(factory, new("e", "q", "r") { MaxAttempts = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RabbitMqTransport<TestEvent>(factory, new("e", "q", "r") { PrefetchCount = 1, Concurrency = 2 }));
        Assert.Throws<InvalidOperationException>(() => Wire.Encode(new(Guid.NewGuid(), new(new string('a', 200)))));
    }

    [Fact]
    public async Task LifecycleAndCancellationRequireNoBroker()
    {
        var transport = new RabbitMqTransport<TestEvent>(new(), new("e", "q", "r"));
        Assert.False(transport.IsReady);
        await Assert.ThrowsAsync<InvalidOperationException>(() => transport.PublishAsync(Delivery));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transport.PublishAsync(Delivery, new(true)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transport.StartAsync(cancellationToken: new(true)));
        await transport.StopAsync();
        await transport.DisposeAsync();
        await transport.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => transport.StartAsync());
    }

    [Theory]
    [InlineData("order.*", null)]
    [InlineData("order.#", null)]
    [InlineData("order..created", null)]
    [InlineData("order.created", "order.part*")]
    [InlineData("order.created", "order.#more")]
    [InlineData("order.created", "order.")]
    public void TopicRejectsInvalidWordsBeforeConnecting(string route, string? binding)
    {
        var endpoint = new RabbitMqEndpoint("orders", "billing", route)
        {
            ExchangeKind = RabbitMqExchangeKind.Topic, BindingKey = binding
        };
        Assert.Throws<ArgumentException>(() => new RabbitMqTransport<TestEvent>(new(), endpoint));
    }

    [Fact]
    public void RoutingDefaultsRemainDirectAndRejectAmbiguousConfiguration()
    {
        var original = new RabbitMqEndpoint("orders", "billing", "literal.*");
        Assert.Equal(RabbitMqExchangeKind.Direct, original.ExchangeKind);
        Assert.False(original.UseQuorumQueues);
        Assert.Null(original.BindingKey);
        original.Validate<TestEvent>();
        Assert.Throws<ArgumentException>(() => new RabbitMqEndpoint("orders", "billing", "key")
            { ExchangeKind = RabbitMqExchangeKind.Fanout, BindingKey = "ignored" }.Validate<TestEvent>());
        Assert.Throws<ArgumentOutOfRangeException>(() => new RabbitMqEndpoint("orders", "billing", "key")
            { ExchangeKind = (RabbitMqExchangeKind)99 }.Validate<TestEvent>());
    }

    private sealed record TestEvent(string Name);
}
