using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Resilience;

// Registration metadata recognized by AstraFlow.Authorization without a dependency on this package.
internal sealed class IdempotencyDescriptor(Type serviceType, Func<IServiceProvider, object> factory)
    : ServiceDescriptor(serviceType, factory, ServiceLifetime.Scoped);

/// <summary>
/// A host-owned unit of work. Disposal must release resources and roll back any uncommitted work.
/// </summary>
public interface IRequestTransaction : IAsyncDisposable
{
    /// <summary>Attempts to commit. The host owns resolution of uncertain commit outcomes.</summary>
    ValueTask CommitAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Host implementation of atomic idempotency. Bind each key to caller, operation and input fingerprint.
/// Reject conflicts, coalesce or reject concurrent calls and return a committed response on replay.
/// </summary>
public interface IIdempotencyStore<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    /// <summary>
    /// Executes the supplied operation at most once per invocation or replays a matching receipt.
    /// The store owns transaction boundaries, retention, failure handling and coordination across processes.
    /// </summary>
    Task<TResponse> ExecuteAsync(TRequest request, RequestHandlerDelegate<TResponse> execute, CancellationToken cancellationToken);
}

/// <summary>Registers explicit transaction and idempotency behaviors for response requests.</summary>
public static class WritePolicyRegistration
{
    /// <summary>
    /// Starts a host transaction for each send. Commits only if the supplied success predicate accepts
    /// the response. All paths dispose the transaction, including failures and cancellation.
    /// </summary>
    public static IServiceCollection AddAstraFlowTransaction<TRequest, TResponse>(
        this IServiceCollection services,
        Func<IServiceProvider, TRequest, CancellationToken, ValueTask<IRequestTransaction>> begin,
        Func<TResponse, bool> shouldCommit)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(begin);
        ArgumentNullException.ThrowIfNull(shouldCommit);
        return services.AddScoped<IPipelineBehavior<TRequest, TResponse>>(provider =>
            new Transaction<TRequest, TResponse>((request, token) => begin(provider, request, token), shouldCommit));
    }

    /// <summary>
    /// Delegates duplicate detection and response replay to a required host store.
    /// Register access checks before this behavior to authorize every replay.
    /// </summary>
    public static IServiceCollection AddAstraFlowIdempotency<TRequest, TResponse>(this IServiceCollection services)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Add(new IdempotencyDescriptor(typeof(IPipelineBehavior<TRequest, TResponse>), provider =>
            new Idempotency<TRequest, TResponse>(provider.GetRequiredService<IIdempotencyStore<TRequest, TResponse>>())));
        return services;
    }

    private sealed class Transaction<TRequest, TResponse>(
        Func<TRequest, CancellationToken, ValueTask<IRequestTransaction>> begin,
        Func<TResponse, bool> shouldCommit) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var transaction = await begin(request, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("The host did not supply a transaction.");
            cancellationToken.ThrowIfCancellationRequested();
            var response = await next().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (shouldCommit(response))
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return response;
        }
    }

    private sealed class Idempotency<TRequest, TResponse>(IIdempotencyStore<TRequest, TResponse> store)
        : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var invoked = 0;
            return store.ExecuteAsync(request, () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Interlocked.Exchange(ref invoked, 1) != 0)
                    throw new InvalidOperationException("The store invoked the same operation more than once.");
                return next();
            }, cancellationToken);
        }
    }
}
