# AstraFlow Research Ledger — Hypotheses, Not Feature Promises

**Status: Open research register.** Updated when experiments produce new evidence; replace hypotheses only with source links/measurements. A candidate does not enter release scope automatically.

| ID | Research question | Baseline / source to inspect | Evidence to collect | Promote/stop rule |
| --- | --- | --- | --- | --- |
| RES-01 | Can generated typed mapping improve runtime and AOT ergonomics? | Current mapper/generators, manual mapping, Mapster/Mapperly | Correctness, snapshots, build/runtime/AOT metrics | Promote narrow supported subset; stop if complexity dominates |
| RES-02 | Does generated mediator dispatch materially help? | Current cached dispatcher, direct call, generated mediators | Profiling, equal-pipeline performance, DI scope/AOT | Prefer optimizing current runtime if benefit small |
| RES-03 | Does a versioned flow manifest improve PR reviews? | Existing CLI report/diff/graph | Real consumer diff, false positives and cognitive load | Advance only if useful and accurate |
| RES-04 | Which mapping features save the most developer time? | Read DTO, record, nested, projection migration samples | Task completion time and errors | Prioritize verified friction, not competitor parity checklist |
| RES-05 | Which optional integration should ship first? | Two independent consumer scenarios per candidate | Boilerplate removed, failure complexity, maintenance cost | Admit only with owner and clear ROI |
| RES-06 | Is Better Auth-style DX compelling for .NET? | Better Auth UX, ASP.NET Identity/OpenIddict | Standards/maintenance threat model and adopter interviews | Separate product or defer |
| RES-07 | What should the support matrix be? | TFM/SDK assets, Microsoft support policies | Clean consumer and upgrade verification | Explicit support tiers in docs |
| RES-08 | Can sensitive-name heuristics cause false assurance? | Shared `AstraFlow.Security` and conventions | False negatives/positives and threat scenarios | Improve explicit policies; never claim automatic security |
| RES-09 | Which current licenses create adoption friction? | NuGet, vendor license pages, package changelogs | Date-stamped license eligibility and migration constraints | No clone purely because pricing changed |
| RES-10 | What stops external adoption? | Community feedback, issue discussions, real pilots | Onboarding minutes, docs problems, missing cases | Fix onboarding/quality before feature expansion |

## Research record format

Each study records **hypothesis, exact source SHA/package version, assumptions, representative workload, method, reproducibility instructions, findings (including unfavorable), risks, decision and revisit trigger**. Mark facts from source code separately from reasoning and market estimates.

## Prioritization scoring (qualitative, not arbitrary precision)

Score User Value (high/medium/low), Evidence Quality, Delivery Cost, Security/Operations Burden, Compatibility Risk and Differentiation. Default to the smallest experiment that could reject the hypothesis. Two low-evidence high-risk candidates do not become a single enormous roadmap milestone.

## Existing evidence boundaries

The source includes generated mediator registration, mapper metadata and executable mapping for supported partial methods. Closed generated mediator dispatch remains a separate [research decision](../adr/0002-generated-mediator.md). Benchmark infrastructure alone cannot establish a performance lead. Name classification alone cannot establish confidentiality.

See [North Star](north-star.md), [Portfolio](ecosystem-portfolio.md), [Decision log](decision-log.md).

## Comparison decisions for the 2.7 candidate

