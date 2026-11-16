using AstraFlow.Mapper;

namespace AstraFlow.Diagnostics;

/// <summary>
/// Versioned partial snapshot of AstraFlow registrations, projections, and declared mapping plans.
/// </summary>
/// <param name="Format">Stable format discriminator for manifest consumers.</param>
/// <param name="SchemaVersion">Integer schema version.</param>
/// <param name="Completeness">Always <c>partial</c>; this is a captured registration snapshot, not a runtime execution trace.</param>
/// <param name="Scope">The data sources included in this snapshot.</param>
/// <param name="Registrations">AstraFlow service descriptors and projection metadata captured by diagnostics.</param>
/// <param name="Relationships">Relationships supported by captured service descriptors, projection metadata, and mapping plans; unknown implementations remain labeled unknown.</param>
/// <param name="MappingPlans">Mapping plans returned by registered mapping-plan providers.</param>
public sealed record AstraFlowManifest(
    string Format,
    int SchemaVersion,
    string Completeness,
    string Scope,
    IReadOnlyList<AstraFlowManifestRegistration> Registrations,
    IReadOnlyList<AstraFlowManifestRelationship> Relationships,
    IReadOnlyList<AstraFlowManifestMappingPlan> MappingPlans);

/// <summary>
/// Describes one service registration included in a flow manifest.
/// </summary>
/// <param name="Id">Stable identity for this registration, including duplicate occurrences.</param>
/// <param name="Category">The AstraFlow registration category.</param>
/// <param name="ServiceType">The registered service contract type.</param>
/// <param name="ImplementationType">The implementation type when the descriptor exposes one.</param>
/// <param name="Lifetime">The dependency injection lifetime.</param>
/// <param name="RegistrationOrder">The registration position among matching service descriptors for ordered mediator stages; otherwise null.</param>
/// <param name="Provenance">How this registration was observed.</param>
/// <param name="Name">The optional projection name; otherwise null.</param>
public sealed record AstraFlowManifestRegistration(
    string Id,
    string Category,
    string ServiceType,
    string? ImplementationType,
    string Lifetime,
    int? RegistrationOrder,
    AstraFlowManifestProvenance Provenance,
    string? Name = null);

/// <summary>
/// Describes a relationship supported by the captured registration snapshot.
/// </summary>
/// <param name="Id">Stable identity for the relationship.</param>
/// <param name="Kind">Relationship kind, such as <c>handles-request</c> or <c>pipeline-behavior</c>.</param>
/// <param name="Source">The source type or registration identifier.</param>
/// <param name="Target">The target type or registration identifier, or <c>unknown</c> when a factory hides the implementation type.</param>
/// <param name="Order">Registration order for pipeline behaviors; otherwise null.</param>
/// <param name="Provenance">How this relationship was observed.</param>
public sealed record AstraFlowManifestRelationship(
    string Id,
    string Kind,
    string Source,
    string Target,
    int? Order,
    AstraFlowManifestProvenance Provenance);

/// <summary>
/// Describes a mapping plan and its member decisions.
/// </summary>
/// <param name="Id">Stable identity derived from the source and destination types.</param>
/// <param name="SourceType">The mapping source type.</param>
/// <param name="DestinationType">The mapping destination type.</param>
/// <param name="Members">Member-level mapping decisions.</param>
/// <param name="Provenance">How this mapping plan was observed.</param>
public sealed record AstraFlowManifestMappingPlan(
    string Id,
    string SourceType,
    string DestinationType,
    IReadOnlyList<AstraFlowManifestMappingMember> Members,
    AstraFlowManifestProvenance Provenance);

/// <summary>
/// Describes one member decision in a mapping plan.
/// </summary>
/// <param name="Id">Stable identity within the mapping plan.</param>
/// <param name="DestinationMember">The destination member name.</param>
/// <param name="SourceMember">The matched source member name, if any.</param>
/// <param name="Decision">The mapping decision.</param>
public sealed record AstraFlowManifestMappingMember(
    string Id,
    string DestinationMember,
    string? SourceMember,
    string Decision);

/// <summary>
/// Identifies the observation source and confidence of a manifest record.
/// </summary>
/// <param name="Kind">The source, such as <c>service-descriptor-snapshot</c> or <c>mapping-plan-provider</c>.</param>
/// <param name="Confidence">The confidence label for the recorded fact, such as <c>known</c> or <c>unknown</c>.</param>
public sealed record AstraFlowManifestProvenance(string Kind, string Confidence);
