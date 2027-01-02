# Package Selection Guide

## Planned messaging package IDs for 2.7.1

| 2.7.0 package ID | 2.7.1 replacement |
| --- | --- |
| `AstraFlow.Bus` | `AstraFlow.Messaging.Bus` |
| `AstraFlow.Transport` | `AstraFlow.Messaging.RabbitMQ` |
| `AstraFlow.Delivery` | `AstraFlow.Messaging.Delivery` |

For 2.7.0, keep the current IDs. When upgrading to 2.7.1, update package references and any central version pins together. Keep existing C# namespaces, including `using AstraFlow.Bus;` and `using AstraFlow.Transport;`. The assembly names are unchanged. Each old ID at 2.7.1 is a compatibility package that pulls in its replacement. Use one ID per component and align all AstraFlow versions before restoring.

Choose the smallest set of AstraFlow packages that covers your application boundaries. Core runtime modules avoid pulling in web frameworks, ORM providers, or test dependencies unless you opt into the matching integration package.

See the [framework matrix](/docs/compatibility) for all 33 packages in AstraFlow 2.7.0. For a first application, try [the orders API](/docs/getting-started) or [one in-memory message](/docs/messaging).

| Application target | Package choices |
| --- | --- |
| .NET Standard 2.0 | AstraFlow, Contracts, Mediator, Mapper, Mapper.Conventions, Diagnostics, Security, Testing and Assertions include .NET Standard 2.0 assemblies. |
| .NET 8 and 9 | These nine libraries plus the nine native messaging libraries, Assertions.Http, Authorization, Caching, Features, FluentValidation, OpenTelemetry and Resilience include matching assemblies. |
| .NET 10 | All 29 runtime libraries include .NET 10 assemblies, including AspNetCore, Testing.AspNetCore, Mapper.EntityFrameworkCore and Outbox.EntityFrameworkCore. |
| .NET 11 | NuGet selects compatible .NET 10 assemblies for the 29 libraries. The EF integrations use EF Core 10. |

