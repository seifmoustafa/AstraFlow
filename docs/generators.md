# AstraFlow Generators

AstraFlow `1.8.3` introduced the `AstraFlow.Generators` package foundation for generated mediator component registration. AstraFlow `1.8.4` adds generated mapper and projection metadata on top of that foundation.

The generator emits readable code for components discovered in the current compilation. Runtime assembly scanning remains available and should stay as the fallback path while apps validate generated output in their own build.

## Install

Use the generator package from application or library projects that reference `AstraFlow.Mediator`:

```powershell
dotnet add package AstraFlow.Generators --version 2.7.0
```

Generator packages should be referenced privately so they do not flow transitively to consumers:

```xml
<PackageReference Include="AstraFlow.Generators" Version="2.7.0" PrivateAssets="all" />
```

## Scope In 1.8.4

`1.8.4` includes the `1.8.3` generated mediator registration APIs and adds `AstraFlow.Mapper.AstraFlowGeneratedMapperMetadataRegistration` with:

- `AddAstraFlowGeneratedMapperMetadata(this IServiceCollection services)`,
- `GetAstraFlowGeneratedMapperMetadata()`,
- generated mapping rule implementation metadata,
- declared mapping rule flags,
- generated projection source/destination metadata,
- generated parameterized projection metadata,
- generated named projection flags,
- deterministic ordering by implementation and service type.

The `1.8.3` mediator generator still emits `AstraFlow.Mediator.AstraFlowGeneratedMediatorRegistration` with:

- `AddAstraFlowGeneratedMediatorRegistrations(this IServiceCollection services)`,
- closed `IRequestHandler<TRequest>` registrations,
- closed `IRequestHandler<TRequest, TResponse>` registrations,
- closed `INotificationHandler<TNotification>` registrations,
- closed `IStreamRequestHandler<TRequest, TResponse>` registrations,
- closed request pre-processor registrations,
- closed request post-processor registrations,
- closed request exception action registrations,
- closed request exception handler registrations,
- deterministic ordering by service type and implementation type,
- readable generated C# with fully qualified type names.

It does not include:

- generated runtime mapper dispatch tables,
- generated convention mapping plans,
- generated diagnostics metadata integration,
- open generic handler registration,
- a generator-only runtime mode,
- migration guidance that removes runtime scanning.

## Usage

Register AstraFlow mediator normally, then add the generated component registrations:

```csharp
using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

services.AddAstraFlowMediator();
services.AddAstraFlowGeneratedMediatorRegistrations();
```

`AddAstraFlowMediator()` registers the mediator runtime services. `AddAstraFlowGeneratedMediatorRegistrations()` adds deterministic compile-time registrations for components found in the current project. If you pass marker assemblies to `AddAstraFlowMediator(...)`, runtime scanning remains the fallback path and may duplicate generated component registrations.

The repository also includes `samples/GeneratedMediatorRegistrationSample`, which builds the generated registration extension from a consumer-style app.

Generated mapper metadata can be registered and read through dependency injection:

```csharp
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

services.AddAstraFlowMapper(typeof(Program));
services.AddAstraFlowGeneratedMapperMetadata();

using var provider = services.BuildServiceProvider();
var metadata = provider
    .GetRequiredService<IGeneratedMapperMetadataProvider>()
    .GetMetadata();
```

Or read directly without a service provider:

```csharp
var metadata = AstraFlowGeneratedMapperMetadataRegistration.GetAstraFlowGeneratedMapperMetadata();
```

## Generated Shape

The generated extension method is intentionally simple:

```csharp
namespace AstraFlow.Mediator
{
    public static class AstraFlowGeneratedMediatorRegistration
    {
        public static IServiceCollection AddAstraFlowGeneratedMediatorRegistrations(
            this IServiceCollection services)
        {
            services.AddScoped<IRequestHandler<Ping, string>, PingHandler>();
            return services;
        }
    }
}
```

The actual generated file uses fully qualified names to avoid relying on imports in user code.

## Safety Notes

