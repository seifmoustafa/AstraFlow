using System.Net;
using System.Text;
using System.Text.Json;

namespace AstraFlow.Assertions.Http;

/// <summary>Buffered HTTP assertions with payload-free failure messages.</summary>
/// <remarks>Objects use ordinal names and ignore property order. Array order and numeric spelling matter.
/// Duplicate object keys are rejected. The caller retains ownership of the response.</remarks>
public static class HttpJsonAssertions
{
    /// <summary>Asserts a JSON body matches an entire expected JSON document.</summary>
    public static Task<HttpResponseMessageAssertions> HaveJsonEquivalentToAsync(
        this HttpResponseMessageAssertions assertions, string expectedJson, CancellationToken cancellationToken = default) =>
        assertions.HaveJsonAtAsync(string.Empty, expectedJson, cancellationToken);

    /// <summary>Asserts a JSON value at a JSON Pointer. The empty pointer selects the entire body.</summary>
    public static async Task<HttpResponseMessageAssertions> HaveJsonAtAsync(
        this HttpResponseMessageAssertions assertions, string pointer, string expectedJson,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertions);
        ArgumentNullException.ThrowIfNull(pointer);
        ArgumentNullException.ThrowIfNull(expectedJson);
        cancellationToken.ThrowIfCancellationRequested();
        var segments = ParsePointer(pointer);
        using var expected = Parse(expectedJson, isExpected: true);
        using var actual = await ReadAsync(assertions, problem: false, cancellationToken).ConfigureAwait(false);
        var current = actual.RootElement;
        foreach (var segment in segments)
        {
            if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty(segment, out var child))
            {
                current = child;
            }
            else if (current.ValueKind == JsonValueKind.Array
                && segment.Length > 0 && (segment.Length == 1 || segment[0] != '0')
                && segment.All(char.IsAsciiDigit)
                && int.TryParse(segment, out var index) && index < current.GetArrayLength())
            {
                current = current[index];
            }
            else
            {
                throw new AstraFlowAssertionException("Expected the JSON pointer to resolve to a value.");
            }
        }

        if (!Equivalent(current, expected.RootElement))
            throw new AstraFlowAssertionException("The selected JSON value differed from the expected document.");
        return assertions;
    }

    /// <summary>Checks the HTTP and problem body statuses, problem media type and optional exact type URI.</summary>
    public static async Task<HttpResponseMessageAssertions> HaveProblemDetailsAsync(
        this HttpResponseMessageAssertions assertions, HttpStatusCode status, string? type = null,
        CancellationToken cancellationToken = default)
    {
        using var problem = await ReadProblemAsync(assertions, status, cancellationToken).ConfigureAwait(false);
        if (type is not null && (!problem.RootElement.TryGetProperty("type", out var value)
            || value.ValueKind != JsonValueKind.String || !value.ValueEquals(type)))
            throw new AstraFlowAssertionException("The problem type did not match.");
        return assertions;
    }

    /// <summary>Checks a validation problem has exactly the expected fields with nonempty arrays of string errors.</summary>
    public static async Task<HttpResponseMessageAssertions> HaveValidationProblemAsync(
        this HttpResponseMessageAssertions assertions, HttpStatusCode status,
        IEnumerable<string> fields, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var expected = new HashSet<string>(fields, StringComparer.Ordinal);
        if (expected.Count == 0 || expected.Contains(null!))
            throw new ArgumentException("Supply at least one field and no null entries.", nameof(fields));

        using var problem = await ReadProblemAsync(assertions, status, cancellationToken).ConfigureAwait(false);
        if (!problem.RootElement.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Object)
            throw new AstraFlowAssertionException("Expected a validation problem with an errors object.");
        foreach (var error in errors.EnumerateObject())
        {
            if (!expected.Remove(error.Name) || error.Value.ValueKind != JsonValueKind.Array
                || error.Value.GetArrayLength() == 0
                || error.Value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
                throw new AstraFlowAssertionException("Unexpected validation field or invalid error array.");
        }
        if (expected.Count > 0)
            throw new AstraFlowAssertionException($"The validation problem was missing {expected.Count} expected field(s).");
        return assertions;
    }

    private static async Task<JsonDocument> ReadProblemAsync(
        HttpResponseMessageAssertions assertions, HttpStatusCode status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assertions);
        cancellationToken.ThrowIfCancellationRequested();
        assertions.HaveStatusCode(status);
        var document = await ReadAsync(assertions, problem: true, cancellationToken).ConfigureAwait(false);
        if (document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("status", out var code)
            && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value) && value == (int)status)
            return document;

        document.Dispose();
        throw new AstraFlowAssertionException("Expected a problem object with status matching the HTTP response.");
    }

    private static async Task<JsonDocument> ReadAsync(
        HttpResponseMessageAssertions assertions, bool problem, CancellationToken cancellationToken)
    {
        var content = assertions.Subject?.Content;
        var mediaType = content?.Headers.ContentType?.MediaType;
        if (content is null || mediaType is null || !(problem
            ? mediaType.Equals("application/problem+json", StringComparison.OrdinalIgnoreCase)
            : mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
            throw new AstraFlowAssertionException(problem
                ? "Expected application/problem+json content." : "Expected a JSON media type.");
        var bytes = await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var charset = content.Headers.ContentType?.CharSet?.Trim('"') ?? "utf-8";
        try
        {
            var encoding = Encoding.GetEncoding(charset, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            var offset = bytes.AsSpan().StartsWith(encoding.Preamble) ? encoding.Preamble.Length : 0;
            return Parse(encoding.GetString(bytes, offset, bytes.Length - offset), isExpected: false);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            throw new AstraFlowAssertionException("Expected a JSON response with a valid character encoding.");
        }
    }

    private static JsonDocument Parse(string json, bool isExpected)
    {
        JsonDocument? document = null;
        try
        {
            document = JsonDocument.Parse(json);
            if (IsUnambiguous(document.RootElement))
                return document;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
        {
            // Malformed Unicode and parser messages can contain fragments of the body.
        }

        document?.Dispose();
        if (isExpected)
            throw new ArgumentException("Expected valid JSON with unique object keys.", "expectedJson");
        throw new AstraFlowAssertionException("Expected valid JSON content with unique object keys.");
    }

    private static bool IsUnambiguous(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in item.EnumerateObject())
                if (!names.Add(property.Name) || !IsUnambiguous(property.Value)) return false;
        }
        else if (item.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in item.EnumerateArray())
                if (!IsUnambiguous(child)) return false;
        }
        else if (item.ValueKind == JsonValueKind.String)
        {
            _ = item.GetString();
        }
        return true;
    }

    private static bool Equivalent(JsonElement actual, JsonElement expected)
    {
        if (actual.ValueKind != expected.ValueKind) return false;
        switch (actual.ValueKind)
        {
            case JsonValueKind.Object:
                var properties = actual.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                foreach (var item in expected.EnumerateObject())
                    if (!properties.Remove(item.Name, out var value) || !Equivalent(value, item.Value)) return false;
                return properties.Count == 0;
            case JsonValueKind.Array:
                return actual.GetArrayLength() == expected.GetArrayLength()
                    && actual.EnumerateArray().Zip(expected.EnumerateArray(), Equivalent).All(equal => equal);
            case JsonValueKind.String:
                return actual.ValueEquals(expected.GetString());
            case JsonValueKind.Number:
                return actual.GetRawText() == expected.GetRawText();
            default:
                return true;
        }
    }

    private static string[] ParsePointer(string pointer)
    {
        if (pointer.Length == 0) return [];
        if (pointer[0] != '/')
            throw new ArgumentException("A nonempty JSON pointer starts with '/'.", nameof(pointer));
        for (var i = 0; i < pointer.Length; i++)
            if (pointer[i] == '~' && (++i == pointer.Length || pointer[i] is not ('0' or '1')))
                throw new ArgumentException("Invalid JSON pointer escape.", nameof(pointer));

        return pointer[1..].Split('/').Select(s => s.Replace("~1", "/").Replace("~0", "~")).ToArray();
    }
}
