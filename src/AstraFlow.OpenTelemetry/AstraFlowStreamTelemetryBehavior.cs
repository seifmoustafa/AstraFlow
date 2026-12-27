using System.Diagnostics;
using System.Runtime.CompilerServices;
using AstraFlow.Mediator;

namespace AstraFlow.OpenTelemetry;

internal sealed class AstraFlowStreamTelemetryBehavior<TRequest, TResponse>(
    AstraFlowTelemetry telemetry) : IStreamPipelineBehavior<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    public async IAsyncEnumerable<TResponse> Handle(
        TRequest request,
        StreamHandlerDelegate<TResponse> next,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var activity = telemetry.StartActivity(AstraFlowTelemetryNames.StreamActivity, "stream", typeof(TRequest));
        var start = Stopwatch.GetTimestamp();
        long items = 0;
        var outcome = "disposed";
        IAsyncEnumerator<TResponse>? iterator = null;

        try
        {
            while (true)
            {
                TResponse current;
                try
                {
                    iterator ??= next().GetAsyncEnumerator(cancellationToken);
                    if (!await iterator.MoveNextAsync())
                    {
                        outcome = "completed";
                        break;
                    }
                    current = iterator.Current;
                }
                catch (Exception error)
                {
                    outcome = Classify(error);
                    throw;
                }

                items++;
                yield return current;
            }
        }
        finally
        {
            try
            {
                if (iterator is not null)
                    await iterator.DisposeAsync();
            }
            catch (Exception error)
            {
                outcome = Classify(error);
                throw;
            }
            finally
            {
                activity?.SetTag("astraflow.stream.outcome", outcome);
                activity?.SetTag("astraflow.stream.items", items);
                if (outcome == "faulted")
                    activity?.SetStatus(ActivityStatusCode.Error);
                else if (outcome == "completed")
                    activity?.SetStatus(ActivityStatusCode.Ok);
                telemetry.RecordStream(outcome, items, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
        }
    }

    private static string Classify(Exception error) =>
        error is OperationCanceledException ? "cancelled" : "faulted";
}
