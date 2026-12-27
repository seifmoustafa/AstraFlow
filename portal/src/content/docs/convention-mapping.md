# Opt-In Convention Mapping

`AstraFlow.Mapper.Conventions` brings profile-based convention mapping to AstraFlow as a strictly opt-in package with built-in guards against silent unmapped members and accidental exposure of sensitive fields.

## Installation & Registration

Install `AstraFlow.Mapper.Conventions` alongside `AstraFlow.Mapper`:

```bash
dotnet add package AstraFlow.Mapper.Conventions
```

Register `AddAstraFlowConventionMapping` after `AddAstraFlowMapper`:

```csharp
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;

builder.Services
    .AddAstraFlowMapper(typeof(Program))
    .AddAstraFlowConventionMapping(
        catalog => catalog.AddProfile<CatalogMappingProfile>(),
        options =>
        {
            options.StrictMode = true;
            options.RequireExplicitSensitiveMemberAllow = true;
        });
```

Convention mapping is never active by default—only assemblies that call `AddAstraFlowConventionMapping` enable profile-based matching.

## Writing a `ConventionMappingProfile`

Define explicit `CreateMap<TSource, TDestination>()` pairs inside a `ConventionMappingProfile` subclass and configure allow-lists, ignores, hooks, or flattening explicitly:

```csharp
using AstraFlow.Mapper.Conventions;

public sealed class CatalogMappingProfile : ConventionMappingProfile
{
    public CatalogMappingProfile()
    {
        AddValueTransformer<string>(value => value?.Trim());

        CreateMap<ProductEntity, ProductDto>()
            .Ignore(nameof(ProductDto.InternalScore))
            .EnableFlattening();

        CreateMap<UpdateProductInput, ProductEntity>()
            .EnableUpdateMapping()
            .Ignore(nameof(ProductEntity.Id));
    }
}
```

## Built-In Safety Guards

`ConventionMappingOptions` (bound from `Mapping:Conventions`) protects application boundaries out of the box:

- **`StrictMode` (default `true`):** Startup validation fails on errors and warnings, including unused source properties. Errors still block startup when strict mode is disabled.
- **`RequireExplicitSensitiveMemberAllow` (default `true`):** Blocks mapping members matching sensitive patterns from `AstraFlow.Security` (`password`, `secret`, `token`, `apikey`, `credential`, `salt`, etc.) unless `.AllowSensitiveMember("...")` is explicitly declared.
- **`AllowCaseInsensitiveMemberMatching` (default `false`):** Keeps member matching exact unless opted into globally or per map via `.UseCaseInsensitiveMemberMatching()`.

**New in 2.6.0** — If `ProductDto` deliberately leaves out `ProductEntity.InternalCode`, use `CreateMap<ProductEntity, ProductDto>().AllowUnmappedSource(s => s.InternalCode)`. The mapping plan records the unused property as an informational finding for this pair. Other unused properties still produce warnings. This setting does not prevent a matching property from being mapped or grant permission to map sensitive data.

In 2.6.0, mapping `Address.City` through flattening or included members counts `Address` as used. The plan retains the full path. Explicit mappings and direct source members take priority, followed by included members and then flattening. Within each group an exact name wins over case-insensitive matches.

**Upgrading to 2.6** — If both `Home.Email` and `Work.Email` match `Email`, earlier releases could pick the first parent. AstraFlow 2.6.0 reports `AFC003` with both paths even when strict mode is off. The same rule applies when two paths flatten to one name. Choose the intended value with `.ForMember(d => d.Email, m => m.MapFrom(s => s.Work.Email))`. Check the plan for any remaining unused source properties.

## Update Mapping with `IConventionMapper`

Use `IConventionMapper.MapInto` to update an existing destination instance when `.EnableUpdateMapping()` is enabled on that pair:

```csharp
using AstraFlow.Mapper.Conventions;

public sealed class UpdateProductHandler(IConventionMapper conventionMapper, IProductRepo repo)
{
    public async Task HandleAsync(Guid id, UpdateProductInput input, CancellationToken ct)
    {
        var entity = await repo.FindAsync(id, ct);
        conventionMapper.MapInto(input, entity);
    }
}
```

## Advanced Profile Features

- **Constructor & immutable support:** Automatically resolves constructor parameters alongside writable members and tracks resolved plans for diagnostics.
- **Inheritance & polymorphism:** Chain `.IncludeBase<TBaseSource, TBaseDestination>()` and `.IncludeDerived<TDerivedSource, TDerivedDestination>()` cleanly.
- **Lifecycle hooks:** Attach `.BeforeMap((src, dest) => ...)` and `.AfterMap((src, dest) => ...)` callbacks per mapping pair.

In 2.7.0, compare two profiles with `MappingPlanDiff` from `AstraFlow.Mapper.Conventions`. Select one plan for the same source and destination from each `IMappingPlanProvider`.

```csharp
var diff = MappingPlanDiff.Compare(previousPlan, currentPlan);
foreach (var change in diff.MemberChanges)
{
    Console.WriteLine($"{change.DestinationMember} changed from {change.PreviousSourceMember} to {change.CurrentSourceMember}");
}
```

`HasChanges` covers source paths, binding changes and diagnostic findings. For example, acknowledging an unused source with `AllowUnmappedSource` moves the warning into `RemovedFindings` and adds an informational entry to `AddedFindings`. The comparison ignores list order and message wording. Keep tests for the behavior of custom resolvers and converters.

## Related Guides

- Compare against handwritten rules in [Explicit Object Mapping](/docs/mapper).
- Review sensitive name classification in [Secure Identifiers & Sensitive Data Policies](/docs/secure-ids).
