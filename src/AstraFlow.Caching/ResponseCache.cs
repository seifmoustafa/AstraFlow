using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Caching;

// Registration metadata recognized by AstraFlow.Authorization without a dependency on this package.
internal sealed class ResponseCacheDescriptor(Type serviceType, Func<IServiceProvider, object> factory)
    : ServiceDescriptor(serviceType, factory, ServiceLifetime.Scoped);

/// <summary>A partition and a request-specific key. Both values are compared ordinally.</summary>
public sealed class ResponseCacheKey : IEquatable<ResponseCacheKey>
{
    /// <summary>Creates a key with an explicit host-defined visibility partition and item key.</summary>
    public ResponseCacheKey(string partition, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partition);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        Partition = partition;
        Key = key;
    }

    /// <summary>Gets the visibility partition, including the tenant and caller where needed.</summary>
    public string Partition { get; }

    /// <summary>Gets the item key, including all parameters that influence the response.</summary>
    public string Key { get; }

    /// <inheritdoc />
    public bool Equals(ResponseCacheKey? other) => other is not null && Partition == other.Partition && Key == other.Key;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ResponseCacheKey);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Partition, Key);
}

/// <summary>Invalidates local entries for one explicitly cached request type.</summary>
public interface IResponseCache<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    /// <summary>Removes one item and prevents any earlier in-flight read from repopulating it.</summary>
    void Invalidate(ResponseCacheKey key);

    /// <summary>Removes all entries for a visibility partition, including pending fills.</summary>
    void InvalidatePartition(string partition);

    /// <summary>Removes all entries and invalidates pending fills for this request type.</summary>
    void Clear();
}

/// <summary>Registers bounded, process-local read-through caching for a specific request.</summary>
public static class ResponseCacheRegistration
{
    /// <summary>
    /// Registers a single response cache for a request. Return a null key to bypass caching.
    /// Cached values are shared by reference. Configure only for immutable, safe responses.
    /// </summary>
    public static IServiceCollection AddAstraFlowResponseCache<TRequest, TResponse>(
        this IServiceCollection services,
        Func<IServiceProvider, TRequest, ResponseCacheKey?> keySelector,
        TimeSpan lifetime,
        int capacity = 256,
        Func<TResponse, bool>? shouldStore = null,
        TimeProvider? clock = null)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (services.Any(service => service.ServiceType == typeof(IResponseCache<TRequest, TResponse>)))
            throw new InvalidOperationException("A response cache already exists for this request type.");

        services.AddSingleton(_ => new Cache<TRequest, TResponse>(clock ?? TimeProvider.System, lifetime, capacity));
        services.AddSingleton<IResponseCache<TRequest, TResponse>>(provider =>
            provider.GetRequiredService<Cache<TRequest, TResponse>>());
        services.Add(new ResponseCacheDescriptor(typeof(IPipelineBehavior<TRequest, TResponse>), provider =>
            new ReadThrough<TRequest, TResponse>(provider.GetRequiredService<Cache<TRequest, TResponse>>(),
                request => keySelector(provider, request), shouldStore)));
        return services;
    }

    private sealed class ReadThrough<TRequest, TResponse>(
        Cache<TRequest, TResponse> cache,
        Func<TRequest, ResponseCacheKey?> keySelector,
        Func<TResponse, bool>? shouldStore)
        : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = keySelector(request);
            if (key is null)
                return await next().ConfigureAwait(false);

            if (cache.TryRead(key, out var cached, out var generation))
                return cached;

            var response = await next().ConfigureAwait(false);
            if (!cancellationToken.IsCancellationRequested && response is not null && (shouldStore?.Invoke(response) ?? true))
                cache.Store(key, response, generation, cancellationToken);

            return response;
        }
    }

    private sealed class Cache<TRequest, TResponse>(TimeProvider clock, TimeSpan lifetime, int capacity)
        : IResponseCache<TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        private readonly object sync = new();
        private readonly Dictionary<ResponseCacheKey, Entry> entries = new();
        private object generation = new();

        public bool TryRead(ResponseCacheKey key, out TResponse result, out object snapshot)
        {
            lock (sync)
            {
                snapshot = generation;
                if (entries.TryGetValue(key, out var entry))
                {
                    if (clock.GetElapsedTime(entry.Created) < lifetime)
                    {
                        result = entry.Value;
                        return true;
                    }
                    entries.Remove(key);
                }
                result = default!;
                return false;
            }
        }

        public void Store(ResponseCacheKey key, TResponse value, object snapshot, CancellationToken cancellationToken)
        {
            lock (sync)
            {
                if (cancellationToken.IsCancellationRequested || snapshot != generation || entries.ContainsKey(key))
                    return;
                if (entries.Count == capacity)
                    entries.Remove(entries.MinBy(pair => pair.Value.Created).Key);
                entries.Add(key, new Entry(value, clock.GetTimestamp()));
            }
        }

        public void Invalidate(ResponseCacheKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            lock (sync)
            {
                generation = new object();
                entries.Remove(key);
            }
        }

        public void InvalidatePartition(string partition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(partition);
            lock (sync)
            {
                generation = new object();
                foreach (var key in entries.Keys.Where(key => key.Partition == partition).ToArray())
                    entries.Remove(key);
            }
        }

        public void Clear()
        {
            lock (sync)
            {
                generation = new object();
                entries.Clear();
            }
        }

        private sealed record Entry(TResponse Value, long Created);
    }
}
