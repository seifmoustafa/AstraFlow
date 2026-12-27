# Source-Generated Object Mapping

`AstraFlow.Generators` turns `static partial` methods marked with `[AstraGenerateMapping]` into direct, zero-reflection C# assignments during compilation. Property mismatches, missing constructors, and duplicate source-to-destination declarations surface immediately as compiler errors.

## Setup

Add `AstraFlow.Generators` alongside `AstraFlow.Mapper`:

```xml
<ItemGroup>
  <PackageReference Include="AstraFlow.Mapper" Version="2.6.0" />
  <PackageReference Include="AstraFlow.Generators" Version="2.6.0" PrivateAssets="all" />
</ItemGroup>
```

Declare a `static partial` mapping class and annotate mapping methods with `[AstraGenerateMapping]`:

```csharp
using AstraFlow.Mapper;

public sealed record AccountEntity(Guid Id, string Email, string Plan);
public sealed record AccountDto(Guid Id, string Email, string Plan);

public static partial class AccountMappings
{
    [AstraGenerateMapping]
    public static partial AccountDto ToDto(AccountEntity source);
}
```

At build time, `AstraFlowExecutableMapperGenerator` emits the implementation directly inside your assembly—calling `AccountMappings.ToDto(entity)` incurs zero boxing or reflection overhead.

## Supported Shapes & Type Conversions

The executable mapper generator supports:

- **Records and primary-constructor DTOs:** Matches constructor parameters and `init` / writable properties accurately.
- **Inherited entity & DTO properties:** Walks the inheritance hierarchy cleanly to map base properties alongside derived properties.
- **Nullable scalar values:** Supports `T` to `T?` and `T?` to `T?` for matching scalar types. Numeric widening and enum-to-string conversion require explicit code.
- **Collection properties:** Generates one level of element projections for supported collections. Map nested objects explicitly.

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

## Custom Converters with `[AstraValueConverter]`

When a property needs custom formatting or parsing—such as formatting a timestamp or encoding an identifier—attach `[AstraValueConverter]` to the destination property:

```csharp
using AstraFlow.Mapper;

public static class CurrencyFormatting
{
    public static string FormatCents(int cents) => $"${cents / 100m:F2}";
}

public sealed record InvoiceLine(string Sku, int DisplayAmount);

public sealed class InvoiceLineDto
{
    public string Sku { get; init; } = "";
    [AstraValueConverter(typeof(CurrencyFormatting), nameof(CurrencyFormatting.FormatCents))]
    public string DisplayAmount { get; init; } = "";
}
```

## Polymorphic Collections with `[AstraDerivedMapping]`

Map abstract or base element collections into concrete derived DTOs using `[AstraDerivedMapping]` on the destination collection property:

```csharp
using AstraFlow.Mapper;

public sealed class ActivityFeedDto
{
    [AstraDerivedMapping(typeof(PaymentEvent), typeof(PaymentEventDto))]
    [AstraDerivedMapping(typeof(RefundEvent), typeof(RefundEventDto))]
    public IReadOnlyList<FeedEventDto> Events { get; init; } = [];
}
```

## Compile-Time Constraints & Metadata

- Declare only one `[AstraGenerateMapping]` method per unique `(TSource, TDestination)` pair so generated dispatch stays unambiguous.
- If a shape requires DI-injected services or complex business rules, keep using `IDeclaredObjectMappingRule` or wrap a generated call inside an explicit rule class.
- `AstraFlowMapperMetadataGenerator` also emits compile-time metadata for registered mapping rules and projections to power diagnostics and CLI inspection.

## Related Guides

- Combine generated mappings with runtime DI rules in [Explicit Object Mapping](/docs/mapper).
- Enable compile-time handler registration via [Compile-Time Mediator Registration](/docs/generated-dispatch).
