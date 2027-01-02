using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;

namespace AstraFlow.Messaging;

/// <summary>Bounded transport metadata. Values are never copied into diagnostic tags.</summary>
public sealed class MessageMetadata
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static readonly ReadOnlyDictionary<string, string> EmptyHeaders =
        new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>Shared empty context for deliveries without headers.</summary>
    public static MessageMetadata Empty { get; } = new();

    /// <summary>Captures up to 32 headers. Names are ASCII tokens, unique ignoring case.
    /// Values are limited to 1024 UTF-8 bytes, with 8192 bytes total for all names and values.</summary>
    public MessageMetadata(string? correlationId = null, IReadOnlyDictionary<string, string>? headers = null,
        string? traceParent = null)
    {
        if (correlationId is not null && !ValidValue(correlationId, 255, out _))
            throw new ArgumentException("Invalid correlation identifier.", nameof(correlationId));
        if (traceParent is not null && (traceParent.Length != 55 || !ActivityContext.TryParse(traceParent, null, out _)))
            throw new ArgumentException("Expected a W3C trace parent.", nameof(traceParent));
        CorrelationId = correlationId;
        TraceParent = traceParent;
        if (headers is null)
        {
            Headers = EmptyHeaders;
            return;
        }

        var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var remaining = 8192;
        foreach (var (key, value) in headers)
        {
            if (copy.Count >= 32 || string.IsNullOrEmpty(key) || key.Length > 64 ||
                !ValidName(key) ||
                !ValidValue(value, 1024, out var bytes) || !copy.TryAdd(key, value))
                throw new ArgumentException("Invalid, duplicate or excessive message headers.", nameof(headers));
            remaining -= key.Length + bytes;
            if (remaining < 0)
                throw new ArgumentException("Message headers exceed the byte limit.", nameof(headers));
        }
        Headers = new ReadOnlyDictionary<string, string>(copy);
    }

    private static bool ValidName(string key)
    {
        foreach (var c in key)
            if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_' and not '.')
                return false;
        return true;
    }

    private static bool ValidValue(string value, int limit, out int bytes)
    {
        bytes = 0;
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit)
            return false;
        foreach (var c in value)
            if (char.IsControl(c))
                return false;
        try
        {
            bytes = Utf8.GetByteCount(value);
            return bytes <= limit;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    /// <summary>Optional application correlation identifier. Never use for authorization.</summary>
    public string? CorrelationId { get; }
    /// <summary>A read-only snapshot of application headers.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }
    /// <summary>Optional W3C trace parent.</summary>
    public string? TraceParent { get; }
}
