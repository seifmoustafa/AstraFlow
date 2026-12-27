using System.Diagnostics;
using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Authorization;

/// <summary>Host-defined data captured once per dependency injection scope.</summary>
public sealed class RequestContext<T> where T : notnull
{
    internal RequestContext(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    /// <summary>Gets the host-provided value. Use an immutable context when dispatching concurrently.</summary>
    public T Value { get; }
}

/// <summary>Registers opt-in access checks for explicitly selected request types.</summary>
public static class AuthorizationRegistration
{
    /// <summary>Captures trusted host data on first resolution in each scope, including nested sends.</summary>
    public static IServiceCollection AddAstraFlowRequestContext<T>(
        this IServiceCollection services,
        Func<IServiceProvider, T> factory) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);
        return services.AddScoped(provider => new RequestContext<T>(factory(provider)));
    }

    /// <summary>Requires access before invoking the next response behavior or handler.</summary>
    /// <remarks>Emits a trace warning when a built-in cache or replay behavior already precedes this gate.</remarks>
    public static IServiceCollection AddAstraFlowAuthorization<TRequest, TResponse>(
        this IServiceCollection services,
        Func<IServiceProvider, TRequest, CancellationToken, ValueTask<bool>> authorize)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authorize);
        WarnAboutEarlierShortcuts(services, typeof(IPipelineBehavior<TRequest, TResponse>));
        return services.AddScoped<IPipelineBehavior<TRequest, TResponse>>(provider =>
            new ResponseGate<TRequest, TResponse>((request, token) => authorize(provider, request, token)));
    }

    private static void WarnAboutEarlierShortcuts(IServiceCollection services, Type pipeline)
    {
        // Inspect only known registration descriptors. Never resolve host factories or load optional packages.
        for (var i = 0; i < services.Count; i++)
        {
            var descriptor = services[i];
            if (descriptor.IsKeyedService || descriptor.ServiceType != pipeline) continue;
            var marker = descriptor.GetType();
            var registration = (marker.Assembly.GetName().Name, marker.FullName) switch
            {
                ("AstraFlow.Caching", "AstraFlow.Caching.ResponseCacheDescriptor") => "AddAstraFlowResponseCache",
                ("AstraFlow.Resilience", "AstraFlow.Resilience.IdempotencyDescriptor") => "AddAstraFlowIdempotency",
                _ => null
            };
            if (registration is not null)
                Trace.TraceWarning($"AstraFlow policy order: {registration} at services[{i}] can return a response " +
                    $"before this gate runs. Register AddAstraFlowAuthorization before {registration} for this request.");
        }
    }

    /// <summary>Requires access before invoking the next void behavior or handler.</summary>
    public static IServiceCollection AddAstraFlowAuthorization<TRequest>(
        this IServiceCollection services,
        Func<IServiceProvider, TRequest, CancellationToken, ValueTask<bool>> authorize)
        where TRequest : IRequest
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authorize);
        return services.AddScoped<IRequestPipelineBehavior<TRequest>>(provider =>
            new VoidGate<TRequest>((request, token) => authorize(provider, request, token)));
    }

    /// <summary>
    /// Checks access on every enumeration before invoking the next stream stage.
    /// The optional filter sees each produced item and controls which items reach the caller.
    /// </summary>
    public static IServiceCollection AddAstraFlowStreamAuthorization<TRequest, TItem>(
        this IServiceCollection services,
        Func<IServiceProvider, TRequest, CancellationToken, ValueTask<bool>> authorize,
        Func<IServiceProvider, TRequest, TItem, CancellationToken, ValueTask<bool>>? filter = null)
        where TRequest : IStreamRequest<TItem>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authorize);
        return services.AddScoped<IStreamPipelineBehavior<TRequest, TItem>>(provider =>
            new StreamGate<TRequest, TItem>((request, token) => authorize(provider, request, token),
                filter is null ? null : (request, item, token) => filter(provider, request, item, token)));
    }

    private static async ValueTask Check<TRequest>(
        Func<TRequest, CancellationToken, ValueTask<bool>> authorize, TRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var allowed = await authorize(request, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (!allowed)
            throw new UnauthorizedAccessException("Access to the requested operation was denied.");
    }

    private sealed class ResponseGate<TRequest, TResponse>(Func<TRequest, CancellationToken, ValueTask<bool>> authorize)
        : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            await Check(authorize, request, cancellationToken).ConfigureAwait(false);
            return await next().ConfigureAwait(false);
        }
    }

    private sealed class VoidGate<TRequest>(Func<TRequest, CancellationToken, ValueTask<bool>> authorize)
        : IRequestPipelineBehavior<TRequest> where TRequest : IRequest
    {
        public async Task Handle(TRequest request, RequestHandlerDelegate next, CancellationToken cancellationToken)
        {
            await Check(authorize, request, cancellationToken).ConfigureAwait(false);
            await next().ConfigureAwait(false);
        }
    }

    private sealed class StreamGate<TRequest, TItem>(
        Func<TRequest, CancellationToken, ValueTask<bool>> authorize,
        Func<TRequest, TItem, CancellationToken, ValueTask<bool>>? filter)
        : IStreamPipelineBehavior<TRequest, TItem> where TRequest : IStreamRequest<TItem>
    {
        public async IAsyncEnumerable<TItem> Handle(TRequest request, StreamHandlerDelegate<TItem> next,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Check(authorize, request, cancellationToken).ConfigureAwait(false);
            await foreach (var item in next().WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var allowed = filter is null || await filter(request, item, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (allowed)
                    yield return item;
            }
        }
    }
}
