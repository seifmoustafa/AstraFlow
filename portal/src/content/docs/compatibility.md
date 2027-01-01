# Target Frameworks & Compatibility

AstraFlow multi-targets modern .NET releases and `netstandard2.0` across its core packages so shared class libraries, background workers, and ASP.NET Core hosts can adopt the suite consistently.

## Framework Support Check

Verify compatibility across your solution projects before referencing host-specific adapters:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <!-- Core packages support netstandard2.0, net8.0, net9.0, and net10.0 -->
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

## Target Framework Matrix

**Using .NET 11?** Keep your application on `net11.0` and install AstraFlow 2.7.0 normally. NuGet selects the compatible `net10.0` assemblies for all 29 libraries. The EF integrations use EF Core 10. The CLI runs on .NET 10 by default. Try the [orders API](/docs/getting-started) or [in-memory messaging](/docs/messaging).

The table lists the targets shipped in each package. A shared .NET Standard 2.0 library can reference the nine core packages. Choose host integrations in the consuming application.

| Target Group | Supported TFMs | Packages |
| --- | --- | --- |
| **Core & Testing** | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | `AstraFlow`, `AstraFlow.Contracts`, `AstraFlow.Mediator`, `AstraFlow.Mapper`, `AstraFlow.Mapper.Conventions`, `AstraFlow.Diagnostics`, `AstraFlow.Security`, `AstraFlow.Testing`, `AstraFlow.Assertions` |
| **Messaging** | `net8.0`, `net9.0`, `net10.0` | `AstraFlow.Messaging`, `AstraFlow.Bus`, `AstraFlow.Transport`, `AstraFlow.Delivery`, `AstraFlow.Workflows`, `AstraFlow.Scheduling`, `AstraFlow.Outbox`, `AstraFlow.Messaging.Testing`, `AstraFlow.Messaging.Diagnostics` |
| **Integrations & policies** | `net8.0`, `net9.0`, `net10.0` | `AstraFlow.FluentValidation`, `AstraFlow.OpenTelemetry`, `AstraFlow.Features`, `AstraFlow.Assertions.Http`, `AstraFlow.Authorization`, `AstraFlow.Caching`, `AstraFlow.Resilience` |
| **Web & storage** | `net10.0` | `AstraFlow.AspNetCore`, `AstraFlow.Testing.AspNetCore`, `AstraFlow.Mapper.EntityFrameworkCore`, `AstraFlow.Outbox.EntityFrameworkCore` |
| **CLI & templates** | .NET 10 tool and generated project | `AstraFlow.Cli`, `AstraFlow.Templates` |
| **Roslyn Build-Time Tooling** | `netstandard2.0` | `AstraFlow.Analyzers`, `AstraFlow.Generators` |

## Version Support & NuGet Lifecycle

| Release Line | Status | NuGet.org Availability | Guidance |
| --- | --- | --- | --- |
| **2.x** (`2.0.0` – current) | Active & Supported | Published and maintained | Use for all new and existing `.NET` applications |
| **1.x** (`1.0.0` – `1.13.1`) | Deprecated Legacy | Marked deprecated on NuGet.org | Upgrade to the `2.x` line using the [Migration & Troubleshooting Guide](/docs/migration-and-troubleshooting) |

## C# Language & Nullable Support

- **Nullable reference types (`#nullable enable`):** Every public interface, option type, attribute, and extension method carries accurate nullable annotations (`IMapper.Map<TDestination>(object? source)`, `ISecureIdCodec.TryDecrypt(string? encryptedId)`).
- **`netstandard2.0` compatibility:** Shared polyfills such as `IsExternalInit` are included internally where needed so `netstandard2.0` consumers work cleanly with modern C# compilers.
- **Cancellation tokens everywhere:** `ISender`, `IStreamSender`, `IPublisher`, handlers, behaviors, pre/post processors, and exception handlers propagate `CancellationToken` consistently across async boundaries.

## Trimming, Startup Determinism, and AOT Readiness

- **Source-generated DI and mapping:** Pair `AstraFlow.Generators` (`AddAstraFlowGeneratedMediatorRegistrations()` and `[AstraGenerateMapping]`) to replace assembly scanning and runtime reflection for known handler and DTO types.
- **Explicit mapping catalogs:** `IDeclaredObjectMappingRule` and `IProjection<,>` avoid runtime dynamic proxy generation and expose deterministic metadata at compile time and startup.
- **Safe `netstandard2.0` analyzer hosting:** Because `AstraFlow.Analyzers` and `AstraFlow.Generators` target `netstandard2.0`, they load inside both Visual Studio / IDE design-time builds and modern .NET SDK builds.

## Related Guides

- Choose the right module footprint in [Package Selection Guide](/docs/package-selection).
- Enable compile-time registration in [Compile-Time Mediator Registration](/docs/generated-dispatch).
- Enable zero-reflection DTO mapping in [Source-Generated Object Mapping](/docs/generated-mapping).
