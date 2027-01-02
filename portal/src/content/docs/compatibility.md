# Target Frameworks & Compatibility

## Planned messaging package IDs for 2.7.1

| 2.7.0 package ID | 2.7.1 replacement |
| --- | --- |
| `AstraFlow.Bus` | `AstraFlow.Messaging.Bus` |
| `AstraFlow.Transport` | `AstraFlow.Messaging.RabbitMQ` |
| `AstraFlow.Delivery` | `AstraFlow.Messaging.Delivery` |

For 2.7.0, keep the current IDs. When upgrading to 2.7.1, update package references and any central version pins together. Keep existing C# namespaces, including `using AstraFlow.Bus;` and `using AstraFlow.Transport;`. The assembly names are unchanged. Each old ID at 2.7.1 is a compatibility package that pulls in its replacement. Use one ID per component and align all AstraFlow versions before restoring.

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
| **Core & Testing** | `netstandard2.0`, `net8.0`, `net9.0`, `net10.0` | [`AstraFlow`](https://www.nuget.org/packages/AstraFlow/2.7.0), [`AstraFlow.Contracts`](https://www.nuget.org/packages/AstraFlow.Contracts/2.7.0), [`AstraFlow.Mediator`](https://www.nuget.org/packages/AstraFlow.Mediator/2.7.0), [`AstraFlow.Mapper`](https://www.nuget.org/packages/AstraFlow.Mapper/2.7.0), [`AstraFlow.Mapper.Conventions`](https://www.nuget.org/packages/AstraFlow.Mapper.Conventions/2.7.0), [`AstraFlow.Diagnostics`](https://www.nuget.org/packages/AstraFlow.Diagnostics/2.7.0), [`AstraFlow.Security`](https://www.nuget.org/packages/AstraFlow.Security/2.7.0), [`AstraFlow.Testing`](https://www.nuget.org/packages/AstraFlow.Testing/2.7.0), [`AstraFlow.Assertions`](https://www.nuget.org/packages/AstraFlow.Assertions/2.7.0) |
| **Messaging** | `net8.0`, `net9.0`, `net10.0` | [`AstraFlow.Messaging`](https://www.nuget.org/packages/AstraFlow.Messaging/2.7.0), [`AstraFlow.Bus`](https://www.nuget.org/packages/AstraFlow.Bus/2.7.0), [`AstraFlow.Transport`](https://www.nuget.org/packages/AstraFlow.Transport/2.7.0), [`AstraFlow.Delivery`](https://www.nuget.org/packages/AstraFlow.Delivery/2.7.0), [`AstraFlow.Workflows`](https://www.nuget.org/packages/AstraFlow.Workflows/2.7.0), [`AstraFlow.Scheduling`](https://www.nuget.org/packages/AstraFlow.Scheduling/2.7.0), [`AstraFlow.Outbox`](https://www.nuget.org/packages/AstraFlow.Outbox/2.7.0), [`AstraFlow.Messaging.Testing`](https://www.nuget.org/packages/AstraFlow.Messaging.Testing/2.7.0), [`AstraFlow.Messaging.Diagnostics`](https://www.nuget.org/packages/AstraFlow.Messaging.Diagnostics/2.7.0) |
| **Integrations & policies** | `net8.0`, `net9.0`, `net10.0` | [`AstraFlow.FluentValidation`](https://www.nuget.org/packages/AstraFlow.FluentValidation/2.7.0), [`AstraFlow.OpenTelemetry`](https://www.nuget.org/packages/AstraFlow.OpenTelemetry/2.7.0), [`AstraFlow.Features`](https://www.nuget.org/packages/AstraFlow.Features/2.7.0), [`AstraFlow.Assertions.Http`](https://www.nuget.org/packages/AstraFlow.Assertions.Http/2.7.0), [`AstraFlow.Authorization`](https://www.nuget.org/packages/AstraFlow.Authorization/2.7.0), [`AstraFlow.Caching`](https://www.nuget.org/packages/AstraFlow.Caching/2.7.0), [`AstraFlow.Resilience`](https://www.nuget.org/packages/AstraFlow.Resilience/2.7.0) |
| **Web & storage** | `net10.0` | [`AstraFlow.AspNetCore`](https://www.nuget.org/packages/AstraFlow.AspNetCore/2.7.0), [`AstraFlow.Testing.AspNetCore`](https://www.nuget.org/packages/AstraFlow.Testing.AspNetCore/2.7.0), [`AstraFlow.Mapper.EntityFrameworkCore`](https://www.nuget.org/packages/AstraFlow.Mapper.EntityFrameworkCore/2.7.0), [`AstraFlow.Outbox.EntityFrameworkCore`](https://www.nuget.org/packages/AstraFlow.Outbox.EntityFrameworkCore/2.7.0) |
| **CLI & templates** | .NET 10 tool and generated project | [`AstraFlow.Cli`](https://www.nuget.org/packages/AstraFlow.Cli/2.7.0), [`AstraFlow.Templates`](https://www.nuget.org/packages/AstraFlow.Templates/2.7.0) |
| **Roslyn Build-Time Tooling** | `netstandard2.0` | [`AstraFlow.Analyzers`](https://www.nuget.org/packages/AstraFlow.Analyzers/2.7.0), [`AstraFlow.Generators`](https://www.nuget.org/packages/AstraFlow.Generators/2.7.0) |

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
