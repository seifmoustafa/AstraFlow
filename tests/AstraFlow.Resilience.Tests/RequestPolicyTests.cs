using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Resilience.Tests;

public sealed class RequestPolicyTests
{
    [Fact]
    public async Task Retry_RequiresExplicitEligibility_AndLimitsAttempts()
    {
        var handler = new Handler(_ => throw new IOException());
        using var root = Build(handler);
        var sender = root.GetRequiredService<ISender>();
        await Assert.ThrowsAsync<ArgumentException>(() => sender.SendWithPolicyAsync(
            new Write(), new RequestPolicy { MaxAttempts = 2 }));
        Assert.Equal(0, handler.Calls);
        var policy = new RequestPolicy { MaxAttempts = 3, ShouldRetry = failure => failure is IOException };
        var response = await sender.SendWithPolicyAsync(new Write(), policy,
            onFailure: (exception, state) =>
            {
                Assert.IsType<IOException>(exception);
                state.SetHandled(17);
            });
        Assert.Equal(17, response);
        Assert.Equal(3, handler.Calls);
        await Assert.ThrowsAsync<IOException>(() => sender.SendWithPolicyAsync(new Write(),
            new RequestPolicy { MaxAttempts = 3, ShouldRetry = _ => false }));
        Assert.Equal(4, handler.Calls);
    }

    [Fact]
    public async Task Deadline_CancelsHandlerAndWaitsForItsCleanup()
    {
        var cleaned = false;
        var handler = new Handler(async token =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
                return 0;
            }
            finally
            {
                cleaned = true;
            }
        });
        using var root = Build(handler);
        var sender = root.GetRequiredService<ISender>();
        var policy = new RequestPolicy { Timeout = TimeSpan.FromMilliseconds(250), MaxAttempts = 2, ShouldRetry = _ => true };
        await Assert.ThrowsAsync<TimeoutException>(() => sender.SendWithPolicyAsync(new Write(), policy));
        Assert.True(cleaned);
        Assert.Equal(1, handler.Calls);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sender.SendWithPolicyAsync(new Write(), policy, new CancellationToken(true)));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task VoidPolicy_RetriesOnlyEligibleFailures()
    {
        var handler = new Handler(_ => Task.FromResult(1));
        using var root = Build(handler);
        var sender = root.GetRequiredService<ISender>();
        await sender.SendWithPolicyAsync(new VoidWrite(), new RequestPolicy
        {
            MaxAttempts = 2,
            ShouldRetry = ex => ex is IOException
        });
        Assert.Equal(2, handler.Calls);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    public async Task Transaction_DisposesOnSuccessRejectionAndFault(int result, bool expectedCommit)
    {
        var transaction = new Transaction();
        var handler = new Handler(_ => result < 0 ? throw new IOException() : Task.FromResult(result));
        using var root = Build(handler, services => services.AddAstraFlowTransaction<Write, int>(
            (_, _, _) => ValueTask.FromResult<IRequestTransaction>(transaction), value => value == 1));
        var sender = root.GetRequiredService<ISender>();
        if (result < 0)
            await Assert.ThrowsAsync<IOException>(() => sender.Send(new Write()));
        else
            Assert.Equal(result, await sender.Send(new Write()));

        Assert.Equal(expectedCommit, transaction.Committed);
        Assert.True(transaction.Disposed);
    }

    [Fact]
    public async Task Transaction_CancellationAfterHandlerSkipsCommit()
    {
        using var stop = new CancellationTokenSource();
        var transaction = new Transaction();
        var handler = new Handler(_ =>
        {
            stop.Cancel();
            return Task.FromResult(1);
        });
        using var root = Build(handler, services => services.AddAstraFlowTransaction<Write, int>(
            (_, _, _) => ValueTask.FromResult<IRequestTransaction>(transaction), _ => true));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            root.GetRequiredService<ISender>().Send(new Write(), stop.Token));
        Assert.True(transaction.Disposed);
        Assert.False(transaction.Committed);
    }

    [Fact]
    public async Task Idempotency_DelegatesReplayAndPreventsDuplicateExecutionInOneInvocation()
    {
        var handler = new Handler(_ => Task.FromResult(3));
        using var root = Build(handler, services =>
        {
            services.AddSingleton<IIdempotencyStore<Write, int>, Store>();
            services.AddAstraFlowIdempotency<Write, int>();
        });
        var sender = root.GetRequiredService<ISender>();
        Assert.Equal(5, await sender.Send(new Write(1)));
        Assert.Equal(0, handler.Calls);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.Send(new Write(2)));
        Assert.Equal(1, handler.Calls);
    }

    private static ServiceProvider Build(Handler handler, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddAstraFlowMediator();
        services.AddSingleton<IRequestHandler<Write, int>>(handler);
        services.AddSingleton<IRequestHandler<VoidWrite>>(handler);
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private sealed record Write(int Id = 0) : IRequest<int>;
    private sealed record VoidWrite : IRequest;

    private sealed class Handler(Func<CancellationToken, Task<int>> process)
        : IRequestHandler<Write, int>, IRequestHandler<VoidWrite>
    {
        public int Calls;

        public Task<int> Handle(Write request, CancellationToken cancellationToken)
        {
            Calls++;
            return process(cancellationToken);
        }

        public Task Handle(VoidWrite request, CancellationToken cancellationToken) =>
            ++Calls == 1 ? throw new IOException() : Task.CompletedTask;
    }

    private sealed class Transaction : IRequestTransaction
    {
        public bool Committed;
        public bool Disposed;

        public ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            Committed = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Store : IIdempotencyStore<Write, int>
    {
        public async Task<int> ExecuteAsync(Write request, RequestHandlerDelegate<int> execute, CancellationToken cancellationToken)
        {
            if (request.Id == 1)
                return 5;
            await execute();
            return await execute();
        }
    }
}
