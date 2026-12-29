using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace AstraFlow.Messaging.Diagnostics;

/// <summary>Operation categories with bounded metric cardinality.</summary>
public enum MessageOperation
{
    /// <summary>Local single-consumer dispatch.</summary>
    Send,
    /// <summary>Inbound consumer dispatch.</summary>
    Consume,
    /// <summary>Outbound transport invocation.</summary>
    Publish
}

/// <summary>Whether a bus accepts new operations.</summary>
public enum BusState
{
    /// <summary>Accepting operations.</summary>
    Running,
    /// <summary>Waiting for admitted operations to complete.</summary>
    Draining,
    /// <summary>No admitted operations remain and new work is rejected.</summary>
    Stopped
}

/// <summary>A point-in-time view of one bus registration. Counts survive a stop and restart.</summary>
/// <param name="State">Admission state, independent of transport connectivity.</param>
/// <param name="InFlight">Admitted operations currently executing.</param>
/// <param name="Waiting">Admitted operations waiting for a concurrency permit.</param>
/// <param name="Completed">Operations that returned successfully, including handled failures.</param>
/// <param name="Failed">Operations that propagated an error.</param>
/// <param name="Cancelled">Operations cancelled after admission.</param>
/// <param name="Retries">Additional attempts begun across all consumers.</param>
/// <param name="Routed">Consumer failures accepted by the failure destination.</param>
public sealed record BusHealth(BusState State, int InFlight, int Waiting, long Completed, long Failed,
    long Cancelled, long Retries, long Routed);

/// <summary>Payload-free spans and measurements for native message operations and custom adapters.</summary>
public static class MessageDiagnostics
{
    /// <summary>Listen to this source and meter to collect bus telemetry.</summary>
    public const string SourceName = "AstraFlow.Messaging.Diagnostics";

    private static readonly ActivitySource Source = new(SourceName);
    private static readonly Meter Meter = new(SourceName);
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("astraflow.bus.duration", "s");
    private static readonly Counter<long> Operations = Meter.CreateCounter<long>("astraflow.bus.operations");
    private static readonly Counter<long> Retries = Meter.CreateCounter<long>("astraflow.bus.retries");
    private static readonly Counter<long> Routed = Meter.CreateCounter<long>("astraflow.bus.routed");

    /// <summary>Records the start of one additional local consumer attempt.</summary>
    public static void RecordRetry() => Retries.Add(1);

    /// <summary>Records a terminal failure accepted by a failure handler.</summary>
    public static void RecordRoutedFailure() => Routed.Add(1);

    /// <summary>
    /// Measures one operation and preserves its exception. The optional trace parent applies to
    /// inbound operations only. No payloads, headers, identifiers or exception text become tags.
    /// </summary>
    public static async Task ObserveAsync(MessageOperation operation, Func<CancellationToken, Task> execute,
        string? traceParent = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execute);
        var (name, kind) = operation switch
        {
            MessageOperation.Send => ("send", ActivityKind.Internal),
            MessageOperation.Publish => ("publish", ActivityKind.Producer),
            MessageOperation.Consume => ("consume", ActivityKind.Consumer),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        var parent = operation == MessageOperation.Consume && ActivityContext.TryParse(traceParent, null, true, out var remote)
            ? remote : Activity.Current?.Context ?? default;
        using var activity = Source.StartActivity("bus." + name, kind, parent);
        var start = Stopwatch.GetTimestamp();
        var outcome = "completed";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await execute(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            throw;
        }
        catch
        {
            outcome = "failed";
            activity?.SetStatus(ActivityStatusCode.Error);
            throw;
        }
        finally
        {
            activity?.SetTag("outcome", outcome);
            TagList tags = new() { { "operation", name }, { "outcome", outcome } };
            Duration.Record(Stopwatch.GetElapsedTime(start).TotalSeconds, tags);
            Operations.Add(1, tags);
        }
    }
}
