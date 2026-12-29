# Comparison source register

[Research ledger](research-ledger.md) · Checked 2026-12-28 UTC · Research only

The registry snapshot identifies candidates for reproduction. It does not authorize a dependency or a license choice. Upstream guides often track different releases. Reproduce a behavior against a pinned package before treating it as a compatibility or performance result. The audit inspected documentation and metadata. It did not install or benchmark these competitors.

## NuGet

Read the [registration index](https://learn.microsoft.com/en-us/nuget/api/registration-base-url-resource) at `https://api.nuget.org/v3/registration5-gz-semver2/{lowercase-id}/index.json`, following page links where necessary. Select the highest listed stable version published by the check date. Capture the catalog entry's UTC publish day, declared license and dependency groups. See linked package pages for version details. A dependency group describes dependency selection only. Inspect assets and test actual SDK, runtime and compiler combinations separately. A dash means no group reported.

| Package version | Published | Terms | Dependency groups |
| --- | --- | --- | --- |
| [MediatR 15.0.0](https://www.nuget.org/packages/MediatR/15.0.0) | 2026-11-12 | [Vendor](https://www.nuget.org/packages/MediatR/15.0.0/license) | net10.0, net11.0, net462, netstandard2.0 |
| [Mediator.SourceGenerator 3.0.2](https://www.nuget.org/packages/Mediator.SourceGenerator/3.0.2) | 2026-03-23 | [MIT](https://www.nuget.org/packages/Mediator.SourceGenerator/3.0.2/license) | netstandard2.0 |
| [Immediate.Handlers 4.4.0](https://www.nuget.org/packages/Immediate.Handlers/4.4.0) | 2026-11-21 | [MIT](https://www.nuget.org/packages/Immediate.Handlers/4.4.0/license) | net8.0, net10.0, net11.0 |
| [WolverineFx 7.4.3](https://www.nuget.org/packages/WolverineFx/7.4.3) | 2026-12-24 | [MIT](https://www.nuget.org/packages/WolverineFx/7.4.3/license) | net10.0, net11.0 |
| [Riok.Mapperly 4.3.1](https://www.nuget.org/packages/Riok.Mapperly/4.3.1) | 2025-12-22 | [Apache-2.0](https://www.nuget.org/packages/Riok.Mapperly/4.3.1/license) | netstandard2.0 |
| [Mapster 10.0.16](https://www.nuget.org/packages/Mapster/10.0.16) | 2026-12-22 | [MIT](https://www.nuget.org/packages/Mapster/10.0.16/license) | net8.0, net9.0, net10.0, netstandard2.0 |
| [AutoMapper 17.0.0](https://www.nuget.org/packages/AutoMapper/17.0.0) | 2026-11-12 | [Vendor](https://www.nuget.org/packages/AutoMapper/17.0.0/license) | net10.0, net11.0, net471, netstandard2.0 |
| [MassTransit 9.3.1](https://www.nuget.org/packages/MassTransit/9.3.1) | 2026-12-16 | [Massient](https://massient.com/license) | net10.0, net11.0, net472, netstandard2.0 |
| [NServiceBus 10.2.11](https://www.nuget.org/packages/NServiceBus/10.2.11) | 2026-12-09 | [Vendor](https://www.nuget.org/packages/NServiceBus/10.2.11/license) | net10.0 |
| [Rebus 8.11.0](https://www.nuget.org/packages/Rebus/8.11.0) | 2026-11-26 | [MIT](https://www.nuget.org/packages/Rebus/8.11.0/license) | net8.0, net10.0, net11.0, netstandard2.0 |
| [DotNetCore.CAP 10.1.1](https://www.nuget.org/packages/DotNetCore.CAP/10.1.1) | 2026-12-20 | [MIT](https://www.nuget.org/packages/DotNetCore.CAP/10.1.1/license) | net8.0, net9.0, net10.0 |
| [Paramore.Brighter 10.8.2](https://www.nuget.org/packages/Paramore.Brighter/10.8.2) | 2026-11-23 | [MIT](https://www.nuget.org/packages/Paramore.Brighter/10.8.2/license) | net8.0, net9.0, net10.0, netstandard2.0 |
| [Dapr.Client 1.19.1](https://www.nuget.org/packages/Dapr.Client/1.19.1) | 2026-11-10 | [Apache-2.0](https://www.nuget.org/packages/Dapr.Client/1.19.1/license) | net8.0, net9.0, net10.0 |
| [Microsoft.Orleans.Server 10.4.2](https://www.nuget.org/packages/Microsoft.Orleans.Server/10.4.2) | 2026-10-30 | [MIT](https://www.nuget.org/packages/Microsoft.Orleans.Server/10.4.2/license) | net8.0, net10.0 |
| [Ardalis.CleanArchitecture.Template 12.0.1](https://www.nuget.org/packages/Ardalis.CleanArchitecture.Template/12.0.1) | 2026-11-13 | [MIT](https://www.nuget.org/packages/Ardalis.CleanArchitecture.Template/12.0.1/license) | — |
| [Clean.Architecture.Solution.Template 11.0.0](https://www.nuget.org/packages/Clean.Architecture.Solution.Template/11.0.0) | 2026-11-17 | [MIT](https://www.nuget.org/packages/Clean.Architecture.Solution.Template/11.0.0/license) | — |
| [FastEndpoints 9.0.0](https://www.nuget.org/packages/FastEndpoints/9.0.0) | 2026-11-11 | [MIT](https://www.nuget.org/packages/FastEndpoints/9.0.0/license) | net10.0, net11.0 |
| [Volo.Abp.Core 11.0.1](https://www.nuget.org/packages/Volo.Abp.Core/11.0.1) | 2026-12-02 | [LGPL-3.0-only](https://www.nuget.org/packages/Volo.Abp.Core/11.0.1/license) | net8.0, net9.0, net10.0, net11.0, netstandard2.0, netstandard2.1 |
| [FluentValidation 12.2.0](https://www.nuget.org/packages/FluentValidation/12.2.0) | 2026-10-10 | [Apache-2.0](https://www.nuget.org/packages/FluentValidation/12.2.0/license) | net8.0 |
| [Polly 8.9.1](https://www.nuget.org/packages/Polly/8.9.1) | 2026-11-07 | [BSD-3-Clause](https://www.nuget.org/packages/Polly/8.9.1/license) | net6.0, net8.0, net10.0, net462, net472, netstandard2.0 |
| [Microsoft.Extensions.Validation 11.0.1](https://www.nuget.org/packages/Microsoft.Extensions.Validation/11.0.1) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.Extensions.Validation/11.0.1/license) | net11.0 |
| [Microsoft.AspNetCore.OpenApi 11.0.1](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi/11.0.1) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi/11.0.1/license) | net11.0 |
| [Microsoft.EntityFrameworkCore 11.0.1](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/11.0.1) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/11.0.1/license) | net11.0 |
| [Microsoft.Extensions.Caching.Hybrid 11.1.0](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Hybrid/11.1.0) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Hybrid/11.1.0/license) | net8.0, net9.0, net10.0, net11.0, net462, netstandard2.0, netstandard2.1 |
| [ZiggyCreatures.FusionCache 2.10.0](https://www.nuget.org/packages/ZiggyCreatures.FusionCache/2.10.0) | 2026-11-20 | [MIT](https://www.nuget.org/packages/ZiggyCreatures.FusionCache/2.10.0/license) | net8.0, net9.0, net10.0, netstandard2.0 |
| [Hangfire.Core 1.8.25](https://www.nuget.org/packages/Hangfire.Core/1.8.25) | 2026-08-28 | [Multi-license](https://www.nuget.org/packages/Hangfire.Core/1.8.25/license) | net451, net46, netstandard1.3, netstandard2.0 |
| [Quartz 4.10.1](https://www.nuget.org/packages/Quartz/4.10.1) | 2026-12-23 | [Apache-2.0](https://www.nuget.org/packages/Quartz/4.10.1/license) | net10.0, net11.0 |
| [Aspire.Hosting 17.0.2](https://www.nuget.org/packages/Aspire.Hosting/17.0.2) | 2026-12-16 | [MIT](https://www.nuget.org/packages/Aspire.Hosting/17.0.2/license) | net10.0 |
| [OpenTelemetry 1.22.0](https://www.nuget.org/packages/OpenTelemetry/1.22.0) | 2026-12-14 | [Apache-2.0](https://www.nuget.org/packages/OpenTelemetry/1.22.0/license) | net10.0, net11.0, net462, netstandard2.0, netstandard2.1 |
| [Microsoft.CodeAnalysis.NetAnalyzers 11.0.101](https://www.nuget.org/packages/Microsoft.CodeAnalysis.NetAnalyzers/11.0.101) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.CodeAnalysis.NetAnalyzers/11.0.101/license) | — |
| [Microsoft.SourceLink.GitHub 11.0.101](https://www.nuget.org/packages/Microsoft.SourceLink.GitHub/11.0.101) | 2026-12-08 | [MIT](https://www.nuget.org/packages/Microsoft.SourceLink.GitHub/11.0.101/license) | net10.0, net472 |
| [NuGet.Protocol 8.0.1](https://www.nuget.org/packages/NuGet.Protocol/8.0.1) | 2026-12-08 | [Apache-2.0](https://www.nuget.org/packages/NuGet.Protocol/8.0.1/license) | net10.0, net472 |
| [ModelContextProtocol 2.5.0](https://www.nuget.org/packages/ModelContextProtocol/2.5.0) | 2026-12-18 | [Apache-2.0](https://www.nuget.org/packages/ModelContextProtocol/2.5.0/license) | net10.0, net11.0, netstandard2.0 |
| [KurrentDB.Client 1.6.1](https://www.nuget.org/packages/KurrentDB.Client/1.6.1) | 2026-10-27 | [Apache-2.0](https://www.nuget.org/packages/KurrentDB.Client/1.6.1/license) | net8.0, net9.0, net10.0, net48 |

The messaging comparison uses [MassTransit 8.5.13](https://www.nuget.org/packages/MassTransit/8.5.13/license) under Apache-2.0. The 9.x entry above is a separate vendor release. Keep both outside the AstraFlow dependency graph. See the [source audit](../evidence/native-dependencies.md). The linked MediatR, AutoMapper, NServiceBus and Hangfire terms require a version-specific eligibility and distribution review. The license of an SDK, template, or client does not establish rights to a service, generated dependencies, commercial extensions or server.

## External tooling

The npm entries record stable tag metadata at check time. Recheck exact versions, engines and transitive dependencies before any pilot. In particular Orval declares Node 22.19 or later. These tools stay outside the application runtime.

| npm package metadata | Version | License |
| --- | --- | --- |
| [@temporalio/workflow](https://registry.npmjs.org/@temporalio/workflow/1.28.0) | 1.28.0 | MIT |
| [inngest](https://registry.npmjs.org/inngest/4.28.1) | 4.28.1 | Apache-2.0 |
| [@nestjs/cqrs](https://registry.npmjs.org/@nestjs/cqrs/12.2.0) | 12.2.0 | MIT |
| [@nestjs/cli](https://registry.npmjs.org/@nestjs/cli/12.1.0) | 12.1.0 | MIT |
| [@nestjs/common](https://registry.npmjs.org/@nestjs/common/12.7.6) | 12.7.6 | MIT |
| [@trpc/server](https://registry.npmjs.org/@trpc/server/11.37.2) | 11.37.2 | MIT |
| [orval](https://registry.npmjs.org/orval/8.57.0) | 8.57.0 | MIT |
| [nx](https://registry.npmjs.org/nx/24.2.1) | 24.2.1 | MIT |
| [turbo](https://registry.npmjs.org/turbo/2.11.17) | 2.11.17 | MIT |
| [prisma](https://registry.npmjs.org/prisma/8.0.1) | 8.0.1 | Apache-2.0 |
| [zod](https://registry.npmjs.org/zod/4.6.7) | 4.6.7 | MIT |

[Spring Modulith core 2.2.0](https://repo.maven.apache.org/maven2/org/springframework/modulith/spring-modulith-core/2.2.0/spring-modulith-core-2.2.0.pom) declares Apache-2.0. The [modular monolith example](https://github.com/kgrzybek/modular-monolith-with-ddd) declares MIT and the [OpenAPI specification repository](https://github.com/OAI/OpenAPI-Specification) declares Apache-2.0. These are design references. No source was imported.
