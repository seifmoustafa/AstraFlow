using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Call = AstraFlow.Features.FeatureRequest<AstraFlow.Features.Tests.FeatureTests.Trim, string, string>;

namespace AstraFlow.Features.Tests;

public sealed class FeatureTests
{
    public sealed class Trim : IFeature<string, string>
    {
        public List<string> Inputs { get; } = [];
        public Task<string> ExecuteAsync(string input, CancellationToken cancellationToken)
        {
            Inputs.Add(input);
            return Task.FromResult(input.Trim());
        }
    }

    private sealed class Gate : IPipelineBehavior<Call, string>
    {
        public Task<string> Handle(Call request, RequestHandlerDelegate<string> next, CancellationToken token) =>
            request.Input.Length == 0 ? throw new InvalidOperationException() : next();
    }

    [Fact]
    public async Task HostFactorySuppliesTheFeatureInstance()
    {
        var expected = new Trim();
        var services = new ServiceCollection().AddAstraFlowMediator()
            .AddScoped(_ => expected)
            .AddAstraFlowFeature<Trim, string, string>();
        await using var root = services.BuildServiceProvider(true);
        await using var scope = root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Feature<Trim, string, string>>().RunAsync("from factory");
        Assert.Equal("from factory", Assert.Single(expected.Inputs));
    }

    [Fact]
    public async Task DispatchesThroughBehaviorsAndStopsAtFirstRejectedItem()
    {
        var services = new ServiceCollection().AddAstraFlowMediator()
            .AddAstraFlowFeature<Trim, string, string>().AddScoped<IPipelineBehavior<Call, string>, Gate>();
        Assert.Throws<InvalidOperationException>(() => services.AddAstraFlowFeature<Trim, string, string>());
        await using var root = services.BuildServiceProvider(true);
        await using var scope = root.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var feature = provider.GetRequiredService<Feature<Trim, string, string>>();
        Assert.Equal("a", await feature.RunAsync(" a "));
        var sender = provider.GetRequiredService<ISender>();
        var values = await sender.SendBatchAsync<string>([new Call(" b"), new Call("c ")]);
        Assert.Equal(new[] { "b", "c" }, values);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendBatchAsync<string>(
            [new Call("d"), new Call(""), new Call("unreachable")]));
        Assert.Equal(new[] { " a ", " b", "c ", "d" }, provider.GetRequiredService<Trim>().Inputs);
        await using var other = root.CreateAsyncScope();
        Assert.Empty(other.ServiceProvider.GetRequiredService<Trim>().Inputs);
    }

    [Fact]
    public async Task BatchHonorsCancellationBeforeAdvancingInput()
    {
        await using var root = new ServiceCollection().AddAstraFlowMediator()
            .AddAstraFlowFeature<Trim, string, string>().BuildServiceProvider();
        using var source = new CancellationTokenSource();
        IEnumerable<Call> Calls()
        {
            yield return new Call("one");
            source.Cancel();
            yield return new Call("two");
            throw new InvalidOperationException();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            root.GetRequiredService<ISender>().SendBatchAsync<string>(Calls(), source.Token));
        Assert.Single(root.GetRequiredService<Trim>().Inputs);
    }
}
