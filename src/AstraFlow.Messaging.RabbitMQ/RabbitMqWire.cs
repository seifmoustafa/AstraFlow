using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AstraFlow.Messaging;
using RabbitMQ.Client;

namespace AstraFlow.Transport;

internal sealed class RabbitMqWire<T>(string contract, int limit, JsonSerializerOptions options) where T : class
{
    private const string HeaderPrefix = "af-header-";
    private const string TraceKey = "af-traceparent";
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal (BasicProperties Properties, byte[] Body) Encode(MessageDelivery<T> delivery)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(delivery.Message, options);
        if (bytes.Length > limit) throw new InvalidOperationException("The message exceeds the endpoint byte limit.");
        var metadata = delivery.Metadata;
        var headers = new Dictionary<string, object?>();
        foreach (var (name, value) in metadata.Headers)
            headers.Add(HeaderPrefix + name, Utf8.GetBytes(value));
        var trace = metadata.TraceParent ?? (Activity.Current?.IdFormat == ActivityIdFormat.W3C ? Activity.Current.Id : null);
        if (trace is not null) headers.Add(TraceKey, Utf8.GetBytes(trace));
        return (new BasicProperties
        {
            Persistent = true, ContentType = "application/json", Type = contract,
            MessageId = delivery.MessageId.ToString("D"), CorrelationId = metadata.CorrelationId, Headers = headers
        }, bytes);
    }

    internal MessageDelivery<T> Decode(IReadOnlyBasicProperties properties, ReadOnlyMemory<byte> body)
    {
        if (body.Length > limit || properties.ContentType != "application/json" || properties.Type != contract ||
            !Guid.TryParse(properties.MessageId, out var id) || id == Guid.Empty)
            throw new FormatException("Unexpected message envelope.");

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? trace = null;
        if (properties.Headers is { } fields)
        {
            foreach (var (key, value) in fields)
            {
                if (key == TraceKey) trace = Read(value);
                else if (key.StartsWith(HeaderPrefix, StringComparison.Ordinal))
                {
                    if (headers.Count >= 32) throw new FormatException("Too many application headers.");
                    headers.Add(key[HeaderPrefix.Length..], Read(value));
                }
            }
        }
        var metadata = new MessageMetadata(properties.CorrelationId, headers, trace);
        var message = JsonSerializer.Deserialize<T>(body.Span, options) ?? throw new FormatException("Expected a message.");
        return new MessageDelivery<T>(id, message, metadata);
    }

    private static string Read(object? value) => value is byte[] { Length: <= 1024 } bytes
        ? Utf8.GetString(bytes) : throw new FormatException("Invalid AMQP header.");
}
