using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Caching.Tests;

public sealed class ResponseCacheTests
{
    [Fact]
    public async Task RegisteredCache_SeparatesPartitions_ExpiresAndInvalidates()
    {
        var clock = new Clock();
        var services = new ServiceCollection();
        services.AddAstraFlowMediator();
        services.AddSingleton<IRequestHandler<Read, int>, Handler>();
        services.AddAstraFlowResponseCache<Read, int>((_, request) => request.Key, TimeSpan.FromSeconds(1), clock: clock);
        using var root = services.BuildServiceProvider(true);
        var invalidator = root.GetRequiredService<IResponseCache<Read, int>>();
        var a = new Read(new ResponseCacheKey("a", "key"));
        var b = new Read(new ResponseCacheKey("b", "key"));
        using (var first = root.CreateScope())
        {
            var sender = first.ServiceProvider.GetRequiredService<ISender>();
            Assert.Equal(1, await sender.Send(a));
            Assert.Equal(2, await sender.Send(b));
        }
        using var second = root.CreateScope();
        var reader = second.ServiceProvider.GetRequiredService<ISender>();
        Assert.Equal(1, await reader.Send(new Read(new ResponseCacheKey("a", "key"))));
        invalidator.InvalidatePartition("a");
        Assert.Equal(3, await reader.Send(a));
        Assert.Equal(2, await reader.Send(b));
        clock.Ticks += TimeSpan.TicksPerSecond;
        Assert.Equal(4, await reader.Send(b));
        invalidator.Clear();
        Assert.Equal(5, await reader.Send(b));
        Assert.Equal(6, await reader.Send(new Read(null)));
        Assert.Equal(7, await reader.Send(new Read(null)));
    }

    [Fact]
    public async Task Invalidation_DiscardsOlderInflightFills()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowResponseCache<Read, int>((_, request) => request.Key, TimeSpan.FromMinutes(1));
        using var root = services.BuildServiceProvider();
        var pipeline = root.GetRequiredService<IPipelineBehavior<Read, int>>();
        var cache = root.GetRequiredService<IResponseCache<Read, int>>();
        var key = new ResponseCacheKey("a", "secret");
        var request = new Read(key);
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var older = pipeline.Handle(request, () => pending.Task, default);
        cache.Invalidate(key);
        pending.SetResult(1);
        Assert.Equal(1, await older);
        Assert.Equal(2, await pipeline.Handle(request, () => Task.FromResult(2), default));
        Assert.DoesNotContain("secret", key.ToString());
    }

    [Fact]
    public async Task CancellationDuringStoreDecisionDiscardsTheFill()
    {
        using var stop = new CancellationTokenSource();
        using var root = new ServiceCollection()
            .AddAstraFlowResponseCache<Read, int>((_, request) => request.Key, TimeSpan.FromMinutes(1),
                shouldStore: _ => { stop.Cancel(); return true; })
            .BuildServiceProvider();
        var pipeline = root.GetRequiredService<IPipelineBehavior<Read, int>>();
        var request = new Read(new ResponseCacheKey("a", "key"));
        Assert.Equal(1, await pipeline.Handle(request, () => Task.FromResult(1), stop.Token));
        Assert.Equal(2, await pipeline.Handle(request, () => Task.FromResult(2), default));
    }

    [Fact]
    public async Task BoundedCache_SkipsFailuresAndCancelledReads()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowResponseCache<Read, int>((_, request) => request.Key, TimeSpan.FromMinutes(1),
            capacity: 1, shouldStore: result => result > 0);
        using var root = services.BuildServiceProvider();
        var pipeline = root.GetRequiredService<IPipelineBehavior<Read, int>>();
        var request = new Read(new ResponseCacheKey("a", "key"));
        Assert.Equal(0, await pipeline.Handle(request, () => Task.FromResult(0), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.Handle(request,
            () => throw new InvalidOperationException(), default));
        Assert.Equal(1, await pipeline.Handle(request, () => Task.FromResult(1), default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pipeline.Handle(request,
            () => Task.FromResult(2), new CancellationToken(true)));
        Assert.Equal(2, await pipeline.Handle(new Read(new ResponseCacheKey("a", "other")),
            () => Task.FromResult(2), default));
        Assert.Equal(3, await pipeline.Handle(request, () => Task.FromResult(3), default));
    }

    private sealed record Read(ResponseCacheKey? Key) : IRequest<int>;

    private sealed class Handler : IRequestHandler<Read, int>
    {
        private int calls;

        public Task<int> Handle(Read request, CancellationToken cancellationToken) => Task.FromResult(++calls);
    }

    private sealed class Clock : TimeProvider
    {
        public long Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
    }
}
