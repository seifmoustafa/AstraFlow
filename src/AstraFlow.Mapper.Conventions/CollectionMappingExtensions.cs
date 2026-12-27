namespace AstraFlow.Mapper.Conventions;

/// <summary>Combines explicit update mappings with key-based collection reconciliation.</summary>
public static class CollectionMappingExtensions
{
    /// <summary>
    /// Updates matched destination objects in place and returns the reconciled membership in source order.
    /// Missing items are kept at the end in their original order unless removal is explicitly requested.
    /// Duplicate keys fail before mapping. The caller owns rollback if an update fails.
    /// </summary>
    public static IReadOnlyList<TDestination> SynchronizeByKey<TSource, TDestination, TKey>(
        this IConventionMapper mapper,
        IEnumerable<TSource> source,
        IEnumerable<TDestination> destination,
        Func<TSource, TKey> sourceKey,
        Func<TDestination, TKey> destinationKey,
        bool removeMissing = false,
        IEqualityComparer<TKey>? comparer = null)
        where TKey : notnull
        where TSource : class
        where TDestination : class
    {
        if (mapper is null) throw new ArgumentNullException(nameof(mapper));
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (destination is null) throw new ArgumentNullException(nameof(destination));
        if (sourceKey is null) throw new ArgumentNullException(nameof(sourceKey));
        if (destinationKey is null) throw new ArgumentNullException(nameof(destinationKey));
        comparer ??= EqualityComparer<TKey>.Default;

        var existing = new Dictionary<TKey, TDestination>(comparer);
        var order = new List<TKey>();
        foreach (var item in destination)
        {
            if (item is null)
                throw new ArgumentException("Destination items cannot be null.", nameof(destination));
            var key = destinationKey(item);
            if (key is null || existing.ContainsKey(key))
                throw new ArgumentException("Destination keys must be non-null and unique.", nameof(destination));
            existing.Add(key, item);
            order.Add(key);
        }

        var incoming = new List<(TKey Key, TSource Item)>();
        var seen = new HashSet<TKey>(comparer);
        foreach (var input in source)
        {
            if (input is null)
                throw new ArgumentException("Source items cannot be null.", nameof(source));
            var key = sourceKey(input);
            if (key is null || !seen.Add(key))
                throw new ArgumentException("Source keys must be non-null and unique.", nameof(source));
            incoming.Add((key, input));
        }

        var result = new List<TDestination>(incoming.Count);
        foreach (var pair in incoming)
        {
            var mapped = existing.TryGetValue(pair.Key, out var current)
                ? mapper.MapInto(pair.Item, current)
                : mapper.Map<TDestination>(pair.Item);
            if (mapped is null || !comparer.Equals(pair.Key, destinationKey(mapped)))
                throw new InvalidOperationException("The mapped item did not preserve its key.");
            result.Add(mapped);
        }

        if (!removeMissing)
        {
            foreach (var key in order)
                if (!seen.Contains(key))
                    result.Add(existing[key]);
        }
        return result;
    }
}
