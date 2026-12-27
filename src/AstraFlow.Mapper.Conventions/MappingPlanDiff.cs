namespace AstraFlow.Mapper.Conventions;

/// <summary>Changes to member bindings and diagnostic findings for one mapping pair.</summary>
public sealed class MappingPlanDiff
{
    private MappingPlanDiff(
        IReadOnlyList<MappingPlanMemberChange> memberChanges,
        IReadOnlyList<MappingPlanFindingKey> addedFindings,
        IReadOnlyList<MappingPlanFindingKey> removedFindings)
    {
        MemberChanges = memberChanges;
        AddedFindings = addedFindings;
        RemovedFindings = removedFindings;
    }

    /// <summary>Whether any member or finding changed.</summary>
    public bool HasChanges => MemberChanges.Count != 0 || AddedFindings.Count != 0 || RemovedFindings.Count != 0;

    /// <summary>Added, removed or changed bindings ordered by destination member.</summary>
    public IReadOnlyList<MappingPlanMemberChange> MemberChanges { get; }

    /// <summary>Findings present more often in the current plan, once per additional occurrence.</summary>
    public IReadOnlyList<MappingPlanFindingKey> AddedFindings { get; }

    /// <summary>Findings present more often in the previous plan, once per removed occurrence.</summary>
    public IReadOnlyList<MappingPlanFindingKey> RemovedFindings { get; }

    /// <summary>
    /// Compares member paths, decisions and findings using ordinal names. Ignores ordering,
    /// member reasons and finding messages. Does not execute any mapping rules.
    /// </summary>
    /// <exception cref="ArgumentNullException">Either plan is null.</exception>
    /// <exception cref="ArgumentException">Type names differ or a plan repeats a destination member.</exception>
    public static MappingPlanDiff Compare(MappingPlan previous, MappingPlan current)
    {
        if (previous is null)
        {
            throw new ArgumentNullException(nameof(previous));
        }

        if (current is null)
        {
            throw new ArgumentNullException(nameof(current));
        }

        if (previous.SourceType != current.SourceType || previous.DestinationType != current.DestinationType)
        {
            throw new ArgumentException("Both plans must describe the same source and destination types.", nameof(current));
        }

        var before = previous.Members.ToDictionary(member => member.DestinationMember, StringComparer.Ordinal);
        var after = current.Members.ToDictionary(member => member.DestinationMember, StringComparer.Ordinal);
        var changes = new List<MappingPlanMemberChange>();
        foreach (var name in before.Keys.Union(after.Keys, StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal))
        {
            before.TryGetValue(name, out var oldMember);
            after.TryGetValue(name, out var newMember);
            if (oldMember?.SourceMember != newMember?.SourceMember || oldMember?.Decision != newMember?.Decision)
            {
                changes.Add(new MappingPlanMemberChange(name, oldMember?.SourceMember, oldMember?.Decision,
                    newMember?.SourceMember, newMember?.Decision));
            }
        }

        var oldFindings = CountFindings(previous);
        var newFindings = CountFindings(current);
        return new MappingPlanDiff(changes.AsReadOnly(),
            ExcessFindings(newFindings, oldFindings), ExcessFindings(oldFindings, newFindings));
    }

    private static Dictionary<MappingPlanFindingKey, int> CountFindings(MappingPlan plan)
    {
        return plan.Findings
            .GroupBy(finding => new MappingPlanFindingKey(finding.Code, finding.Member, finding.Severity))
            .ToDictionary(group => group.Key, group => group.Count());
    }

    private static IReadOnlyList<MappingPlanFindingKey> ExcessFindings(
        Dictionary<MappingPlanFindingKey, int> counts,
        Dictionary<MappingPlanFindingKey, int> comparison)
    {
        var excess = new List<MappingPlanFindingKey>();
        foreach (var pair in counts.OrderBy(pair => pair.Key.Code, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Key.Member, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Key.Severity))
        {
            comparison.TryGetValue(pair.Key, out var existing);
            for (var i = existing; i < pair.Value; i++)
            {
                excess.Add(pair.Key);
            }
        }

        return excess.AsReadOnly();
    }
}

/// <summary>One changed destination binding, without free-form reasons.</summary>
/// <param name="DestinationMember">The destination member path.</param>
/// <param name="PreviousSourceMember">The original source path, if any.</param>
/// <param name="PreviousDecision">The original decision, or null for a new binding.</param>
/// <param name="CurrentSourceMember">The current source path, if any.</param>
/// <param name="CurrentDecision">The current decision, or null for a removed binding.</param>
public sealed record MappingPlanMemberChange(
    string DestinationMember,
    string? PreviousSourceMember,
    string? PreviousDecision,
    string? CurrentSourceMember,
    string? CurrentDecision);

/// <summary>Identifies a finding without its free-form diagnostic message.</summary>
/// <param name="Code">Stable finding code.</param>
/// <param name="Member">Related member, or null for a plan-wide finding.</param>
/// <param name="Severity">Finding severity.</param>
public sealed record MappingPlanFindingKey(string Code, string? Member, MappingPlanFindingSeverity Severity);
