using System.Diagnostics;
using AstraFlow.Caching;
using AstraFlow.Mediator;
using AstraFlow.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Authorization.Tests;

[CollectionDefinition(nameof(PolicyOrderTests), DisableParallelization = true)]
public sealed class TraceCollection;

[Collection(nameof(PolicyOrderTests))]
public sealed class PolicyOrderTests
{
    private sealed record Read : IRequest<int>;
    private sealed record Save : IRequest<int>;

    [Fact]
    public void LateGateWarnsForEachMatchingShortcutWithoutBuildingTheProvider()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowResponseCache<Read, int>((_, _) => throw new InvalidOperationException("secret"), TimeSpan.FromMinutes(1));
        var cache = services.Last();
        services.AddAstraFlowIdempotency<Read, int>();
        var replay = services.Last();
        var warnings = CaptureWarnings(() =>
            services.AddAstraFlowAuthorization<Read, int>((_, _, _) => throw new InvalidOperationException("secret")));

        Assert.Equal(2, warnings.Length);
        Assert.Contains("AddAstraFlowResponseCache", warnings[0]);
        Assert.Contains("AddAstraFlowIdempotency", warnings[1]);
        Assert.All(warnings, warning =>
        {
            Assert.Contains("AddAstraFlowAuthorization", warning);
            Assert.DoesNotContain("secret", warning);
        });
        var behaviors = services.Where(d => d.ServiceType == typeof(IPipelineBehavior<Read, int>)).ToArray();
        Assert.Equal(3, behaviors.Length);
        Assert.Same(cache, behaviors[0]);
        Assert.Same(replay, behaviors[1]);
    }

    [Fact]
    public void FirstGateUnrelatedShortcutsAndTransactionsDoNotWarn()
    {
        var services = new ServiceCollection();
        var warnings = CaptureWarnings(() =>
        {
            services.AddAstraFlowAuthorization<Read, int>((_, _, _) => ValueTask.FromResult(true));
            services.AddAstraFlowResponseCache<Read, int>((_, _) => null, TimeSpan.FromMinutes(1));
            services.AddAstraFlowIdempotency<Read, int>();
            services.AddAstraFlowTransaction<Save, int>((_, _, _) => throw new InvalidOperationException(), _ => true);
            services.AddAstraFlowAuthorization<Save, int>((_, _, _) => ValueTask.FromResult(true));
        });
        Assert.Empty(warnings);
    }

    private static string[] CaptureWarnings(Action configure)
    {
        using var output = new StringWriter();
        using var listener = new TextWriterTraceListener(output);
        Trace.Listeners.Add(listener);
        try
        {
            configure();
            listener.Flush();
            return output.ToString().Split(Environment.NewLine)
                .Where(line => line.Contains("AstraFlow policy order", StringComparison.Ordinal)).ToArray();
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }
    }
}
