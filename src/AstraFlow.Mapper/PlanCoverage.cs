namespace AstraFlow.Mapper;

/// <summary>
/// Reports the configured destination members missing from a mapping or projection plan.
/// Comparisons are ordinal. This measures declarations, not runtime values or provider translation.
/// </summary>
public sealed class PlanCoverage
{
    private PlanCoverage(IEnumerable<string> required, IEnumerable<string> mapped)
    {
        if (required is null)
            throw new ArgumentNullException(nameof(required));
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in required)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Required member names must be non-empty.", nameof(required));
            names.Add(name);
        }
        RequiredCount = names.Count;
        names.ExceptWith(mapped);
        Missing = Array.AsReadOnly(names.ToArray());
    }

    /// <summary>Gets the number of distinct destination names requested.</summary>
    public int RequiredCount { get; }

    /// <summary>Gets the names with no recognized active mapping, sorted ordinally.</summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>Gets whether every requested destination name has a binding.</summary>
    public bool IsComplete => Missing.Count == 0;

    /// <summary>Checks configured mapping decisions. Conditional bindings count as declared.</summary>
    public static PlanCoverage ForMapping(MappingPlan plan, IEnumerable<string> required)
    {
        if (plan is null)
            throw new ArgumentNullException(nameof(plan));
        return new PlanCoverage(required, plan.Members.Where(member => member.Decision is
            "Mapped" or "MappedWhen" or "MappedWhenPresent" or "MappedWithNullSubstitute" or "ConstructorBound"
            or "Substituted" or "IncludedMember" or "Resolved" or "Converted" or "Transformed"
            or "Flattened" or "Unflattened" or "EnumToString" or "EnumToEnum" or "Collection")
            .Select(member => member.DestinationMember));
    }

    /// <summary>
    /// Checks the expression reader's member inventory, which may include nested or conditional assignments.
    /// Use the exact constructor argument or assignment names exposed by the plan.
    /// </summary>
    public static PlanCoverage ForProjection(ProjectionPlan plan, IEnumerable<string> required)
    {
        if (plan is null)
            throw new ArgumentNullException(nameof(plan));
        return new PlanCoverage(required, plan.Members.Where(member =>
            member.Decision is "Assigned" or "Parameterized" or "Constructed")
            .Select(member => member.DestinationMember));
    }
}