Checked **2026-12-28 UTC** against AstraFlow source at [ded110d](https://github.com/seifmoustafa/AstraFlow/tree/ded110d). These recommendations are research. The [version and license register](comparison-sources.md) supplies the package, license and dependency constraints for each row. The upstream links establish capabilities. Gaps, costs, developer pain and value are hypotheses until tested. No comparative timing or independent adoption study ran in this audit.

**Adopt** means use a practice in existing code or tests. **Integrate** means demonstrate composition with an optional host tool. **Experiment** requires a bounded comparison. **Defer** needs new evidence. **Reject** rules out a particular approach. Low cost means a test or guide, medium means a tool or cross-package experiment, high means a new runtime or sustained operational ownership. No decision here authorizes a new package. Each row inherits the local baseline immediately above it.

### Dispatch and mapping

The [mediator](../../src/AstraFlow.Mediator/AstraFlowMediator.cs) caches send and stream delegates. [Registration generation](../../src/AstraFlow.Generators/AstraFlowMediatorRegistrationGenerator.cs) and [mapper metadata](../../src/AstraFlow.Generators/AstraFlowMapperMetadataGenerator.cs) depend on the compilation. [Executable mapping](../../src/AstraFlow.Generators/AstraFlowExecutableMapperGenerator.cs) already filters attributed methods and combines candidates with compilation data. The [object mapper](../../src/AstraFlow.Mapper/AstraFlowObjectMapper.cs) checks identity before evaluating ordered rules. [Mapping upgrades](../mapping-upgrades.md) include explicit update and collection behavior.

| Upstream capability | Pain and gap | Cost, risk and conservative alternative | Verdict and revisit test |
| --- | --- | --- | --- |
| [MediatR](https://www.nuget.org/packages/MediatR/15.0.0) registers handlers and pipeline behaviors | Migrating a handler can silently reorder validation | Low. Match behavior traces in separate apps to avoid mixed registrations and vendor dependencies | **Adopt** migration fixtures. Require matching nested exceptions, cancellation and stream disposal before recommending a port |
| [Mediator](https://github.com/martinothamar/Mediator) generates registration and dispatch | Cached calls still need cold-start evidence | High. Generated lifetime mismatches can retain scopes. Keep runtime dispatch and profile cold and warm calls | **Experiment** only with a closed request pair. Require scope identity, identical behavior order, publish-and-run AOT and favorable build plus runtime costs |
| [Immediate.Handlers](https://immediateplatform.dev/docs/Immediate.Handlers/introduction) enforces handler shapes at generation time | Invalid signatures force trial builds | Medium. Compiler hosts vary. Start with source-located analyzer feedback | **Experiment** if invalid shapes recur. Reject diagnostics that flag valid overloads or regress editor edits |
| [Wolverine](https://github.com/JasperFx/wolverine/blob/main/docs/tutorials/mediator.md) separates mediator-only mode from [durability](https://github.com/JasperFx/wolverine/blob/main/docs/guide/durability/index.md) | Users need to know if a send crossed a durable boundary | Low. Keep local dispatch independent of broker configuration. Label boundaries in a sample | **Adopt** explicit boundary labels. Require a broker-free app and a crash test for any persistent claim |
| [Mapperly](https://mapperly.riok.app/docs/configuration/existing-target/) supports existing targets, [constructors](https://mapperly.riok.app/docs/configuration/ctor-mappings/) and [projections](https://mapperly.riok.app/docs/configuration/queryable-projections/) | A DTO edit may silently change assignments | Medium. Expression trees restrict translation. Start with member coverage snapshots | **Experiment** with drift reports. Compare immutable records, init-only members, missing members and real provider SQL |
| [Mapster](https://github.com/MapsterMapper/Mapster) offers adaptation and [constructor configuration](https://github.com/MapsterMapper/Mapster/wiki/Constructor-mapping) | Runtime and generated maps can select different constructors | Medium. Avoid caching scoped rule results. Compare manual and explicit maps first | **Experiment** only after null, duplicate-key and scoped-rule parity. Include collection allocation per element |
| [AutoMapper](https://docs.automapper.io/en/stable/Lists-and-arrays.html) documents existing collection clearing and [query projection](https://docs.automapper.io/en/stable/Queryable-Extensions.html) | Replacement can delete tracked children | Low. Document keyed synchronization instead of emulating clearing by default | **Adopt** migration cases covering omitted children, duplicate keys and EF tracked state. Reopen defaults only by compatibility review |

### Delivery and recovery

[Broker probes](../../examples/Messaging/BrokerChecks.cs), [checkout](../../examples/NativeCheckout/Program.cs) and the [failure matrix](../evidence/native-messaging.md) establish the tested boundary for typed RabbitMQ, scoped retry, quarantine, scheduling, leases and correlated state. A database commit, a broker confirmation and completion of an external effect are different observations.

| Upstream capability | Pain and gap | Cost, risk and conservative alternative | Verdict and revisit test |
| --- | --- | --- | --- |
| [MassTransit](https://masstransit.massient.com/concepts/outbox) describes transactional outboxes and a [test harness](https://masstransit.massient.com/guides/unit-testing) | A harness assertion can precede durable receipt | Medium. Preserve the native real-broker suite. Never import the upstream runtime | **Adopt** separate acceptance and effect assertions. Require crash after commit, delivery replay and verified stored state |
| [NServiceBus](https://docs.particular.net/nservicebus/outbox/) deduplicates by message identity during outbox processing | Ambiguous acknowledgements produce duplicate work | Medium. Prefer receipts in the business transaction. Time-limited storage allows late duplicates | **Adopt** retention tests. Replay inside and after expiry and document external idempotency |
| [Rebus](https://github.com/rebus-org/Rebus/wiki/Automatic-retries-and-error-handling) routes exhausted failures to an error queue | Reprocessing a poison item can restart an endless retry cycle | Low. Provide an operator procedure before adding admin APIs | **Adopt** a redrive drill when corrected and uncorrected failures preserve identity and stay bounded |
| [CAP](https://cap.dotnetcore.xyz/user-guide/en/cap/messaging/) retries stored messages and coordinates workers | Concurrent relays can starve healthy records | Medium. Keep provider leases. Measure a poisoned head item alongside a healthy tail | **Experiment** with two workers. Require bounded progress after lease loss before adding concurrency |
| [Brighter](https://brightercommand.gitbook.io/paramore-brighter-documentation/brighter-configuration/brighterbasicconfiguration) configures an outbox alongside messaging | Operators can confuse persistence with immediate publication | Low. Show the existing relay explicitly in checkout | **Adopt** separate enqueue and dispatch assertions. Revisit defaults after a rollback and restart exercise |
| [Dapr](https://docs.dapr.io/developing-applications/building-blocks/pubsub/pubsub-overview/) abstracts pub/sub with at-least-once delivery | Sidecar adopters need portable metadata and retry ownership | High. Use host publishers to avoid a second recovery stack | **Defer** until two deployments can test sidecar loss, duplicate IDs and header preservation |
| [Orleans](https://learn.microsoft.com/en-us/dotnet/orleans/grains/timers-and-reminders) distinguishes grain timers and reminders | A scheduled message cannot imply actor activation semantics | High. Keep one-shot due work and explicit polling | **Reject** embedding an actor runtime. Revisit a recipe for an existing silo with recovery tests |
| [KurrentDB](https://docs.kurrent.io/clients/dotnet/v1.0/reading-events) reads persisted event streams | Workflow snapshots cannot reconstruct arbitrary business history | High. Retain a host-owned journal. Client licensing does not cover the server | **Defer** an event-store adapter until a consumer demonstrates checkpoint and rebuild needs |
| [Temporal](https://docs.temporal.io/develop/typescript/workflows/versioning) versions workflow workers | Deploying new transition code can strand old state | High. Store an application state version and test old snapshots | **Reject** inferring deterministic replay from receipts. Reopen engine design only with versioned replay history and an operations owner |
| [Inngest](https://www.inngest.com/docs/learn/how-functions-are-executed) persists step results for resumption | Repeating side effects after a crash can charge twice | High. Use host idempotency and receipts. Avoid coupling execution to a hosted service | **Defer** a step engine until a multistep pilot proves recovery beyond the current store |

### Application design and code generation

[Feature creation and restoration](../feature-kit.md), [CLI inspection and diffs](../cli.md), [analyzers](../analyzers.md) and [HTTP testing](../http-testing.md) already support editable adoption. The gap is safer evolution of existing code and trustworthy explanations.

| Upstream capability | Pain and gap | Cost, risk and conservative alternative | Verdict and revisit test |
| --- | --- | --- | --- |
| [Ardalis Clean Architecture](https://cleanarchitecture.ardalis.com/templates/clean-architecture/) scaffolds domain and use-case boundaries | Starting a complete solution is heavy for one endpoint | Low. Show the existing slice inside a layered app | **Adopt** a brownfield example. Measure files touched and time to green tests before adding a preset |
| [Jason Taylor Clean Architecture](https://github.com/jasontaylordev/CleanArchitecture) offers selectable stacks and use cases | Teams need predictable conventions without forced dependencies | Medium. Compose existing presets externally. Avoid a combinatorial template matrix | **Experiment** with two supported combinations if both can rebuild after user edits |
| [FastEndpoints](https://fast-endpoints.com/docs/get-started) co-locates typed requests, responses and endpoint handling | Switching files to understand one route slows review | Low. Keep native endpoint binding and generated editable files | **Adopt** one-feature navigation in a sample. Compare route discovery and invalid HTTP inputs before introducing abstractions |
| [ABP](https://abp.io/docs/latest/framework/architecture/modularity/basics) organizes runtime modules | Composition roots obscure service ownership | High. Keep registrations explicit. Treat commercial modules separately from core LGPL terms | **Reject** a platform dependency. Revisit a host guide if two teams cannot isolate registrations |
| [Modular monolith with DDD](https://github.com/kgrzybek/modular-monolith-with-ddd) separates module requests from integration | Cross-module shortcuts evade code review | Medium. Demonstrate boundaries with two projects and explicit contracts | **Experiment** with an illegal reference fixture before extracting any module package |
| [Spring Modulith](https://docs.spring.io/spring-modulith/reference/verification.html) verifies cycles and allowed dependencies | Token matches can misidentify a dependency | Medium. Use resolved project or symbol edges. Label unknown edges explicitly | **Experiment** in 2.8. Require exact locations for cycles, alias handling and a negative case for conditional compilation |
| [NestJS CQRS](https://raw.githubusercontent.com/nestjs/docs.nestjs.com/master/content/recipes/cqrs.md), [guards](https://raw.githubusercontent.com/nestjs/docs.nestjs.com/master/content/guards.md) and [resource schematics](https://github.com/nestjs/schematics/blob/master/src/lib/resource/resource.factory.ts) connect route and command conventions | Generated endpoints can omit expected checks | Low. Demonstrate the existing API and validator with authorization tests | **Adopt** a denied-request fixture. Verify no handler call and no cache or replay leak |
| [Nx](https://nx.dev/docs/features/generate-code) uses workspace generators | Regenerating edited files can destroy work | Medium. Keep preview and missing-file restore. Avoid a plugin host | **Experiment** with a three-way preview only after deterministic no-op, conflict, path and symlink tests |
| [Turborepo](https://turborepo.com/docs/core-concepts/remote-caching) shares build artifacts | Cached output may mask generator invalidation errors | High. Use clean and incremental local builds before sharing caches | **Defer** until cache provenance, confidentiality and stale-input tests are defined |
| [Prisma](https://www.prisma.io/docs/orm/prisma-client/setup-and-configuration/generating-prisma-client) generates clients from a schema | Generation can drift from checked-in inputs | Low. Include a contract fingerprint in proposed comparison reports | **Adopt** stale-output tests. Require a predictable diff after one schema edit |
| [Roslyn generator guidance](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md) and [SDK analyzers](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview) separate compiler work and diagnostics | Whole-compilation input may rerun unrelated work | Medium. Measure tracked steps before changing pipelines | **Experiment** with equatable models. Require identical outputs, fewer invalidations and supported compiler hosts without CS9057 |

### Host services and operational evidence

[Request policies](../request-policies.md), [testing](../testing.md), [telemetry](../observability.md) and [release verification](../release-checklist.md) provide integration points. Keep database, cache, transport, credentials and export configuration with the host.

| Upstream capability | Pain and gap | Cost, risk and conservative alternative | Verdict and revisit test |
| --- | --- | --- | --- |
| [FluentValidation](https://docs.fluentvalidation.net/en/latest/async.html) supports asynchronous rules | A synchronous validation stage may reject async rules | Low. Keep the optional adapter and call through the async path | **Integrate** cancellation tests. Require one invocation and no downstream work on failure |
| [ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-10.0) validates Minimal API inputs | HTTP and mediator checks can report errors twice | Low. Split transport shape and business validation in one recipe | **Adopt** explicit ownership. Test the same invalid input through HTTP and direct send |
| [Polly](https://www.pollydocs.org/strategies/index.html) composes hedging, timeouts and retries | Multiplying retry layers may repeat writes | Medium. Use one host policy and disable overlapping retries | **Integrate** a single-owner example if total attempts and cancellation remain bounded |
| [EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions) describes transactions and savepoints | Provider rollback can differ from in-memory tests | Medium. Use existing provider fixtures and real transactions | **Adopt** rollback assertions per provider. Hold wider support on failed rollback or leaked writes |
| [HybridCache](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0) coalesces concurrent fills | Cache misses can overload handlers | Medium. Use a host cache with explicit partition keys | **Integrate** when same-key contention and two-tenant isolation are verified under cancellation |
| [FusionCache](https://github.com/ZiggyCreatures/FusionCache) offers stale fallback and a backplane | Stale results may outlive authorization | Medium. Prefer expiration without fallback for protected data | **Defer** stale responses until revocation, outage and partition tests pass |
| [Hangfire](https://docs.hangfire.io/en/latest/background-methods/performing-recurrent-tasks.html) registers recurring jobs | Deployments can enqueue twice | Medium. Let a single external scheduler poll due work | **Integrate** through a host recipe after duplicate triggers and storage terms are checked |
| [Quartz.NET](https://www.quartz-scheduler.net/docs/4.x/) provides cron scheduling | Clock changes complicate recurring work | High. Delegate calendars to the installed scheduler | **Defer** built-in cron. Revisit a recipe with DST, missed fires and restart tests |
| [OpenTelemetry](https://opentelemetry.io/docs/languages/dotnet/instrumentation/) instruments .NET services. [Aspire](https://aspire.dev/dashboard/overview/) visualizes traces | Operators cannot easily join static plans and actual calls | Low. Use existing exporters, bounded operation names and a local dashboard | **Integrate** a sample. Inspect retries and stream termination with zero raw values and bounded cardinality |
| [SourceLink](https://github.com/dotnet/sourcelink) associates sources with builds. [NuGet registration](https://learn.microsoft.com/en-us/nuget/api/registration-base-url-resource) records catalog metadata | A merge or tag can be mistaken for availability | Low. Check source commit and actual consumer restore separately | **Adopt** package-by-package verification. Flag a missing version, stale binary or dependency downgrade such as NU1605 |

### Clients and agents

AstraFlow's [CLI](../cli.md) and [runtime diagnostics](../diagnostics.md) can supply evidence. Their outputs do not establish a cross-language type guarantee or permission to execute a repository.

| Upstream capability | Pain and gap | Cost, risk and conservative alternative | Verdict and revisit test |
| --- | --- | --- | --- |
| [tRPC](https://trpc.io/docs) shares TypeScript inference | C# and TypeScript do not share the same compiler | High. Use a standard contract document | **Reject** a proprietary RPC protocol. Reopen only for a reproducible gap in standard schemas |
| [OpenAPI 3.1.1](https://spec.openapis.org/oas/v3.1.1.html) and [ASP.NET Core OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview?view=aspnetcore-10.0) describe HTTP operations | Endpoint tests may miss schema drift | Low. Export the host document in a sample | **Experiment** with required, nullable, enum and error response diffs. Require pinned tooling and reproducible documents |
| [Orval](https://orval.dev/docs) generates TypeScript clients | DTO changes break frontend builds | Medium. Generate outside core with a pinned Node toolchain | **Defer** to an opt-in pilot when an independent client compiles and handles error responses. Validate Flutter separately |
| [Zod](https://zod.dev/basics) validates data at runtime | Static client types cannot check untrusted responses | Low. Keep runtime validation at the receiving application | **Experiment** only if invalid payload fixtures show value beyond generated schema checks |
| [MCP C# SDK](https://csharp.sdk.modelcontextprotocol.io/) and [tool specification](https://modelcontextprotocol.io/specification/2025-06-18/server/tools) expose tool contracts | Agents may mistake incomplete findings for verified execution | High. Read a redacted local report first | **Defer** until provenance, consent, path restrictions and hostile-input tests rule out writes, process launch and secret disclosure |

### Independent signals and stop rules

Three reports inform test design. They establish individual failure scenarios, with no prevalence estimate or inference that current upstream releases still exhibit them.

- [Mediator issue 139](https://github.com/martinothamar/Mediator/issues/139) describes different generated and configured lifetimes. Compare two simultaneous scopes and count disposal on exceptions.
- [Mapperly issue 665](https://github.com/riok/mapperly/issues/665) distinguishes append, replacement and keyed updates. Include duplicate and missing keys and compare tracked children after save.
- [MassTransit issue 6231](https://github.com/masstransit/masstransit/issues/6231) describes a poison outbox record blocking progress. Schedule one healthy successor and measure whether it drains under bounded retries.

Prioritize recovery evidence and editable adoption first. For RES-10, compare a new API, an existing module, a broker worker and a DTO-heavy service. Record time to a passing endpoint test, edited files, wrong findings, time to diagnose a misregistration and successful removal of an optional package. Automated fixtures are useful controls. Independent developer feedback remains pending.

For RES-01 and RES-02, pin compiler, SDK, runtime, CPU budget and packages. Compare manual, existing runtime and generated paths with the same handlers, scopes, validation and data sizes. Record cold startup, warm latency distributions, allocations, clean build, unrelated edit, signature edit and application publish size. Repeat in randomized order and retain raw results including regressions. Stop if scopes, behavior order or output diverge. No performance claim follows from a missing or mismatched cell.

For RES-03, report exact locations, origin and confidence. A source candidate remains advisory. Only a reproducible violation of an explicit rule with resolved evidence can block CI. A runtime snapshot describes one host configuration. Include alias, missing assembly and environment-dependent cases before promoting any finding.
