# Mapping upgrades in 2.7.0

AstraFlow 2.7.0 adds explicit controls for immutable commands, partial updates, collections and coverage checks. Existing mappings keep their defaults. Choose these features independently.

## Runtime mapping and projections

Explicit mappings still evaluate each rule for every source item, including mixed runtime types. The mapper stops at the second match and reports ambiguity before invoking a rule. Array inputs reserve destination list capacity up front. Successful registry lookups avoid building a temporary list of matching projections.

Use `TryGet<TSource, TDestination>` for ordinary projections and `TryGetParameterized<TSource, TDestination, TParameters>` for parameterized projections. A parameterized registration by itself no longer causes an invalid cast during an ordinary lookup.

## Preserve server-owned properties

Reference AstraFlow.Mapper and install AstraFlow.Generators as a private compiler dependency in the project containing the mapping method. A constructor-only method passes matched constructor arguments and leaves property initializers alone.

```csharp
using AstraFlow.Mapper;

public sealed record Input(int ProductId, string Name, string Role);
public readonly record struct ProductId(int Value);
public sealed record Command(
    [AstraValueConverter(typeof(Maps), nameof(Maps.ToId))] ProductId ProductId,
    string Name)
{
    public string Role { get; init; } = "host";
}

public static partial class Maps
{
    public static ProductId ToId(int value) => new(value);

    [AstraGenerateMapping(ConstructorOnly = true)]
    public static partial Command Convert(Input input);
}
```

The input role is ignored. The application still owns authorization and validation. Use one accessible supported constructor, match every parameter by name, and supply a static converter with exact types and nullability for typed IDs. Constructor-only generation rejects missing sources, sensitive names on mapped inputs, required properties and ambiguous constructors with `AFM001`. An optional constructor parameter still needs a matching input. Keep explicit code for additional context, encryption and I/O.

## Distinguish omitted fields from explicit null

Use AstraFlow.Mapper.Conventions for mutable destinations. An existing `View` might have a nullable `Name` that a user can clear. Declare the corresponding property on `Patch` as `PatchValue<string?>`.

```csharp
catalog.CreateMap<Patch, View>()
    .EnableUpdateMapping()
    .ForMember(view => view.Name, member => member
        .MapWhenPresent(input => input.Name)
        .Condition(input => input.Id != 0));
```

Call `mapper.MapInto(patch, existing)`. A default patch value leaves the member unchanged. A supplied `new PatchValue<string?>(null)` clears it unless null substitution applies. A false condition preserves the member. Supply a direct, public property and a single source binding. The host must distinguish absence and null during deserialization. The wrapper alone does not configure JSON binding.

## Synchronize a collection by stable key

Configure the element pair for update mapping. To combine inserted rows with existing objects, pass both key selectors.

```csharp
var result = mapper.SynchronizeByKey(
    incoming, existing, row => row.Id, view => view.Id);
```

Matched objects change in place. The returned list has source order followed by unmatched existing objects in their original order. Use `removeMissing: true` to omit these objects from the result. Apply the returned membership to your own collection or persistence layer. The operation rejects duplicate or null keys before mutation. A mapping failure after updates begin can leave earlier objects changed. The host owns rollback and authorization for removals.

Use explicit `IncludeDerived` registrations for polymorphic convention pairs and `AstraDerivedMapping` for supported generated collection elements. Test each derived shape independently, particularly when key conversion is involved.

## Check destination coverage

```csharp
var coverage = PlanCoverage.ForMapping(mappingPlan, new[] { "Id", "Name" });
var selection = PlanCoverage.ForProjection(projectionPlan, new[] { "Id", "Name" });
```

Inspect `IsComplete`, `RequiredCount` and the sorted `Missing` names. Names are ordinal and duplicates count once. Conditional assignments count as declared. Projection plans may expose nested members and constructor argument names. Check the actual plan before choosing requirements.

Combine coverage with `MappingPlanDiff.Compare` for a change review. A transformer can change behavior while its source path stays the same. Test representative output and redaction separately. For EF Core, run `ValidateProjectionTranslation` and execute a projected query against the intended provider with different parameter values. A successful translation check alone cannot prove the returned data is correct.
