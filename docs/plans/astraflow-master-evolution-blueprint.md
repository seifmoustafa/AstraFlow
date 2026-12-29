# AstraFlow evolution blueprint

**Review proposal · 28 December 2026.** This revision reconciles the supplied 14-epic proposal against the [source and package ledger](../strategy/evolution-execution-ledger.md). The [roadmap](../roadmap.md#release-priorities) owns release order. [Candidate integration](v2.7-release.md) owns the immediate decision. None of the later designs below are callable APIs.

## Master blueprint review

A developer should be able to add a feature to an existing .NET app, trace who handles it, change a DTO and recover a failed delivery. Each step should work independently. The strongest near-term evidence comes from running those steps against a packed consumer. The largest remaining uncertainty is whether a developer outside the project can diagnose mistakes faster with these tools.

**Accept** editable features, measured runtime improvements, registration evidence with explicit uncertainty and failure exercises. **Reduce** the proposed launch to the merged features plus conditional native delivery and focused safety checks. **Defer** a second dispatch engine, recipe upgrades and semantic verification to measured experiments. **Reject** an automatic architecture choice, a package quota, a bundled broker, implicit authorization and any release fallback that reintroduces MassTransit.

The supplied draft preceded several changes. The template and policy packages already exist on main. The draft branch removes the unpublished bridge. Its restored graph audit covers 80 projects plus the separately installed template. A three-node probe now exercises leader and majority loss. These results cover a disposable cluster, not arbitrary partitions. The older GitHub stream tag cannot identify this build. Refer to [broker evidence](../evidence/native-messaging.md), [dependency inventory](../evidence/native-dependencies.md) and the [release holds](../strategy/evolution-execution-ledger.md#release-holds-and-refresh-instructions).

## Decide what to fund

Use the [research ledger](../strategy/research-ledger.md) and [checked source register](../strategy/comparison-sources.md) before opening an implementation proposal. Prefer an existing framework, then an example or optional integration. A separate package needs a second consumer, support owner, tested removal and measurable advantage. Every new runtime dependency requires a graph and license review. Keep existing package targets in [compatibility](../compatibility.md).

The table gives engineering estimates, not deadlines. S means a bounded fixture or documentation change, M spans a tool and consumer, L changes multiple execution or compatibility contracts. Risk measures the cost of getting it wrong. No adopter score has been assigned without independent observations.

| Epic and disposition | Starting evidence and developer benefit | Next experiment, dependency and stop condition | Size / risk / earliest line |
| --- | --- | --- | --- |
| 01 Expand flow evidence | [Manifest v1](../adr/0003-flow-manifest.md) and CLI diff exist. Explain why a protected read changed. | Compare one closed request using explicit registration snapshots. A factory stays unknown. Stop if path churn changes results or inference blocks CI. | L / high / 2.8 |
| 02 Keep cached dispatch | [Mediator](../../src/AstraFlow.Mediator/AstraFlowMediator.cs) already caches delegates. Preserve scope and processor order. | Compare closed generated invocation with the warmed path under [ADR-0002](../adr/0002-generated-mediator.md). Stop for semantic drift, IDE cost or negligible end-to-end benefit. | L / high / 2.8 research |
| 03 Expand mapping review | [Constructor binding, patch and keyed sync](../mapping-upgrades.md) exist. Find contract drift before deployment. | Extend current plan comparison with required, excluded and unknown paths. Reject stale global caching of scoped rules. Stop on silent null conversion, partial writes hidden as atomic or provider-side query changes. | M / high / 2.8 |
| 04 Measure incremental generation | The [registration](../../src/AstraFlow.Generators/AstraFlowMediatorRegistrationGenerator.cs) and [metadata](../../src/AstraFlow.Generators/AstraFlowMapperMetadataGenerator.cs) generators select compilation-wide inputs. | Measure invalidation before moving discovery. Check aliases, partial types and referenced assemblies. Revert the prototype if output differs or a supported compiler cannot load it. | M / high / 2.7.x compatibility, 2.8 experiment |
| 05 Reduce recipe scope | [Feature kit](../feature-kit.md) already produces editable code. Make upgrades reviewable. | Start with temporary regeneration and diff. Exercise changed, missing and colliding files. Stop automatic changes on conflict. Require a second recipe author before any plugin format. | M / high / 2.8 |
| 06 Expand policy proof | [Revocation test](../../tests/AstraFlow.Authorization.Tests/AuthorizationTests.cs) covers cache and receipt replay. Help users locate short circuits. | Capture ordered registrations and test deny-after-hit, tenant isolation and uncertain writes. Never certify custom behavior from a name. | M / critical / 2.7 tests, 2.8 reports |
| 07 Keep native delivery conditional | [Transport](../../src/AstraFlow.Transport) and [EF outbox](../../src/AstraFlow.Outbox.EntityFrameworkCore) support different failure boundaries. | Require quarantine, recovery and provider evidence. Stop shipment on acknowledged lost work, stale ownership or unresolved API breaks. No bridge fallback. | L / critical / 2.7 candidate |
| 08 Expand failure exercises | [NativeCheckout](../../examples/NativeCheckout/Program.cs) composes nine packages. A private host tested actual database cleanup. | Reuse the broker scripts for a public HTTP and EF fixture. Verify rollback, retry, duplicate effects, drain and cleanup. Keep it a sample pending independent reuse. | M / high / 2.7 checks, 2.8 public fixture |
| 09 Reduce DDD to an example | The CLI already supports slices. Teach module ownership without requiring a framework. | Model Orders and Inventory with one DB and explicit contracts. Inject a cycle and illegal internal reference. Require source evidence before promoting an architecture diagnostic. | M / medium / 2.8 |
| 10 Keep security continuous | [Package checks](../../scripts/verify-native-dependencies.ps1) and access tests protect different boundaries. | Exercise untrusted paths, broker fields, tenant collisions and log redaction. Any secret or unauthorized return blocks the affected surface. | S per boundary / critical / every release |
| 11 Expand tracing selectively | [Telemetry](../observability.md) and delivery probes expose observations. | Join one stable declared operation to sampled spans. Test missing spans, disabled listeners and cardinality. Drop the join if it needs payloads or raw tenant keys. | M / high / 2.8–2.9 |
| 12 Defer typed clients | OpenAPI and existing generators already describe HTTP contracts. | Pin one TypeScript generator against a generated API. Test required vs nullable, GUIDs, dates, enums and problem responses. Admit Dart only after a separate consumer trial. | M / medium / 2.9 |
| 13 Defer read-only MCP | A misleading manifest would amplify agent errors. | After 01, compare diagnosis against CLI alone. Require local root constraints, authentication, output limits and no arbitrary file access. Stop if speed or precision fails to improve. | M / high / 2.9 research |
| 14 Keep upgrades visible | [Upgrade guide](../version-upgrade-guide.md) and clean installs expose packaging errors. | Restore the same application from published and candidate feeds separately. Diff generated output and remove optional packages. Stop on stale package provenance or incompatible persisted state. | M / high / every release |

## Release design by user task

| Area | 2.7.0 candidate | 2.7.x repair | 2.8.0 proposal | 2.9.0 research | 3.0+ only with migration evidence |
| --- | --- | --- | --- | --- | --- |
| Mediator and validation | First-move validation, cached runtime | Disposal, scope and cancellation defects | Closed-request comparison | Additional shapes if demanded | Revise contracts only where additive paths failed |
| Mapper and EF | Constructors, typed IDs, patch, sync, projection checks | Unsupported shape diagnostics | Coverage drift and JSON binding tests | More provider fixtures | Migrate proven breaking changes |
| Compiler and CLI | Existing generated output, doctor and explain | Loader and diagnostic repairs | Manifest experiment and incremental discovery | Runtime correlation, tool pilot | Schema support window |
| Templates and modules | Existing six presets and SDK starter | No-clobber regressions | Composed recipe and module proof | Client/worker integration samples | Public recipe format only with owners |
| Security and policies | Revocation, isolation, receipt ownership | Race and dependency fixes | Evidence-aware order reports | Provider combinations | No bundled identity service |
| Delivery and persistence | Native suite conditional on review | Wire, lease and retry fixes | Recovery runbooks by provider | Additional adapter only with lab | Separate durable replay evaluation |
| Assertions and testing | HTTP, streams, eventual results and worker probes | Reproduced assertion and fixture failures | Public failure scenarios | Cross-process trials | Preserve standalone test use |
| Observability and performance | Redacted scopes, limited measurements | Regressions on equal workloads | Trace join and cold/build costs | Operator diagnostics | UI only after independent demand |
| Docs, adoption and support | Published pins versus preview, rollback | Issue-driven corrections | Timed adoption and removal | Two independent operational trials | Support policy and migration tooling |

### First proposed 2.8 experiment

Use one existing authenticated read and its handler. Record an endpoint, closed request, handler, ordered behaviors and mapping pair with stable qualified identifiers. Each edge carries its evidence source, relative location, producer/schema version and confidence. Compare the same application twice, then swap authorization and cache. The first comparison must be empty across machines. The second must locate the changed order. Replace one registration with a factory and require an unknown result. Source scanning never executes the target. Runtime snapshots require explicit host participation.

Keep v1 readers intact. Prototype JSON and a source-located report before discussing SARIF or policy files. Test same short names, aliases, duplicate handlers, open generics, generated types, conditional modules, unrelated edits, Windows and Linux paths, schema mismatch and canary values. Count correct findings, false alarms and unknowns separately. The pilot fails if a dynamic edge receives a safety guarantee. [ADR-0004](../adr/0004-flow-evidence.md) remains a proposal.

### Comparable execution trials

Use a direct call, published 2.6, the candidate and an optional prototype with equal work. For requests vary typed/object dispatch, zero to ten behaviors, pre/post failures, nested calls, cancellation and parallel scopes. For streams include no enumeration, early exit and a fault after one item. Compare sequential notification dispatch separately from parallel strategies. Resolve dependencies per scope. Never retain a handler in a static table.

For mapping compare equal outputs on mutable, constructor, nullable and nested shapes plus 1,000 and 100,000 element collections. Test explicit null versus missing through JSON binding. Exercise duplicate keys and a failure after a mutation. Run real provider queries before describing translation. Handwritten and peer implementations need identical rules or an explicit non-comparable result.

Record commit, SDK/compiler/runtime, machine, power and GC settings, options, input, warmups, sample count, distributions, allocations and raw output. Measure cold, warm, no-op and single-file edits separately at 25, 100 and 400 declarations. Track generated bytes, stage invalidation and peak memory. Require a trimmed publish **and execution** for any AOT claim. Keep negative results. Broker comparisons additionally fix confirms, acknowledgement, topology, retry, concurrency and durability. See [methodology](../benchmarks.md).

## Support and stop rules

- **2.7.x** starts with a released-package reproducer. Preserve public API, schema, queue type and defaults. Emergency fixes may address one pillar. Use the same repair discipline for 2.8.x and 2.9.x.
- **2.8** starts with one closed request and one external consumer. Add a second project before promoting strict diagnostics. Regenerate edited templates into a temporary directory. No merge engine until conflict resolution demonstrably improves on a manual diff.
- **2.9** needs two independent deployment trials. Evaluate one additional provider at a time with migration, crash and rollback drills. Standard ASP.NET Core OpenAPI, existing caching/resilience libraries and OpenTelemetry exporters are the default alternatives. Reject a second network protocol or dashboard without evidence.
- **3.0+** requires a named breaking change, an approved ADR, conversion guidance, side-by-side trials and a support window. A workflow interpreter additionally requires deterministic histories, version migration, replay and compensation semantics. Persisted state transitions alone provide none of those guarantees.

## Adoption decision

Give independent developers the same brownfield feature, starter, protected read/write, stream and upgrade tasks. Record time to a passing test, files touched, wrong diagnoses, false positives, successful rollback and repeat use with consent. Compare against their normal toolchain. Keep only aggregate outcomes. Automated consumer runs demonstrate feasibility. Human adoption is pending.

Use [validation gates](../strategy/validation-matrix.md) for failure criteria, [decision history](../strategy/decision-log.md) for alternatives and [portfolio](../strategy/ecosystem-portfolio.md) for ownership. Reopen a deferred investment only with a reproducer or consumer, a smaller alternative, estimated ongoing cost and a removal plan.
