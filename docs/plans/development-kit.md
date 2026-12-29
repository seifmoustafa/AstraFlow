# Development kit priorities after 2.5

For the current release sequence and evidence required to expand these proposals, see the [evolution review](astraflow-master-evolution-blueprint.md). This document preserves the earlier design rationale.

**Review date · 2026-12-26** · Proposed sequence for the [roadmap](../roadmap.md) · [Decision record](../strategy/decision-log.md#development-kit-review)

A developer upgrading an application should still get compiler diagnostics and working generated code. A developer adding a stream should know which protections run. A new team should be able to build one feature, spot an unsafe registration change and remove an adapter without rewriting its handlers. Test those outcomes in that order.

## Scope and baseline

The input was *AstraFlow: From Library Suite to Complete Development Kit* (21 December 2026). Its samples, release numbers and package names are proposals. The review compared the working branch at `e4d5d82`, the release source at `7c27053` and the local `feature/2-6-0-developer-experience` snapshot at `73b934b`. Historical references to earlier patches in this checkout describe earlier evidence.

- **2.5** — The newer branch records [publication of 2.5.0](https://github.com/seifmoustafa/AstraFlow/actions/runs/51879585178) from `7c27053`. It separates those artifacts from the later main CI build. Use the published packages for an upgrade decision. This review used local builds for the focused comparison below.
- **2.6 preview** — Read `git show 73b934b:docs/plans/v2.6-preview.md`. Protect per-map omission acknowledgements (#103), formatted nullable membership reasons (#104) and safe enum failure rendering. Preserve the pending migration and DTO review pilots, hosted CI, remote SourceLink and release review. Keep policy findings outside Flow Manifest v1. No change to the preview feature list.
- **After the preview** — Reserve the next integration decision for stream coverage. Start pilot recruitment now. A template can work with published packages, and a worker can supply its own scoped context. Neither experiment needs a transaction package or a bundle.

## Comparison with the proposal

All seven proposed package steps have a precedent in the [ideas bank](../future-ideas.md) or [ecosystem portfolio](../strategy/ecosystem-portfolio.md). The main additions are specific package boundaries, diagnostic checks and failure tests. An entry in either list gives no evidence of an implementation.

| Proposal | Existing work | Change to the plan |
| --- | --- | --- |
| §4.1 Streams | [Mediator tests](../../tests/AstraFlow.Mediator.Tests/AstraFlowMediatorTests.cs) cover dispatch, cancellation and disposal. [FakeMediator](../../src/AstraFlow.Testing/FakeMediator.cs) supplies streams. The harness is already planned. | Prioritize validation and telemetry during enumeration plus a harness that exercises real behaviors. Timed assertions alone cannot prove this. |
| §4.2 Homepage | [Home architecture](../../portal/src/modules/site/home/views/scenes/HomeExplodedArchitecture.tsx) lists `IRequestContext` under Contracts. Neither reviewed tree defines it in `src`. | Remove the unsupported label in a separate portal correction. Check displayed contracts against the public baseline. A label gives no reason to add a core type. |
| §§4.3–4.4 Compiler and targets | [CI](../../.github/workflows/ci.yml) installs multiple SDKs together. [Consumer checks](../../scripts/verify-package-install.ps1) span target frameworks. | Add a pinned compiler-host matrix, target-specific dependency review and a .NET 11 consumer test. Keep target changes separate. |
| §5.1 Context | Request envelopes, correlation and an accessor are candidates. | Test a separate optional `AstraFlow.Context` against the host-owned alternative. |
| §5.2 Templates | API, console, worker and scaffolding appear in the backlog. Modular templates are candidates. | Test one API starter first. Decide packaging and further variants from measured friction. |
| §5.3 EF Core | [Mapper.EntityFrameworkCore](../package-selection.md) checks projections. The portfolio already considers transaction behavior. | Reconcile the earlier “Planned” label to candidate. Require a real database and evidence of repeated command boilerplate. |
| §§5.4–5.5 Authorization and caching | Both are candidates. | Prove denial and isolation on all applicable dispatch paths before testing cache hits. |
| §§5.6–5.7 Duplicate commands and events | Idempotency and domain events are candidates. Outbox and inbox are research. | Compare atomic and separate stores, distinguish local events from durable delivery and test crash recovery. |
| §§6–7 Order and tooling | [Diagnostics](../../src/AstraFlow.Diagnostics/AstraFlowDiagnosticsReporter.cs) captures ordered registrations. [CLI](../../src/AstraFlow.Cli/Program.cs) validates and compares snapshots. | Evaluate coverage checks, a setup diagnostic, HTTP extensions and test doubles. Keep scaffolding distinct from available commands. |
| §7 Generated dispatch | [ADR-0002](../adr/0002-generated-mediator.md) already covers closed-request invocation. | Keep the independent benchmark and parity gate. [Direct mapping AOT evidence](../compatibility.md) covers a narrower path than mediator scanning. |
| §§8–10 Adapters and Kit | Optional adapters and independent authentication research already exist. The current umbrella is deliberately small. | Add named adapter comparisons and a separate bundle hypothesis. Keep replacement engines outside scope. |
| §§11–14 Releases, gates and market | [Admission](../strategy/ecosystem-portfolio.md) and [evidence rules](../strategy/evidence-and-gates.md) already require proof. | Replace the suggested 2.5.x–3.0 calendar with decisions below. Recheck licensing at selection time. Downloads and competitor pricing cannot establish user demand. |

## Compiler consumer check

**Candidate follow-up.** The 2.6.0 analyzer and generator reference Roslyn 5.0.0 privately. [The consumer check](../../scripts/verify-compiler-consumer.ps1) passed with SDK 10.0.400 targeting .NET 10 and SDK 11.0.101 targeting .NET 10 and 11. Each case verified a valid generated mapping and the expected AFAN0101 warning after adding a missing handler. These checks cover the listed compiler hosts only.

The candidate removes the direct full DI dependency from Mediator, aligns DI abstractions at 10.0.2 and restores the netstandard2.0 async interfaces baseline. The homepage now lists IStreamRequestHandler instead of IRequestContext. The following observations describe the earlier preview.

**P0 · Compiler tooling and release maintainers.** Pause preview promotion while a supported consumer loses generated code. A change in the compiler host can hide this failure when building the same target on a newer SDK.

Local Windows results from 26 December 2026. The revisions identify the generator packages by their embedded repository metadata.

| Local package set | SDK 10.0.400 → net10.0 | SDK 11.0.101 → net11.0 |
| --- | --- | --- |
| 2.5.0 · `d6477f1` | Pass · AFAN0101 and `Ada: 3` | Pass · AFAN0101 and `Ada: 3` |
| 2.6.0-preview.1 · `05d05da` | **Fail** · CS9057 on both tools, then CS8795 | Pass · AFAN0101 and `Ada: 3` |

On SDK 10.0.400 the host reported compiler 5.9.0.0 and rejected both preview tools referencing 5.12.0.0. The required partial method `CustomerMaps.ToDto` then lacked an implementation. The release source references Roslyn 5.0.0. This establishes a failure in one preview configuration. It leaves SDKs 8 and 9, IDE hosts, other SDK patches and the full published-package matrix untested.

### Reproduction and exit criteria

1. Outside the repository, create one empty console project per cell. Set `global.json` to the exact SDK with `rollForward` set to `disable`. Record `dotnet --version` from that directory.
2. Use the matching target and direct, same-version package references to AstraFlow.Mapper, Contracts, Analyzers and Generators (all prefixed with `AstraFlow.`). Set `PrivateAssets="all"` on both compiler tools. Use the selected local packages with a fresh restore location and cached framework dependencies. The offline probe disabled NuGet audit for these temporary projects only.
3. Copy [GeneratedMappingSample/Program.cs](../../samples/GeneratedMappingSample/Program.cs) and append `internal sealed class Missing : AstraFlow.Mediator.IRequest<int> {}`. Build with `dotnet build -p:UseSharedCompilation=false`. Require the intentional AFAN0101 warning. Run the resulting console DLL and require `Ada: 3`.
4. Repeat after repacking. Fail on missing analyzer output, CS9057, a missing generated implementation or wrong runtime output. Add a clean positive fixture without the deliberate missing handler. Pin every declared host in CI and repeat on a common target across SDKs to separate compiler version from target selection.

First try the lowest Roslyn reference that supports the actual APIs. Compare versioned analyzer assets only if a required API prevents that. Document minimum SDK and IDE versions separately from target frameworks. Recheck API compatibility and upgrade from published 2.5.0. Retain existing targets until a separately approved support and migration decision.

**Dependency audit.** At `7c27053` Mediator references DI abstractions 10.0.2. At `73b934b` it also references full DI, with both DI references set to 10.0.2 for net8.0/net9.0 and 11.0.0 otherwise. Logging and Options remain 10.0.2. Compare packed dependency groups and resolved consumer graphs, test removing full DI, and verify the lowest working versions before considering central package management. Mixed versions alone establish no runtime defect.

## Stream integration

**P1 · FluentValidation, OpenTelemetry and Testing maintainers.** [Validation registration](../../src/AstraFlow.FluentValidation/AstraFlowFluentValidationRegistration.cs) and [telemetry registration](../../src/AstraFlow.OpenTelemetry/AstraFlowOpenTelemetryRegistration.cs) bind response and void behaviors only. [Stream dispatch](../../src/AstraFlow.Mediator/AstraFlowMediator.cs) resolves a separate `IStreamPipelineBehavior<,>` chain. Keep Mediator independent of both integrations.

- Validate on enumeration before invoking the next delegate. Prove zero handler calls and zero items for invalid input, including object dispatch. Handler resolution can occur before execution.
- Cover empty and multi-item success, synchronous failure, failure after an item, cancellation before and during enumeration, early disposal, and repeated enumeration. Assert token propagation, disposal and exactly one terminal observation per started enumeration. An unenumerated stream must leave no open activity.
- Record elapsed time, item count and bounded outcome categories. Honor sampling, redaction and disable switches. Exclude values and raw tenant, user and correlation identifiers. Compare correlation via existing activity context before adding fields.
- Add a dedicated harness to Testing. Run integration tests with real registrations as well as fakes. Preserve existing response and void results. Prefer explicit enablement for existing consumers because formerly ignored validators can reject work. Require migration notes and compatibility review before changing defaults.

### Order and diagnostic checks

For response and void sends, the mediator resolves the handler, runs pre-processors, wraps the handler with behaviors in registration order, then runs post-processors. Exception actions and handlers sit outside the behavior chain. Keep constructors and pre-processors free of protected work. A post-processor can fail after commit, so retries need a way to determine the original outcome. Stream dispatch has its own chain and enumeration lifetime.

| Proposed path, outermost first | Negative test |
| --- | --- |
| Read · telemetry → authorization → validation → optional cache lookup → handler | Denied requests cannot see validation details or hit a cached result. |
| Write · telemetry → authorization → validation → after-commit invalidation wrapper → one retry owner → transaction → same-store idempotency → handler | A rollback leaves the cache intact. A retry cannot repeat an external side effect. Nested sends defer invalidation to the actual commit owner. |
| Stream · telemetry → authorization → validation → enumeration | Reject unsupported cache, transaction and replay combinations explicitly. Never hold a default transaction for an open stream. |

Compare a documented registration example with an opt-in composition helper only if users misorder it. Check cache before authorization, cacheable transactional commands, missing stream registrations and pre-processors ahead of protected handlers. Report observed order, missing declarations and unknowns separately. Partial snapshots cannot prove authorization. Keep policy analysis outside [manifest v1](../adr/0003-flow-manifest.md) and avoid executing consumer projects.

## Adoption experiments

**P2 · Tooling and integration maintainers.** Keep the two preview studies intact. The first measures migration time, edits, unresolved calls and false recommendations. The second measures DTO review time, accidental omissions and unrelated diff entries. Treat an incorrect migration suggestion, missed accidental omission or payload leak as a stop. Neither study proves demand for new packages.

1. **Starter.** Compare [AspNetCoreSample](../../samples/AspNetCoreSample) and the install guide against one `astraflow-api` prototype. Ask each participant to add one command and query, test validation, inspect telemetry, then identify a deliberately changed behavior order from two saved manifests. Pin verified packages, include compiler tools explicitly, generate no secrets and build and test every supported option in CI.
2. **Context.** In an API and a [worker](../../samples/WorkerHostCompatibilitySample), compare explicit scoped metadata with an optional shared accessor. The host verifies identity and tenant membership, supplies correlation and causation, and owns data filtering. Require nested restoration after faults, parallel isolation, flow across awaits, cancellation and no leakage into later jobs. A missing tenant never selects shared data. Keep payloads and web dependencies out of the contract.
3. **Decision.** For two independent applications, record versions, SDK, task, elapsed minutes before and after, setup errors, manual edits, missed changes, assistance and removal cost. Alternate task order to reduce practice effects. Report both results. Advance a starter if both finish independently, improve time or errors without a regression in the other measure, and detect the planted change. Extract context only if both hosts need the same semantics and pass isolation tests. Otherwise improve examples and repeat.

Limit early scaffolding to a request, handler and matching test if pilots show repetition. Defer mapping and projection scaffolds, database and authentication switches, worker, console and modular variants until requested. Compare `doctor` with extending `validate` for package versions, order and coverage. Require actionable, deterministic, read-only output on incomplete projects.

For [ASP.NET Core](../../src/AstraFlow.AspNetCore/AstraFlowAspNetCoreRegistration.cs), distinguish existing POST sends from diagnostic and health GET routes. Test route and query binding for GET, PUT and DELETE, disconnect cancellation and errors after streaming headers. Map unauthenticated, forbidden and conflicting requests to 401, 403 and 409 only with corresponding host contracts. Avoid exposing payloads.

## Optional integrations

**P3 · Independent candidates.** Apply [RES-05](../strategy/research-ledger.md) per package. Require an accountable maintainer, real demand, alternatives, support costs and a removal path. An API or worker hosts the in-process mediator. The application owns tenant filtering, business data and external side effects. Only a durable delivery experiment adds a relay and a broker boundary.

| Candidate and prerequisite | Failure tests before promotion |
| --- | --- |
| EF Core transactions · repeated command boilerplate | Use a scoped runner and a real relational database. Define who saves, owns retries, exposes generated keys and commits nested work. Test rollback, cancellation, transient retry, ambiguous commit and post-commit failure. Prevent concurrent use of a scoped DbContext by parallel notifications. |
| Authorization · trusted host identity | Reuse host policies with the request as resource. Deny missing policy or identity on protected response, void and stream requests, including nested dispatch. Require explicit worker identity and independent tenant filters. |
| Caching · verified access and commit boundaries | Compare HybridCache with app-owned caching. Partition opt-in reads by tenant and user. Reject unsafe sharing and sensitive keys. Test denied hits, simultaneous misses, rollback, stale local entries and a crash between commit and invalidation. |
| Idempotency · verified scope and atomic store | Begin with a unique claim scoped by tenant, user, request type and key. Test 100 concurrent attempts, changed fingerprints, conflicts, owner crash, expired lease and replay after commit. Bound result retention and reauthorize replay. Separate stores need an outer claim and documented recovery. External providers need their own deduplication. |
| Domain events · explicit application ownership | Compare in-process notifications with an opt-in collection bridge. Define emission timing, rollback and retry behavior without a required entity base class. |
| Outbox · atomic enqueue and duplicate-tolerant consumers | Commit business data and versioned events together. Race two relay leases. Crash before commit, after commit and after publish before acknowledgement. Test duplicate handling, backoff, dead letters, replay and cleanup. Measure backlog, age and retries. Define retention, encryption ownership and ordering per key. |

Authorization can advance without EF. Prioritize idempotency over caching if duplicate writes dominate pilot harm. A host can provide its own deduplication. Durable delivery needs that guarantee regardless of package choice. Add deterministic clocks, contexts and store fakes only alongside admitted contracts. Keep real infrastructure tests for atomicity and recovery.

### Later options and stop rules

- Compare Polly or platform resilience with host-owned retries, Quartz and Hangfire for jobs, and Wolverine with a broker client for messaging. Check safe replay, versioned job payloads, license terms and support costs. Webhooks need destination restrictions, signing, replay defenses and bounded retry.
- Evaluate `AstraFlow.Kit` only after a starter and explicit package preset leave measurable setup errors. Require stable components, explicit registration, compatible targets, clean uninstall and actual analyzer and generator execution through the bundle. Keep Testing, Assertions, EF, cache and outbox separate. Preserve the existing umbrella.
- Pause expansion for unresolved core defects, inconclusive pilots or missing owners. Avoid a new ORM, validation engine, scheduler, broker, workflow engine, login system or cryptography implementation. Keep identity research separate.
- Before shipping any admitted change, run [package and upgrade gates](../strategy/validation-matrix.md), verify samples, document opt-in and removal, and synchronize public documentation and the portal with the actual release.
