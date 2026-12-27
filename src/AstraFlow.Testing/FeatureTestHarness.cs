using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Testing;

/// <summary>
/// Dispatches requests through the application's registered sender in a new scope for each call.
/// </summary>
public sealed class FeatureTestHarness
{
    private readonly IServiceProvider services;

    /// <summary>Uses the supplied root provider. Its lifetime remains with the caller.</summary>
    public FeatureTestHarness(IServiceProvider services)
    {
        this.services = services ?? throw new ArgumentNullException(nameof(services));
    }

    /// <summary>Sends a request and disposes its scope before returning the response.</summary>
    public async Task<TResponse> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        await using var scope = services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        return await sender.Send(request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends a request without a response and disposes its scope before completion.</summary>
    public async Task SendAsync(IRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        await using var scope = services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        await sender.Send(request, cancellationToken).ConfigureAwait(false);
    }
}
