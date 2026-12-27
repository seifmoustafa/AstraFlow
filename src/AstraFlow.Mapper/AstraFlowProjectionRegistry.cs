using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;

namespace AstraFlow.Mapper;

internal sealed class AstraFlowProjectionRegistry : IProjectionRegistry, IParameterizedProjectionRegistry
{
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;

    private readonly IServiceProvider _serviceProvider;
    private readonly IReadOnlyList<ProjectionDescriptor> _descriptors;
    private IReadOnlyList<ProjectionEntry>? _entries;

    public AstraFlowProjectionRegistry(
        IServiceProvider serviceProvider,
        IEnumerable<ProjectionDescriptor> descriptors)
    {
        _serviceProvider = serviceProvider;
        _descriptors = descriptors.ToArray();
    }

    public IReadOnlyList<ProjectionRegistration> Registrations =>
        GetEntries()
            .Select(entry => entry.Registration)
            .OrderBy(registration => registration.SourceType.FullName, StringComparer.Ordinal)
            .ThenBy(registration => registration.DestinationType.FullName, StringComparer.Ordinal)
            .ThenBy(registration => registration.Name, NameComparer)
            .ThenBy(registration => registration.ImplementationType.FullName, StringComparer.Ordinal)
            .ToArray();

    public IProjection<TSource, TDestination> Get<TSource, TDestination>()
    {
        return (IProjection<TSource, TDestination>)Resolve(typeof(TSource), typeof(TDestination),
            null, null);
    }

    public IProjection<TSource, TDestination> Get<TSource, TDestination>(string name)
    {
        var normalizedName = NormalizeRequiredName(name);
        return (IProjection<TSource, TDestination>)Resolve(typeof(TSource), typeof(TDestination),
            null, normalizedName);
    }

    public bool TryGet<TSource, TDestination>(out IProjection<TSource, TDestination> projection)
    {
        try
        {
            projection = Get<TSource, TDestination>();
            return true;
        }
        catch (InvalidOperationException)
        {
            projection = default!;
            return false;
        }
    }

    public bool TryGet<TSource, TDestination>(string name, out IProjection<TSource, TDestination> projection)
    {
        try
        {
            projection = Get<TSource, TDestination>(name);
            return true;
        }
        catch (InvalidOperationException)
        {
            projection = default!;
            return false;
        }
    }

    internal IReadOnlyList<ProjectionEntry> GetEntries()
    {
        return _entries ??= _descriptors
            .Select(CreateEntry)
            .ToArray();
    }

    private ProjectionEntry CreateEntry(ProjectionDescriptor descriptor)
    {
        var instance = _serviceProvider.GetRequiredService(descriptor.ImplementationType);
        var name = GetProjectionName(instance, descriptor);
        var registration = new ProjectionRegistration(
            descriptor.SourceType,
            descriptor.DestinationType,
            name,
            descriptor.ParameterType,
            descriptor.ServiceType,
            descriptor.ImplementationType,
            descriptor.Lifetime);

        return new ProjectionEntry(registration, instance);
    }

    private static string? GetProjectionName(object instance, ProjectionDescriptor descriptor)
    {
        var namedInterface = descriptor.ImplementationType
            .GetInterfaces()
            .FirstOrDefault(type =>
                type.IsGenericType &&
                type.GetGenericTypeDefinition() == typeof(INamedProjection<,>) &&
                type.GetGenericArguments()[0] == descriptor.SourceType &&
                type.GetGenericArguments()[1] == descriptor.DestinationType);

        namedInterface ??= descriptor.ImplementationType
            .GetInterfaces()
            .FirstOrDefault(type =>
                type.IsGenericType &&
                type.GetGenericTypeDefinition() == typeof(INamedParameterizedProjection<,,>) &&
                type.GetGenericArguments()[0] == descriptor.SourceType &&
                type.GetGenericArguments()[1] == descriptor.DestinationType &&
                type.GetGenericArguments()[2] == descriptor.ParameterType);

        if (namedInterface is null)
            return null;

        var name = namedInterface
            .GetProperty(nameof(INamedProjection<object, object>.Name))!
            .GetValue(instance) as string;

        if (name is null)
            return null;

        if (string.IsNullOrWhiteSpace(name))
            return name;

        return name.Trim();
    }

    public IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<TSource, TDestination, TParameters>()
    {
        return (IParameterizedProjection<TSource, TDestination, TParameters>)Resolve(typeof(TSource), typeof(TDestination),
            typeof(TParameters), null);
    }

    public IParameterizedProjection<TSource, TDestination, TParameters> GetParameterized<TSource, TDestination, TParameters>(
        string name)
    {
        var normalizedName = NormalizeRequiredName(name);
        return (IParameterizedProjection<TSource, TDestination, TParameters>)Resolve(typeof(TSource), typeof(TDestination),
            typeof(TParameters), normalizedName);
    }

    public bool TryGetParameterized<TSource, TDestination, TParameters>(
        out IParameterizedProjection<TSource, TDestination, TParameters> projection)
    {
        try
        {
            projection = GetParameterized<TSource, TDestination, TParameters>();
            return true;
        }
        catch (InvalidOperationException)
        {
            projection = default!;
            return false;
        }
    }

    public bool TryGetParameterized<TSource, TDestination, TParameters>(
        string name,
        out IParameterizedProjection<TSource, TDestination, TParameters> projection)
    {
        try
        {
            projection = GetParameterized<TSource, TDestination, TParameters>(name);
            return true;
        }
        catch (InvalidOperationException)
        {
            projection = default!;
            return false;
        }
    }

    private object Resolve(Type source, Type destination, Type? parameters, string? name)
    {
        ProjectionEntry? match = null;
        List<string>? conflicts = null;
        var entries = GetEntries();
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var registration = entry.Registration;
            if (registration.SourceType != source || registration.DestinationType != destination ||
                registration.ParameterType != parameters || !NameComparer.Equals(registration.Name, name))
                continue;

            if (match is null)
                match = entry;
            else
            {
                conflicts ??= new List<string> { ImplementationName(match) };
                conflicts.Add(ImplementationName(entry));
            }
        }

        if (match is not null && conflicts is null)
            return match.Instance;

        var kind = parameters is null ? "projection" : "parameterized projection";
        var label = name is null ? $"unnamed {kind}" : $"{kind} named '{name}'";
        label += $" from '{source.FullName}' to '{destination.FullName}'";
        if (parameters is not null)
            label += $" with parameters '{parameters.FullName}'";
        if (conflicts is null)
            throw new InvalidOperationException($"No {label} is registered.");

        conflicts.Sort(StringComparer.Ordinal);
        throw new InvalidOperationException(
            $"Multiple {label} registrations were found: {string.Join(", ", conflicts)}.");

        static string ImplementationName(ProjectionEntry entry) =>
            entry.Registration.ImplementationType.FullName ?? entry.Registration.ImplementationType.Name;
    }

    private static string NormalizeRequiredName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Projection name cannot be null or whitespace.", nameof(name));

        return name.Trim();
    }

    internal sealed record ProjectionEntry(ProjectionRegistration Registration, object Instance)
    {
        public LambdaExpression? GetExpression()
        {
            var expressionProperty = Registration.ServiceType.GetProperty(nameof(IProjection<object, object>.Expression));
            return expressionProperty?.GetValue(Instance) as LambdaExpression;
        }
    }
}
