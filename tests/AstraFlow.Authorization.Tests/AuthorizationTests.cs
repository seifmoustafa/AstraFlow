using System.Runtime.CompilerServices;
using AstraFlow.Caching;
using AstraFlow.Mediator;
using AstraFlow.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Authorization.Tests;

public sealed class AuthorizationTests
{
    [Fact]
    public async Task RevokedAccessDeniesBothCacheHitsAndReceiptReplays()
    {
        var permitted = true;
        var handler = new Handler();
        var receipts = new Receipts();
        var services = new ServiceCollection().AddAstraFlowMediator()
            .AddSingleton<IRequestHandler<Read, int>>(handler)
            .AddSingleton<IRequestHandler<Save, int>>(handler)
            .AddSingleton<IIdempotencyStore<Save, int>>(receipts)
            .AddAstraFlowAuthorization<Read, int>((_, _, _) => ValueTask.FromResult(permitted))
            .AddAstraFlowAuthorization<Save, int>((_, _, _) => ValueTask.FromResult(permitted))
            .AddAstraFlowResponseCache<Read, int>((_, _) => new ResponseCacheKey("caller", "read"), TimeSpan.FromMinutes(1))
            .AddAstraFlowIdempotency<Save, int>();
        using var root = services.BuildServiceProvider(true);
        using (var scope = root.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Assert.Equal(1, await sender.Send(new Read()));
            Assert.Equal(2, await sender.Send(new Save()));
            Assert.Equal(1, await sender.Send(new Read()));
            Assert.Equal(2, await sender.Send(new Save()));
        }
        permitted = false;
        using var denied = root.CreateScope();
        var caller = denied.ServiceProvider.GetRequiredService<ISender>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => caller.Send(new Read()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => caller.Send(new Save()));
        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, receipts.Calls);
    }

    private sealed record Save : IRequest<int>;

    private sealed class Receipts : IIdempotencyStore<Save, int>
    {
        private Task<int>? saved;
        public int Calls;

        public Task<int> ExecuteAsync(Save request, RequestHandlerDelegate<int> execute, CancellationToken cancellationToken)
        {
            Calls++;
            return saved ??= execute();
        }
    }

    [Fact]
    public async Task RequestGates_ShareOneContextWithinEachScope_AndStopDeniedCalls()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMediator();
        var handler = new Handler();
        var calls = 0;
        services.AddSingleton<IRequestHandler<Write>>(handler);
        services.AddSingleton<IRequestHandler<Read, int>>(handler);
        services.AddAstraFlowRequestContext(_ => ++calls);
        services.AddAstraFlowAuthorization<Write>((provider, _, _) =>
            ValueTask.FromResult(provider.GetRequiredService<RequestContext<int>>().Value == 1));
        services.AddAstraFlowAuthorization<Read, int>((provider, _, _) =>
            ValueTask.FromResult(provider.GetRequiredService<RequestContext<int>>().Value == 1));
        await using var root = services.BuildServiceProvider(true);
        using (var first = root.CreateScope())
        {
            var sender = first.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new Write());
            Assert.Equal(2, await sender.Send(new Read()));
        }
        using var second = root.CreateScope();
        var denied = second.ServiceProvider.GetRequiredService<ISender>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.Send(new Write()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.Send(new Read()));
        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Stream_ChecksEachEnumerationBeforeReads_AndDisposesFilteredSource()
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMediator();
        var handler = new Handler();
        services.AddSingleton<IStreamRequestHandler<Stream, int>>(handler);
        var permit = false;
        services.AddAstraFlowStreamAuthorization<Stream, int>(
            (_, _, _) => ValueTask.FromResult(permit),
            (_, _, item, _) => ValueTask.FromResult(item % 2 == 0));
        using var root = services.BuildServiceProvider();
        var stream = root.GetRequiredService<IStreamSender>().CreateStream(new Stream());
        await using (var denied = stream.GetAsyncEnumerator())
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.MoveNextAsync().AsTask());
            Assert.Equal(0, handler.Calls);
        }
        permit = true;
        await using (var allowed = stream.GetAsyncEnumerator())
        {
            Assert.True(await allowed.MoveNextAsync());
            Assert.Equal(2, allowed.Current);
        }
        Assert.Equal(1, handler.Disposals);
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await using var cancelled = stream.GetAsyncEnumerator(stop.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.MoveNextAsync().AsTask());
        Assert.Equal(1, handler.Calls);
    }

    private sealed record Read : IRequest<int>;
    private sealed record Write : IRequest;
    private sealed record Stream : IStreamRequest<int>;

    private sealed class Handler : IRequestHandler<Read, int>, IRequestHandler<Save, int>, IRequestHandler<Write>, IStreamRequestHandler<Stream, int>
    {
        public int Calls;
        public int Disposals;

        public Task<int> Handle(Read request, CancellationToken cancellationToken) => Task.FromResult(++Calls);

        public Task<int> Handle(Save request, CancellationToken cancellationToken) => Task.FromResult(++Calls);

        public Task Handle(Write request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }

        public async IAsyncEnumerable<int> Handle(Stream request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            Calls++;
            try
            {
                await Task.Yield();
                yield return 1;
                yield return 2;
                yield return 3;
            }
            finally
            {
                Disposals++;
            }
        }
    }
}