- Keep runtime scanning available until your app has verified generated registrations in CI.
- Use `PrivateAssets="all"` for generator package references.
- Treat generated registration as an optimization and AOT/trimming foundation, not as a replacement for mediator runtime validation.
- Generated code is deterministic and source-auditable so package consumers can inspect it during builds.


## v2.1 generated mapping execution (draft)

Executable mapping was implemented in [PR #34](https://github.com/seifmoustafa/AstraFlow/pull/34) and merged. A GitHub Release v2.1.0 exists, but NuGet publication has not been verified. The older generator APIs above form the existing mediator-registration and mapper/projection-metadata foundation. Use the generated mapping example only with a package version that is available to your consumer.

Reference `AstraFlow.Mapper` and `AstraFlow.Generators` (as a private analyzer) and explicitly declare a mapping method:

```csharp
using AstraFlow.Mapper;

public static partial class CustomerMaps
{
    [AstraGenerateMapping]
    public static partial CustomerDto ToDto(Customer source);
}
```

The generator emits a deterministic, readable implementation with a direct null guard and typed assignments. It neither invokes `IMapper` nor registers a runtime rule. The API is intentionally separate: this generated method always constructs a new destination, unlike runtime facade identity/collection precedence.

**Request-to-command mapping in 2.7.0 (upcoming)**

A command can declare scalar defaults in its primary constructor while the API passes each request value explicitly.

```csharp
using AstraFlow.Mapper;

public sealed record CreateRequest(int? Quantity, string Name, string? Notes);
public sealed record CreateCommand(string Name, string? Notes = "default", int? Quantity = 5);

public static partial class Maps
{
    [AstraGenerateMapping]
    public static partial CreateCommand ToCommand(this CreateRequest request);
}
```

`new CreateRequest(null, "item", null).ToCommand()` preserves both nulls. The generated call supplies every argument in command order, so C# defaults apply only to callers that omit arguments.

This requires a primary constructor visible in the same compilation. Each parameter needs one public readable property with a matching name (case-insensitive), compatible scalar type and safe nullability. Missing or ambiguous matches, sensitive names and competing overloads produce `AFM001`. Keep authorization and server-owned values in host code. Validate the HTTP request and command separately.

In 2.7.0, apply `[AstraValueConverter]` to a constructor parameter to transform a matching input, such as converting an integer into a typed ID. The constructor owns the converted value. The generated initializer skips the matching property even when it has a public setter. Use a single accessible constructor and a single converter for that member. The static conversion method and all its enclosing types must be accessible from generated code in another file. A file-local converter or an inaccessible enclosing type produces `AFM001`.

For an optional nested object, name the child mapping method explicitly. The 2.7.0 candidate can reuse a converter for a required value when both the source and destination accept null. This works for constructor arguments and writable properties.

```csharp
using AstraFlow.Mapper;

public readonly record struct ZoneId(int Value);
public sealed record AddressInput(string City, int? ZoneId);
public sealed record Address(string City,
    [AstraValueConverter(typeof(OrderMaps), nameof(OrderMaps.ToZone))] ZoneId? ZoneId);
public sealed record OrderInput(AddressInput? Delivery);
public sealed record Order(
    [AstraValueConverter(typeof(OrderMaps), nameof(OrderMaps.ToAddress))] Address? Delivery);

public static partial class OrderMaps
{
    public static ZoneId ToZone(int value) => new(value);
    [AstraGenerateMapping] public static partial Address ToAddress(AddressInput source);
    [AstraGenerateMapping] public static partial Order ToOrder(OrderInput source);
}
```

A missing delivery stays null. If the address exists but its zone is absent, the generated code maps the city and leaves the typed ID null. Each conversion reads its input once. A converter with an exact nullable signature still handles null itself. Sensitive names remain blocked, and the generator never searches for a child mapping implicitly. Keep explicit child mappings acyclic.

## v2.4 enterprise DTO mapping (published in 2.4.0)

The 2.4.0 scope expands this explicitly declared direct-mapping method to common domain-entity and immutable read-model shapes:

- Public readable source properties are resolved through the inheritance chain, including properties inherited from a closed generic base such as `AuditableEntity<Guid>`. A hidden-property ambiguity is an `AFM001` error.
- Existing primitive/enum scalar mappings include `Guid`, `DateTime`, and `DateTimeOffset` without string conversion. These values are copied as-is; no UTC normalization or timezone conversion is performed.
- Nullable scalar flow permits `T` to `T?` and `T?` to `T?`. A nullable source cannot flow to a non-nullable destination without an explicit conversion contract.
- Positional records and source-visible C# primary constructors map each required constructor parameter to one public readable source property by a case-insensitive name match. Constructor argument order follows the destination signature. Ambiguous or unsupported constructor shapes produce `AFM001`.
- An accessible parameterless destination constructor may be followed by a member initializer. Public `init` setters are valid in that initializer. Init-only members are not assigned after construction.

The generator remains a conservative, shallow mapper: no automatic nested-object conversion, numeric widening/narrowing, reverse/domain writes, or silent `IMapper` fallback is introduced. Sensitive destination names remain blocked. Constructor execution is user code and may have its own side effects or exceptions. Direct generated mapping avoids a runtime mapping-plan lookup; it still constructs the destination, and collection projections may allocate. No universal zero-allocation or performance claim is made without scoped benchmarks.

The focused generator suite passes 80 tests, including executable record/entity fixtures, init-only class and record fixtures, negative cases, and inherited-property incremental invalidation. Clean package consumers pass on `netstandard2.0`, `net8.0`, `net9.0`, and `net10.0`. Release and compatibility checks pass locally; hosted CI and remote SourceLink verification remain. This is not a published contract. See [the v2.4 release work plan](plans/v2.4-release.md).

### Supported in the v2.1 branch

- A public or internal top-level static partial class, and a public or internal static partial method with one required value parameter. Extension methods are supported.
- Non-nullable top-level, non-generic classes without inheritance; the source and destination must be available to the consuming compilation. The destination must be a concrete class with a parameterless constructor accessible from the generated mapping's assembly (public, or internal when the destination is declared in the consuming compilation).
- At least one destination instance property. Every destination instance data member must be a public settable non-required property.
- Each destination property must have exactly one public, readable, exact-name source property. The property types must be identical supported scalars: enums, Boolean, integral/floating-point/decimal numeric primitives, `char`, or `string`. No implicit numeric, enum, or other conversions occur.
- Nullable reference members where the source-to-destination flow is safe. `[MaybeNull]` on a source property/getter and `[DisallowNull]` on a destination property/setter are also considered.
- Array and enumerable properties whose destination accepts `List<T>`. Elements may be identical supported scalars or flat classes with matching public scalar properties; generated code uses `Select` and `ToList`. A null source collection maps to an empty list for a non-nullable destination and to `null` for a nullable destination.
- Destination properties annotated with `[AstraValueConverter(typeof(Converter), nameof(Converter.Method))]`. The method must be public or same-assembly internal, static, non-generic, and accept exactly the source property type while returning exactly the destination property type.
- Polymorphic collection properties can declare each supported source/destination subtype pair with repeatable `[AstraDerivedMapping(typeof(SourceChild), typeof(DestinationChild))]` attributes. The generator emits a runtime type switch and throws `InvalidOperationException` for undeclared subtypes; it does not silently drop them.
- Deterministic generated output, per-declaration source hints, and one source-located `AFM001` error for unsupported declarations. Member errors point at the destination member when it is in source, with the mapping declaration as a related location; referenced destination members fall back to the declaration location.

### Unsupported by the v2.1 branch

The generator reports `AFM001` and emits no method for optional, `params`, `scoped`, `ref`, `in`, or `out` parameters; generic/nested/file-local mapping classes or model types; inherited or record source models; abstract models; inaccessible or parameterized-only destination construction; missing/multiple source matches; fields, indexers or other unsupported destination data-member shapes; required or non-public setters; nullable value types; nested objects, delegates, unsupported collection shapes, and unsupported scalar types; incompatible types or unsafe nullability; invalid converters; and duplicate source/destination pairs. Public init-only destination properties are assigned in the generated object initializer when construction is supported. Collection element classes are limited to matching public scalar properties and are mapped one level deep; nested collections, nested objects, and unsafe element nullability are unsupported. Event members are ignored because they are not mapping properties. There is no silent runtime or convention-mapping fallback.

The shared sensitive-name policy blocks default-classified destination names. It is compile-time defense in depth only: the generator cannot evaluate arbitrary runtime policy configuration, and name-based classification is not authorization or a guarantee that a DTO is safe. Diagnostics and generated source contain member metadata, never mapped runtime values.

### AOT and runtime boundaries

The direct generated mapping path was published and executed as Native AOT from a clean package consumer. That result covers the generated method path; it does not imply that runtime mapper assembly scanning or mediator scanning is AOT-safe. Mediator closed-component registration still only wires DI and does not generate request dispatch. See [release evidence](decisions/v2.1-draft-evidence.md) for exact commands, results, and the separate mediator scanning limitation.

### Future candidates

Generated-to-`IMapper` registration, nested collection conversion, record/constructor mapping, broader scalar conversions, update/reverse domain writes, direct mediator dispatch, and runtime-configured policy evaluation remain future candidates. Any expansion needs separate semantic, security, compatibility, AOT, and performance evidence.

### Requirements for a future generated mediator execution path

A generated `Add...Registrations` helper only wires DI—it is not proof that sending a request bypasses runtime dispatch overhead. Closed-request execution generation must preserve scoped DI, behavior ordering, cancellation, exception contracts and short-circuit behavior; direct/runtime/generated modes must be compared under identical workloads. Any AOT claim requires a published **and actually executed** clean consumer.

See the [engineering blueprint](engineering-blueprint.md), [v2.1 one-release plan](plans/v2.1-generated-mapping.md), and [validation matrix](strategy/validation-matrix.md). Never use a proposed API from an ADR as if it already shipped.
## v2.1 executable mapping API reference

Install both `AstraFlow.Mapper` and `AstraFlow.Generators`. Declare a direct mapping explicitly:

```csharp
using AstraFlow.Mapper;

public static partial class CustomerMaps
{
    [AstraGenerateMapping]
    public static partial CustomerDto ToDto(Customer source);
}
```

The generator emits a typed method that constructs a new destination and assigns matching properties. A null source throws `ArgumentNullException`. The method does not call `IMapper`, register a rule, execute profiles, or apply runtime configuration. Unlike the runtime facade, it always constructs a destination instead of returning an assignable source or applying collection-before-rule precedence.

The supported v2.1 subset requires a top-level non-generic, non-file-local static partial class, a public or internal static partial method, non-nullable top-level non-generic classes without inheritance, and a non-record destination with an accessible parameterless constructor. A public constructor is usable from any consumer; an internal constructor is usable only when the destination is in the consuming compilation. Extension methods are supported. All destination instance data members must be public settable non-required properties, with exactly named public source getters and identical scalar types. Nullable reference values cannot flow to non-nullable properties. Nested objects, collections, fields, init-only properties, required properties and conversions are rejected with error `AFM001`. Duplicate source/destination pairs within the compilation are rejected. A sensitive name under the default `AstraFlow.Security` taxonomy is blocked; use explicit application code where authorized. Name classification is not proof that a mapping is safe, and runtime policies and authorization are not evaluated by the compiler.

For a member-specific error, `AFM001` points to the destination member when its source is part of the compilation, with the mapping method as a related location. If the destination comes from a referenced assembly, the diagnostic points to the mapping method instead. Declaration and construction errors also point to the mapping method.

The method has exactly one required parameter passed by value; optional, `params`, `scoped`, `ref`, `in`, and `out` parameters are rejected. Nullable value-type properties such as `int?` are rejected, including when both sides have the same nullable type. Nullable reference-type properties are supported when source-to-destination nullability is compatible.

For reference properties, the generator treats `[MaybeNull]` on a source property or getter return as potentially null, and `[DisallowNull]` on a destination property or setter value as non-nullable. Unsafe flows produce `AFM001` even when the declared property types alone would permit them.

This remains a draft release. Package and mapper-only AOT checks pass. The incremental edit experiment is recorded in the evidence report and shows end-to-end generator build overhead; it does not isolate generator cost. Broader API/compiler compatibility and mediator assembly-scanning AOT behavior remain limited as recorded there.
