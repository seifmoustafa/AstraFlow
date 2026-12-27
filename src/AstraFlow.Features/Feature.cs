using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AstraFlow.Features;

/// <summary>A scoped operation. Inputs can be plain records without mediator dependencies.</summary>
public interface IFeature<in TInput, TOutput>
{
    /// <summary>Executes the operation with the caller's cancellation token.</summary>
    Task<TOutput> ExecuteAsync(TInput input, CancellationToken cancellationToken);
}

/// <summary>The concrete pipeline request. Different features may share input and output types.</summary>
public sealed record FeatureRequest<TFeature, TInput, TOutput>(TInput Input) : IRequest<TOutput>
    where TFeature : class, IFeature<TInput, TOutput>;

/// <summary>Provides a strongly typed entry point for a single operation.</summary>
public sealed class Feature<TFeature, TInput, TOutput>(ISender sender)
    where TFeature : class, IFeature<TInput, TOutput>
{
    /// <summary>Dispatches through registered request behaviors in the current scope.</summary>
    public Task<TOutput> RunAsync(TInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        return sender.Send(new FeatureRequest<TFeature, TInput, TOutput>(input), cancellationToken);
    }
}

/// <summary>Explicit registration for hosts that have already configured AstraFlow mediator services.</summary>
public static class FeatureRegistration
{
    /// <summary>Preserves a host registration or adds a scoped feature, then registers its entry point and one adapter.</summary>
    public static IServiceCollection AddAstraFlowFeature<TFeature, TInput, TOutput>(this IServiceCollection services)
        where TFeature : class, IFeature<TInput, TOutput>
    {
        ArgumentNullException.ThrowIfNull(services);
        var contract = typeof(IRequestHandler<FeatureRequest<TFeature, TInput, TOutput>, TOutput>);
        if (services.Any(item => !item.IsKeyedService && item.ServiceType == contract))
            throw new InvalidOperationException($"A handler is already registered for {typeof(TFeature).Name}.");

        services.TryAddScoped<TFeature>();
        services.AddScoped<Feature<TFeature, TInput, TOutput>>();
        services.AddScoped<IRequestHandler<FeatureRequest<TFeature, TInput, TOutput>, TOutput>,
            Adapter<TFeature, TInput, TOutput>>();
        return services;
    }

    private sealed class Adapter<TFeature, TInput, TOutput>(TFeature operation)
        : IRequestHandler<FeatureRequest<TFeature, TInput, TOutput>, TOutput>
        where TFeature : class, IFeature<TInput, TOutput>
    {
        public Task<TOutput> Handle(FeatureRequest<TFeature, TInput, TOutput> request, CancellationToken cancellationToken)
            => operation.ExecuteAsync(request.Input, cancellationToken);
    }
}