The four other packages are developer tools. Analyzers and Generators run in the compiler. The CLI requires the .NET 10 runtime by default and the template creates a .NET 10 project. Package target availability is separate from [Microsoft runtime support](https://dotnet.microsoft.com/en-us/platform/support/policy).

## Optional packages in 2.7.0

| Need | Optional packages |
| --- | --- |
| [Build a feature](/docs/feature-kit) | `AstraFlow.Features`, `AstraFlow.Templates` |
| [Apply request policies](/docs/request-policies) | `AstraFlow.Authorization`, `AstraFlow.Caching`, `AstraFlow.Resilience` |
| [Map immutable commands and partial updates](/docs/mapping-upgrades) | `AstraFlow.Mapper`, `AstraFlow.Generators`, `AstraFlow.Mapper.Conventions` |
| [Test an API](/docs/http-testing) | `AstraFlow.Assertions.Http`, `AstraFlow.Testing.AspNetCore` |
| [Deliver messages](/docs/messaging) | `AstraFlow.Messaging`, `AstraFlow.Bus`, `AstraFlow.Transport`, `AstraFlow.Outbox.EntityFrameworkCore` |
| Bound retries and schedule work | `AstraFlow.Delivery`, `AstraFlow.Scheduling`, `AstraFlow.Outbox`, `AstraFlow.Workflows` |
| Observe consumers and test delivery | `AstraFlow.Messaging.Diagnostics`, `AstraFlow.Messaging.Testing` |

## Quick Selection Command

Pick modular packages explicitly or start with the convenience bundle:

```bash
# Core bundle (Contracts + Mediator + Mapper)
dotnet add package AstraFlow

# Or compose only the layers you need
dotnet add package AstraFlow.Contracts
dotnet add package AstraFlow.Mediator
dotnet add package AstraFlow.Mapper
```

## Core packages and integrations

| Package | Targets | Dependencies | When to Install |
| --- | --- | --- | --- |
| `AstraFlow` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `Contracts`, `Mediator`, `Mapper` | Quickest setup when your service uses both mediator dispatch and mapping |
| `AstraFlow.Contracts` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | Minimal (`Microsoft.Bcl.AsyncInterfaces` on `netstandard2.0`) | Domain or Application contract assemblies that define requests, notifications, and behaviors |
| `AstraFlow.Mediator` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `Contracts`, DI Abstractions, Logging, Options | Composition root and modules executing requests, streams, pipelines, and notifications |
| `AstraFlow.Mapper` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | DI Abstractions, Hosting Abstractions, Options | Explicit `IDeclaredObjectMappingRule`, `IProjection<,>`, startup validators, and `[AstraGenerateMapping]` |
| `AstraFlow.Mapper.Conventions` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `Mapper`, `Security`, DI/Hosting/Options | Opt-in profile conventions (`ConventionMappingProfile`) with strict unmapped/sensitive guards |
| `AstraFlow.Mapper.EntityFrameworkCore` | `net10.0` | `Mapper`, `Microsoft.EntityFrameworkCore.Relational` | Generating SQL and validating provider translation for `IProjection<,>` against `DbContext` |
| `AstraFlow.Diagnostics` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `Contracts`, `Mediator`, `Mapper`, `System.Text.Json` | Inspecting handler coverage, mapping catalogs, and projections as JSON or Markdown reports |
| `AstraFlow.Security` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | None | Zero-dependency sensitive field detection (`password`, `token`, `secret`) and `[redacted]` helpers |
| `AstraFlow.AspNetCore` | `net10.0` | `Contracts`, `Diagnostics`, `Mediator` | Minimal API `MapAstraFlowSend`/`MapAstraFlowCommand`, `ProblemDetails`, and diagnostics endpoints |
| `AstraFlow.FluentValidation` | `net8.0`, `net9.0`, `net10.0` | `Contracts`, `Mediator`, `FluentValidation` | Automatic validation pipeline behaviors for `IRequest` and `IRequest<TResponse>` |
| `AstraFlow.OpenTelemetry` | `net8.0`, `net9.0`, `net10.0` | `Contracts`, `Mapper`, `Mediator`, `Security` | `ActivitySource` spans, `Meter` histograms/counters, and redacted operation tagging |
| `AstraFlow.Analyzers` | `netstandard2.0` | Roslyn compiler package (`PrivateAssets="all"`) | Build-time static analysis for missing handlers, duplicate registrations, and risky projections |
| `AstraFlow.Generators` | `netstandard2.0` | Roslyn compiler package (`PrivateAssets="all"`) | Compile-time DI registration for mediator types and executable mapping implementations |
| `AstraFlow.Cli` | `net10.0` (.NET tool) | .NET 10 runtime | Local or CI inspection, validation, SARIF reporting, diffing, and architecture graph exports |
| `AstraFlow.Testing` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `Contracts`, `Diagnostics`, `Mediator`, `Mapper` | Test projects needing `FakeMediator`, pipeline/handler harnesses, and test assertions |
| `AstraFlow.Assertions` | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | None | Runner-neutral `.Should()` assertions with safe failure messages; 2.4.2 through 2.4.5 add common migration compatibility APIs |

## Analyzer and Generator Packaging (`PrivateAssets="all"`)

Compiler packages run during build and should not flow transitively into downstream library consumers:

```xml
<ItemGroup>
  <PackageReference Include="AstraFlow.Analyzers" Version="2.7.0" PrivateAssets="all" />
  <PackageReference Include="AstraFlow.Generators" Version="2.7.0" PrivateAssets="all" />
</ItemGroup>
```

## Choosing Mapping Approaches

AstraFlow offers three complementary mapping tiers:

1. **Compile-time generated (`AstraFlow.Generators` + `[AstraGenerateMapping]`):** Zero runtime reflection and instant compiler errors on unmapped fields. See [Source-Generated Mapping](/docs/generated-mapping).
2. **Explicit declared rules (`IDeclaredObjectMappingRule`):** Handwritten mapping logic with startup pair coverage checks. See [Explicit Object Mapping](/docs/mapper).
3. **Opt-in conventions (`AstraFlow.Mapper.Conventions`):** Explicit `CreateMap<TSource, TDestination>()` profiles with strict checks against sensitive members. See [Opt-In Convention Mapping](/docs/convention-mapping).

## Related Guides

- Understand solution layering in [Modular Architecture](/docs/architecture).
- Check project target alignment in [Target Frameworks & Compatibility](/docs/compatibility).
