# AstraFlow Engineering Validation Matrix

**Status: Proposed reusable gate template.** A green square is earned by recorded evidence, not by document approval.

## Candidate gates and experiments · 2026-12-28

The starting points below are inspectable fixtures or source at [ded110d](https://github.com/seifmoustafa/AstraFlow/commit/ded110d). The last column is required evidence for the stated scope. A link to a test does not mean the whole row passed.

| Review owner and scope | Current evidence | Required comparison and stop condition |
| --- | --- | --- |
| Release engineering · 2.7 | [CI](../../.github/workflows/ci.yml), [public API baselines](../../scripts/verify-public-api-baselines.ps1), [upgrade smoke](../../scripts/verify-upgrade-smoke.ps1) | Record branch and tested merge SHAs, source tree, package hashes and embedded changelog. Compare public APIs to 2.6 and restore a clean consumer per declared target. Reject leakage, incompatible removal, downgrade diagnostics including NU1605 or an unexpected runtime assembly. |
| Compiler tools · 2.7 and patches | [CS9057 history](../plans/development-kit.md#compiler-consumer-check), [consumer verifier](../../scripts/verify-compiler-consumer.ps1) | SDK 10.0.400 and 11.0.101 must both run the packed tools on net10.0. Also run 11.0.101 on net11.0. Require expected runtime output, clean positive compile and deliberate analyzer finding. A newer SDK cannot stand in for a failing older host. |
| CLI and Templates · candidate and recipe changes | [Feature kit](../feature-kit.md), [CLI tests](../../tests/AstraFlow.Cli.Tests/CliCommandTests.cs), [install script](../../scripts/verify-package-install.ps1) | Exercise Minimal API, MVC, worker, library, slice and CRUD in fresh consumers. Build, test, edit, check and recover missing files. Compare edited bytes and unrelated files before and after. Reject escaped paths, links, collisions and invalid C#. Assert HTTP tests exercise the actual startup registrations. Recovery can partially create files. |
| Authorization, Caching and Resilience · candidate | [Policy semantics](../request-policies.md), [runtime order](../../src/AstraFlow.Mediator/AstraFlowMediator.cs) | Warm under one principal, deny a second and invalidate after permission change. Test authorization before cache and replay with distinct trusted partitions. Force transaction rollback, uncertain commit, concurrent duplicate and post-processor failure. Record the retry owner and the side effects outside the transaction. Block any bypass. |
| Messaging · candidate | [Broker checks](../../examples/Messaging/BrokerChecks.cs), [restart](../../scripts/verify-rabbitmq-docker.sh), [quorum](../../scripts/verify-rabbitmq-quorum.sh), [checkout](../../examples/NativeCheckout/Program.cs) | Test routing, multiple consumers, malformed and unknown contracts, failed quarantine, scoped cancellation, bounded retries, queue deletion, shutdown with work in flight, leader and majority loss. Confirm actual delivery and replay after recovery. A ready publisher alone cannot pass this gate. |
| Persistence · candidate per provider | [Relational tests](../../tests/AstraFlow.Outbox.EntityFrameworkCore.Tests/OutboxTests.cs), [application evidence](../evidence/native-messaging.md) | Race two relays, expire a lease, reject stale completion, test due work under load and changed fingerprints across partitions. Kill between business commit and acknowledgement, restart broker and worker, verify one durable effect for that identity. Record clock assumptions, retention, migrations, rollback and approved redrive. SQLite coverage cannot establish deployment-provider parity. |
| CLI and Diagnostics · proposed 2.8 | [ADR-0004](../adr/0004-flow-evidence.md), [v1 manifest](../../src/AstraFlow.Diagnostics/AstraFlowManifest.cs) | Compare canonical bytes across roots and separator changes. Reverse a known policy order. Include a conditional factory, alias collision, open generic and stale schema. Require evidence per edge, zero guessed errors, redacted output and preserved v1 behavior. |
| Mediator and generators · experiment | [Dispatch ADR](../adr/0002-generated-mediator.md), [runtime tests](../../tests/AstraFlow.Mediator.Tests/AstraFlowMediatorTests.cs) | Compare cached runtime and generated paths for response, void, typed and boxed calls, duplicates, scopes, pre/post and exception order, notification faults, stream cancellation and early disposal. Measure cold and warm workloads, allocations and build size. Reject parity gaps. Publish and execute the exact AOT sample before making any scoped claim. |
| Mapping and compiler cost · experiment | [Mapper](../../src/AstraFlow.Mapper/AstraFlowObjectMapper.cs), [registration generator](../../src/AstraFlow.Generators/AstraFlowMediatorRegistrationGenerator.cs), [metadata generator](../../src/AstraFlow.Generators/AstraFlowMapperMetadataGenerator.cs) | Preserve assignable identity, collection shape, per-item scoped rule matching and duplicate rejection. Compare partial updates and EF translation. Track Roslyn steps on unchanged, unrelated and dependency edits. Both generators consume CompilationProvider. Require unchanged output for unrelated edits and correct invalidation for meaningful edits before claiming incremental gains. |

For dependency floors, test the versions selected by [shared build properties](../../Directory.Build.props) and each package project. Current reference points include DI abstractions 10.0.2 where the shared property applies, EF Relational 10.0.15 in the outbox integration and RabbitMQ.Client 7.3.0 in Transport. Record the actual resolved versions. These pins alone do not prove the lowest supported versions.

**BLOCKER** applies to regressions in supported scenarios, unsafe overwrites, security failures, unsupported compatibility changes, false safety verdicts, unaccounted message loss or a failed required check. **HOLD** covers unresolved evidence such as human adoption, benchmark uncertainty or missing review. **DEFER** keeps speculative engines and unsupported integrations outside the candidate. Separate findings by severity and owner. A successful PR run cannot substitute for release evidence or authorization to publish.

## Historical verification dimensions

| Concern | Mapper generator v2.1 | Mediator candidate v2.4 | Selected Flow manifest v2.5 | Selected Assertions v2.5 | Optional integrations v3+ |
| --- | --- | --- | --- | --- | --- |
| Deterministic output | Rebuild snapshots + incremental edits | Invoker order/IDs snapshots | Canonical sort and versioned schema | Stable assertion outcomes and versioned CLI report shape | Configuration/documentation snapshots |
| Correct behavior | Same semantics as supported explicit maps | Equal pipeline/exception behavior | Accurate known vs unknown edges | Explicit async completion/failure/timeout semantics; exact CLI mapping behavior | Clear state/consistency semantics |
| Negative cases | Required/null/constructor/unsafe/sensitive | Missing/duplicate/scopes/cancel/dispose | Partial scans/unknown refs/secret exclusion | Cancellation races, never-completing streams, mapping lookalikes and unresolved symbols | Concurrency/crash/tenant isolation |
| Public API | Source-level proposal + API baseline | Minimal additive invoker selection | Schema version and compatibility | Target-specific API baseline for any promoted assertion members | Provider abstraction ownership |
| Packaging | Analyzer assets + clean consumer | Clean request consumer | CLI/report clean consumer | Packed assertion consumer on all supported targets; CLI package smoke | Package-specific clean consumer |
| AOT | Publish **and run** supported sample | Publish **and run** generated route | No AOT claim unless separately tested | No AOT claim unless separately tested | Only when advertised |
| Performance | Runtime + build + binary benchmarks | Direct/runtime/generated parity | Export/diff overhead with large manifests | No speed claim; bound traversal, cancellation, and report work | End-to-end material overhead |
| Diagnostics | Source locations/stable IDs | Dispatch provenance/order | Edge evidence/confidence | Value-safe assertion failures and secret-free migration findings | Failures without payload values |
| Security | Sensitive writes, no secret logs | No request payload logs | Secret-free manifest; type name exposure documented | No source expressions/literals; no execution of inspected projects | Threat model per integration |
| Upgrade | Existing mapping unchanged | Existing mediator unchanged | Schema migrations | 2.4 APIs remain compatible; migration mappings are advisory and read-only | Non-leaking optional refs |
| Documentation | Working consumer + limits | Typed vs object dispatch contract | Human interpretation guide | Explicit async semantics and mapping limitations | Install/enable/disable examples |

## TFM and host coverage

Use the **currently declared** TFM assets in package projects; do not assume all packages support every TFM. Test with console, ASP.NET Core API, worker, reusable class library, and a shared-contract client where relevant. Validate that a generator packaged as compiler assets works in the consuming build, not only inside the generator test project. Review `netstandard2.0` limitations and supported runtime lifecycle separately.

## Record template for every release gate

```text
Version / source SHA:
Reviewed package artifacts / versions:
SDK and C# language version:
OS / CPU / runtime:
Test command and result:
Consumer sample and result:
AOT publish command, warnings, execute result:
Benchmark reproducibility and raw artifact path:
Public API change classification:
Security/failure cases:
Unresolved limitations / waiver owner:
Reviewer / sign-off:
```

**Gate states:** Not started → In progress → Pass → Blocked → Explicitly waived with owner/expiry (only for non-critical items). A failing sensitive-write or hidden fallback test cannot be waived for a release making secure-generated claims.

See [evidence policy](evidence-and-gates.md), [v2.1 plan](../plans/v2.1-generated-mapping.md), and the [v2.5 Assertions plan](../plans/v2.5-assertions.md).
