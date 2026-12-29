# Evolution execution ledger

**Checkpoint · 29 December 2026 UTC.** Review native messaging recovery and compatibility evidence on [PR #132](https://github.com/seifmoustafa/AstraFlow/pull/132) while evaluating future investments against the [roadmap](../roadmap.md). This is an engineering snapshot, not an installation guide. Recheck [NuGet](https://www.nuget.org/packages/AstraFlow), the [open PR](https://github.com/seifmoustafa/AstraFlow/pull/132/checks) and [publishing procedure](../publishing.md) before changing release status.

## Candidate verification

[CI run 52402302192](https://github.com/seifmoustafa/AstraFlow/actions/runs/52402302192) covered head `10163e8`. PR #132 was open for review with nine passing checks. The release evidence job was skipped. The build recorded 907 solution tests and six installation tests passing, including 93 Mapper tests in the solution. The 2.6.0 API comparison passed for 15 package APIs. The dependency guard checked 80 graphs, including the nine native identities and optional EF integration. See the [broker results](../evidence/native-messaging.md#reproduction-and-limits).

[Artifact 18095820925](https://github.com/seifmoustafa/AstraFlow/actions/runs/52402302192/artifacts/18095820925) had SHA-256 `e34ab38516cab491e402c40ebc5df4159b1928ab5898c8e3d6d1b6091b0e17a8`. Its 33 packages and 32 symbol archives identify the test merge `8d2329c`. Local inspection checked 119 managed assets, 91 PDBs and 1,086 source checksums. Repeat verification against the approved release commit before signing. Independent review and human adoption feedback remain pending.

## Earlier checkpoint · 28 December

- **Delivery.** Branch `feature/2-7-native-messaging`, origin `seifmoustafa/AstraFlow`, [ded110dcfecd48cec0bcd6c9018bb0be55fe0199](https://github.com/seifmoustafa/AstraFlow/commit/ded110dcfecd48cec0bcd6c9018bb0be55fe0199). At handoff the worktree was clean. The head was pushed, the PR was open and draft, and review was required. No newer PR appeared in the latest four. Keep [the Mapper baseline](../../src/AstraFlow.Mapper) and its tests unchanged on this lane. The comparison with main showed no Mapper source or test changes.
- **Strategy.** Audit released behavior, merged changes and candidate gaps alongside delivery. Preserve the [decision history](decision-log.md), [evidence levels](evidence-and-gates.md) and [gates](validation-matrix.md). Owners below are responsibilities, not named assignees or evidence of approval.
- **Scope already integrated.** [dffea3d](https://github.com/seifmoustafa/AstraFlow/commit/dffea3d) widened dependency checks to restored examples, benchmarks, samples and generated consumers. [ded110d](../../examples/Messaging/BrokerChecks.cs) added a live RabbitMQ discriminator and quarantine check. A separate isolated API trial verified database effects across outage and replay. Keep private application code outside the public package set.
- **Action at that checkpoint.** Inspect the [candidate run](https://github.com/seifmoustafa/AstraFlow/actions/runs/52303151180) and all subsequent head checks before review. Require reproducible consumer evidence for the exact release tree. Keep human adoption feedback pending. January 1, 2027 is a target only.

## Channel evidence

Here `MERGED_NOT_RELEASED` means absent from the verified 2.6.0 NuGet baseline, even where GitHub published a release. `SHIPPED` applies only to listed baseline capabilities. An `ACTIVE_PR` row is conditional on the draft. Recheck references if main moves.

| Status | Source and scope | Evidence and disposition |
| --- | --- | --- |
| SHIPPED | [v2.6.0](https://github.com/seifmoustafa/AstraFlow/releases/tag/v2.6.0) peels to [a41b491](https://github.com/seifmoustafa/AstraFlow/commit/a41b4919a80ba5d363efb34dde19edf178603d13) | 16 NuGet IDs. Every baseline archive reported version 2.6.0 and source prefix `a41b491`. |
| MERGED_NOT_RELEASED | [#130](https://github.com/seifmoustafa/AstraFlow/pull/130/files), merged 27 Dec at [c50bbfd](https://github.com/seifmoustafa/AstraFlow/commit/c50bbfddb8e43b298cc432b975aaca3d1130a300) | [GitHub v2.7.0](https://github.com/seifmoustafa/AstraFlow/releases/tag/v2.7.0) points here, with 33 release **assets**. Stream work only. [PR checks](https://github.com/seifmoustafa/AstraFlow/actions/runs/52103222425) passed applicable jobs. |
| MERGED_NOT_RELEASED | [#131](https://github.com/seifmoustafa/AstraFlow/pull/131/files), merged 27 Dec at [main f24f771](https://github.com/seifmoustafa/AstraFlow/commit/f24f771512fc18ca848351d76e35e1a1c0603e1f) | [PR checks](https://github.com/seifmoustafa/AstraFlow/actions/runs/52137691736) passed applicable jobs. Ten new package projects bring the total to 26. The nested FeatureKit project is template content. |
| ACTIVE_PR | [#132 changes](https://github.com/seifmoustafa/AstraFlow/compare/f24f771...ded110d), 105 files against main at checkpoint | Eight new IDs, one removed adapter and two revised integrations bring the candidate to **33 packages**. Nine native messaging IDs include the existing Messaging project. EF persistence is separate. |
| REJECTED | [Main's adapter](https://github.com/seifmoustafa/AstraFlow/blob/f24f771/src/AstraFlow.Messaging.MassTransit/AstraFlow.Messaging.MassTransit.csproj) for net8.0, net9.0 and net10.0 | `AstraFlow.Messaging.MassTransit` used MassTransit 8.5.13. Removed on #132. Exclude stale output folders from the feed. No published adapter migration was observed. |

**How to refresh.** Use `git ls-remote origin` for both branch heads and peeled tag targets. Inspect `gh pr view` with reviews, checks, merge commit and head, then `gh release view v2.7.0 --json assets`. Compare top-level `src/<project>/<project>.csproj` entries at each commit, excluding nested templates. Query the [NuGet flat container](https://api.nuget.org/v3-flatcontainer/astraflow/index.json) per lowercase ID, then inspect the [exact archive](https://api.nuget.org/v3-flatcontainer/astraflow/2.6.0/astraflow.2.6.0.nupkg) for its nuspec version, repository commit and asset folders. Of 34 unique IDs checked across main and the draft, the 16 below had latest indexed version 2.6.0. The other 18 indices returned HTTP 404. Index absence alone cannot disprove an unindexed upload. Reconfirm publication with the owner before any new push.

**Installed tool check.** With SDK 11.0.101 and .NET 10 runtimes 10.0.11 and 10.0.16 installed, `dotnet tool install AstraFlow.Cli --tool-path <isolated-tools> --version 2.6.0 --configfile NuGet.Config` succeeded with fresh CLI home and package cache. The installed `astraflow --help` exited 0 and listed `diff`, `scan` and `assertions analyze`. Its inspect list omitted streams. Treat candidate commands as preview until their actual package is available. This smoke test covers startup and help on that host only.

## Package and behavior trace

Source links point to package owners. Test links identify coverage to inspect, not blanket certification. Framework sets are **Core** (`netstandard2.0`, `net8.0`, `net9.0`, `net10.0`), **Modern** (`net8.0`, `net9.0`, `net10.0`), **10** (`net10.0`) and **Compiler** (`netstandard2.0` project packaged under `analyzers/dotnet`). CLI is a `tools/net10.0` tool. Templates install editable content. Compare [compatibility](../compatibility.md) and [package selection](../package-selection.md). Package labels below omit the `AstraFlow.` prefix except for the root.

### Published baseline and changes in main

Each row describes one 2.6.0 package. The third column reports a separate status for changes after publication. #132 preserves these package boundaries.

| ID and status | Assets and baseline | Main change or continuing limit | Evidence, guide and reviewer action |
| --- | --- | --- | --- |
| [AstraFlow](../../src/AstraFlow) SHIPPED | Core · `AddAstraFlow` | SHIPPED · standard registration | [Install](../../scripts/verify-package-install.ps1) · [start](../getting-started.md). Keep optional features opt-in. |
| [Contracts](../../src/AstraFlow.Contracts) SHIPPED | Core · `IMediator`, `IRequest` | SHIPPED · shared contracts | [Compatibility](../../scripts/verify-api-compatibility.ps1) · [API](../api-reference.md). Reject integration leakage. |
| [Mediator](../../src/AstraFlow.Mediator/AstraFlowMediator.cs) SHIPPED | Core · typed and object `Send` | MERGED_NOT_RELEASED · `SendBatchAsync` and dispatch changes | [Tests](../../tests/AstraFlow.Mediator.Tests) · [guide](../mediator.md). Preserve scoped resolution, processor order and cancellation. |
| [Mapper](../../src/AstraFlow.Mapper/AstraFlowObjectMapper.cs) SHIPPED | Core · explicit rules and identity | MERGED_NOT_RELEASED · `PlanCoverage`, mapping and projection changes | [Tests](../../tests/AstraFlow.Mapper.Tests) · [upgrade](../mapping-upgrades.md). Identity precedes collections. Keep per-item scoped `CanMap` and ambiguity failure. |
| [Mapper.Conventions](../../src/AstraFlow.Mapper.Conventions) SHIPPED | Core · convention plans | MERGED_NOT_RELEASED · `MappingPlanDiff.Compare`, patch and keyed collection updates | [Tests](../../tests/AstraFlow.Mapper.Conventions.Tests) · [conventions](../convention-mapping.md). Check duplicate keys and omitted values. |
| [Mapper.EntityFrameworkCore](../../src/AstraFlow.Mapper.EntityFrameworkCore) SHIPPED | 10 · `ValidateProjectionTranslations` | SHIPPED · EF Core Relational 10.0.15 | [Tests](../../tests/AstraFlow.Mapper.EntityFrameworkCore.Tests) · [EF](../entity-framework-core.md). Translation evidence remains provider-specific. |
| [Diagnostics](../../src/AstraFlow.Diagnostics/AstraFlowDiagnosticsReporter.cs) SHIPPED | Core · `CreateFlowManifest` | SHIPPED · runtime descriptor snapshot | [Tests](../../tests/AstraFlow.Diagnostics.Tests) · [guide](../diagnostics.md). Preserve redaction and report uncertainty. |
| [AspNetCore](../../src/AstraFlow.AspNetCore) SHIPPED | 10 · `AstraFlowDiagnosticsEndpointPolicy` | SHIPPED · endpoint integration | [Tests](../../tests/AstraFlow.AspNetCore.Tests) · [safety](../diagnostics-endpoint-safety.md). Require protected endpoints. |
| [Security](../../src/AstraFlow.Security) SHIPPED | Core · `AstraFlowRedactionPolicy` | SHIPPED · sensitive data controls | [Tests](../../tests/AstraFlow.Security.Tests) · [guide](../security.md). Check logs and exported manifests for unsafe values. |
| [FluentValidation](../../src/AstraFlow.FluentValidation) SHIPPED | Modern · request validation | MERGED_NOT_RELEASED · `AddAstraFlowStreamValidation` | [Tests](../../tests/AstraFlow.FluentValidation.Tests) · [guide](../fluentvalidation.md). Validate per enumeration. |
| [OpenTelemetry](../../src/AstraFlow.OpenTelemetry) SHIPPED | Modern · request telemetry | MERGED_NOT_RELEASED · `AddAstraFlowStreamTelemetry` | [Tests](../../tests/AstraFlow.OpenTelemetry.Tests) · [guide](../observability.md). Verify early disposal and no payload export. |
| [Testing](../../src/AstraFlow.Testing) SHIPPED | Core · pipeline harness | MERGED_NOT_RELEASED · `StreamPipelineTestHarness` and `DatabaseTestScope` | [Tests](../../tests/AstraFlow.Testing.Tests) · [guide](../testing.md). Database scope requires .NET 8 or later. |
| [Assertions](../../src/AstraFlow.Assertions) SHIPPED | Core · assertion scopes | MERGED_NOT_RELEASED · `Eventually.UntilAsync` (.NET 8+), `ResultAdapter` and equivalency changes | [Tests](../../tests/AstraFlow.Assertions.Tests) · [guide](../assertions.md). Bound polling and retain failure context. |
| [Analyzers](../../src/AstraFlow.Analyzers) SHIPPED | Compiler · AFAN0101 | SHIPPED · diagnostic rules | [Tests](../../tests/AstraFlow.Analyzers.Tests) · [guide](../analyzers.md). Check compiler hosts separately. |
| [Generators](../../src/AstraFlow.Generators) SHIPPED | Compiler · mapping and registration generators | MERGED_NOT_RELEASED · executable mapper updates | [Tests](../../tests/AstraFlow.Generators.Tests) · [guide](../generators.md). Registration and metadata still select from `CompilationProvider`. Measure invalidation first. |
| [Cli](../../src/AstraFlow.Cli) SHIPPED | Tool · `astraflow diff` | MERGED_NOT_RELEASED · streams, `doctor`, `explain` and feature commands | [Tests](../../tests/AstraFlow.Cli.Tests) · [guide](../cli.md). [Syntax candidates](../../src/AstraFlow.Cli/SourceContracts.cs) cannot certify runtime registration. |

### New optional IDs and the native replacement

All rows below were absent from the 2.6 package list. `MERGED_NOT_RELEASED` entries come from #131. `ACTIVE_PR` entries describe #132 relative to main. See [the native evidence and limitations](../evidence/native-messaging.md) and [the dependency audit](../evidence/native-dependencies.md) before adopting the broker path.

| ID and status | Assets and main → candidate behavior | Evidence, guide and reviewer action |
| --- | --- | --- |
| [Features](../../src/AstraFlow.Features) MERGED_NOT_RELEASED | Modern · `IFeature<TInput,TOutput>` | [Tests](../../tests/AstraFlow.Features.Tests) · [kit](../feature-kit.md). Retain host registration control. |
| [Templates](../../src/AstraFlow.Templates) MERGED_NOT_RELEASED | Template · `astraflow-api` emits net10.0 | [Install](../../scripts/verify-package-install.ps1) · [kit](../feature-kit.md). Verify edits survive check and repair. |
| [Authorization](../../src/AstraFlow.Authorization) MERGED_NOT_RELEASED | Modern · `AddAstraFlowStreamAuthorization` | [Tests](../../tests/AstraFlow.Authorization.Tests) · [policies](../request-policies.md). Deny before a cached or replayed read. |
| [Caching](../../src/AstraFlow.Caching) MERGED_NOT_RELEASED | Modern · `ResponseCacheKey` | [Tests](../../tests/AstraFlow.Caching.Tests) · [policies](../request-policies.md). Test isolation and invalidation. |
| [Resilience](../../src/AstraFlow.Resilience) MERGED_NOT_RELEASED | Modern · `RequestPolicy`, `IIdempotencyStore` | [Tests](../../tests/AstraFlow.Resilience.Tests) · [policies](../request-policies.md). Make retry and transaction ownership explicit. |
| [Assertions.Http](../../src/AstraFlow.Assertions.Http) MERGED_NOT_RELEASED | Modern · `HttpJsonAssertions` | [Tests](../../tests/AstraFlow.Assertions.Http.Tests) · [HTTP](../http-testing.md). Check malformed responses. |
| [Testing.AspNetCore](../../src/AstraFlow.Testing.AspNetCore) MERGED_NOT_RELEASED | 10 · `ApiTestHost` | [Tests](../../tests/AstraFlow.Testing.AspNetCore.Tests) · [HTTP](../http-testing.md). Share application startup. |
| [Messaging](../../src/AstraFlow.Messaging) ACTIVE_PR | Modern · main's `MessageDelivery<T>` gains `MessageMetadata` | [Tests](../../tests/AstraFlow.Messaging.Tests) · [contracts](../messaging.md). Preserve correlation and bound metadata. |
| [Bus](../../src/AstraFlow.Bus) ACTIVE_PR | Modern · `AddAstraFlowBus<T>`, `IMessageMiddleware<T>` | [Tests](../../tests/AstraFlow.Bus.Tests) · [bus](../messaging.md). Check scope disposal and drain. |
| [Transport](../../src/AstraFlow.Transport) ACTIVE_PR | Modern · `RabbitMqTransport<T>`, RabbitMQ.Client 7.3.0 | [Live checks](../../examples/Messaging/BrokerChecks.cs) · [broker](../messaging.md). Test recovery, returns and quarantine. |
| [Delivery](../../src/AstraFlow.Delivery) ACTIVE_PR | Modern · `DeliveryPolicy` | [Checkout](../../examples/NativeCheckout/Program.cs) · [retries](../messaging.md). Avoid compounded retry budgets. |
| [Workflows](../../src/AstraFlow.Workflows) ACTIVE_PR | Modern · `Workflow<TState,TEvent,TOutput>` | [Tests](../../tests/AstraFlow.Workflows.Tests) · [workflow](../messaging.md). Correlate and replay with one state effect. |
| [Scheduling](../../src/AstraFlow.Scheduling) ACTIVE_PR | Modern · `MessageScheduler<T>` | [Tests](../../tests/AstraFlow.Workflows.Tests) · [scheduling](../messaging.md). Host polls due work. Verify cancellation and stale claims. |
| [Outbox](../../src/AstraFlow.Outbox) ACTIVE_PR | Modern · `IMessageStore<T>`, `FileMessageStore<T>` | [Recovery](../../examples/Messaging/Recovery) · [delivery](../messaging.md). Verify leases and interrupted writes. Bound single-host storage. |
| [Messaging.Testing](../../src/AstraFlow.Messaging.Testing) ACTIVE_PR | Modern · `DeliveryProbe<T>` | [Tests](../../tests/AstraFlow.Messaging.Testing.Tests) · [testing](../messaging.md). Use broker evidence for durability. |
| [Messaging.Diagnostics](../../src/AstraFlow.Messaging.Diagnostics) ACTIVE_PR | Modern · `MessageDiagnostics`, `BusHealth` | [Bus tests](../../tests/AstraFlow.Bus.Tests) · [diagnostics](../messaging.md). Check no sensitive tags. |
| [Outbox.EntityFrameworkCore](../../src/AstraFlow.Outbox.EntityFrameworkCore) ACTIVE_PR | 10 · main's `OutboxRelay<TContext>` and `TransactionalInbox<TContext>` gain a companion `EfMessageStore<TContext,T>` | [Tests](../../tests/AstraFlow.Outbox.EntityFrameworkCore.Tests) · [persistence](../messaging.md). Review host migrations and provider-specific transaction boundaries. |

## Decision queue

Use the [roadmap](../roadmap.md) for prioritization. Rows below record the next evidence needed before advancing an epic. No new package, API or deployment is approved by this ledger.

| Status and target | Owner | Next action and acceptance gate |
| --- | --- | --- |
| ACTIVE_PR · 2.7.0 | Messaging and release maintainers | Recheck #132 at the reviewed SHA, all package assets, clean consumers, RabbitMQ restart and quorum cases. Block on data loss, dependency leakage or invalid artifacts. |
| MERGED_NOT_RELEASED · 2.7.0 | Compiler and compatibility maintainers | Recheck SDK 10.0.400 with net10.0 and 11.0.101 with net10.0 and net11.0. [Compiler fixture](../../scripts/verify-compiler-consumer.ps1) must generate a working mapping and expected diagnostic. Reject CS9057 and consumer downgrades such as NU1605. |
| MERGED_NOT_RELEASED · 2.7.0 | Feature and policy maintainers | Exercise [starter and install checks](../../scripts/verify-package-install.ps1) and tenant-denial paths. Hold adoption claims until independent trials. |
| PROPOSED · 2.7.x | Runtime, support and security maintainers | Triage only reproducible regressions. Start with a failing consumer fixture, then prove the patch against previous binaries and current API baselines. |
| PROPOSED · 2.8 | CLI and diagnostics maintainers | Correlate runtime manifests and source locations. Require unknown classifications for unresolved registration and stable redacted diffs before enforcing findings. |
| RESEARCH · 2.8 | Mediator and compiler maintainers | Compare generated and cached dispatch under scoped DI, exceptions, cancellation and stream disposal. Measure invalidation and full builds. Require parity and reproducible benefit before expanding. |
| PROPOSED · 2.8 | Mapping and data maintainers | Compare DTO and projection drift with [existing plans](../mapping-upgrades.md). Validate against explicit and convention rules plus provider translation fixtures. |
| RESEARCH · 2.8 | Template and HTTP maintainers | Pilot a reversible recipe update with edited, missing and colliding files. Require deterministic dry runs and no overwritten edits. |
| PROPOSED · 2.9 | Testing, operations and observability maintainers | Reproduce crash, duplicate, stale-lease and trace-redaction cases in the host/provider matrix. Publish limits per provider. |
| RESEARCH · 2.9 | Integration maintainers | Compare an existing OpenAPI client tool with a hand-written consumer. Require user demand and a repeatable contract-drift test. Keep read-only MCP gated on provenance and access control. |
| DEFERRED · 3.0+ | Architecture and release maintainers | Require an incompatible use case, alternatives, ADR, migration and rollback before a breaking change. Evaluate workflow engines and additional transports independently. |

## Release holds and refresh instructions

1. **BLOCKER for publication.** The public GitHub tag predates the expanded candidate. Preserve it. The [CI workflow](../../.github/workflows/ci.yml) excludes final release evidence on PRs. Require separately approved main and `final_270` evidence for `v2.7.0-final` under the [publishing procedure](../publishing.md). Do not infer permission to tag, merge or publish from checks.
2. **Review and evidence holds.** [Earlier CI](https://github.com/seifmoustafa/AstraFlow/actions/runs/52296611620) covered dffea3d. [CI on ded110d](https://github.com/seifmoustafa/AstraFlow/actions/runs/52303151180) completed successfully. The subsequent header regression in 6f8014f needs its own head check. Refresh with `gh pr checks 132`, then `gh run view 52303151180 --json headSha,status,conclusion`. Re-run on later heads. PR approval and independent developer feedback remain separate.
3. **Baseline risks.** [Preview compiler failure and recovery](../plans/development-kit.md) must remain reproducible. Separate [floor checks](../evidence/evolution-validation.md) passed with DI abstractions 10.0.2 for Mediator and Bus and EF Core Relational 10.0.15 for EF consumers. Repeat on final artifacts. The [application evidence](../evidence/native-messaging.md) records three database fixture failures also observed in the 2.6 control. Corrected isolated fixtures do not change the original failures. The full isolated application rebuild had 3,558 warnings and zero errors. Do not attribute all application warnings to this library.
4. **Before release review.** Compare `git diff --shortstat v2.6.0 f24f771` (257 files at checkpoint) and `git diff --shortstat f24f771 ded110d` (105). Follow the [release checklist](../release-checklist.md) for API, package, upgrade, compiler and portal checks. Record each new SHA and outcome separately. No new benchmark, AOT, provider portability or adoption result follows from this document audit.
