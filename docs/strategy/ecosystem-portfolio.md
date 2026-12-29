# AstraFlow Ecosystem Portfolio — Big Ambition, Disciplined Boundaries

> **Status as of 2026-12-28.** The current inventory separates source in [merged PR #131](https://github.com/seifmoustafa/AstraFlow/pull/131) from the [native messaging draft](https://github.com/seifmoustafa/AstraFlow/pull/132). See [package selection](../package-selection.md) for usage and [the roadmap](../roadmap.md) for sequencing.

## Strategic thesis

AstraFlow could become a broad .NET ecosystem because the **same developer pain** repeats in every project: writing reliable application flows, transporting data between boundaries, preventing mistakes, and understanding what the system is doing. But a long list of replacement packages is not a product strategy. The advantage must be **less code and fewer production surprises**, with clean dependency ownership.

**Principle: integrate mature infrastructure by default; build only differentiated reusable capabilities.** Commercial licensing is a possible opportunity but never sufficient justification to reimplement a security-sensitive or mature runtime engine.

## Current package boundaries

The [source projects](../../src) at [ded110d](https://github.com/seifmoustafa/AstraFlow/commit/ded110d) contain 33 package projects. The 16-package 2.6 baseline plus ten additions on main gives 26. The draft removes the unpublished Messaging.MassTransit adapter and adds eight projects. Messaging itself already exists on main. Count the nine native projects once and the optional EF integration separately. Source counts establish neither publication nor an adoption target.

Names below omit the `AstraFlow.` prefix. Each row identifies the review owner by responsibility. No additional package or maintainer appointment is approved by this table.

| Source status | Owner and consumer boundary | Target and removal test |
| --- | --- | --- |
| MERGED_NOT_RELEASED | Features wraps Mediator operations. Templates distributes editable starter content. CLI owns file generation and checks. | Features targets .NET 8/9/10. The template and tool use .NET 10. Remove tooling after generation and build the edited consumer. |
| MERGED_NOT_RELEASED | Authorization supplies explicit context and access checks. Caching owns process-local responses. Resilience owns request policies with host-supplied transaction and idempotency contracts. | .NET 8/9/10. Each references Contracts and DI abstractions independently. Remove any one and exercise remaining behavior and scopes. |
| MERGED_NOT_RELEASED | Assertions.Http extends Assertions. Testing.AspNetCore hosts real routes in tests via TestHost. | .NET 8/9/10 and .NET 10 respectively. Neither should appear in a production API dependency graph by default. |
| MERGED_NOT_RELEASED → ACTIVE_PR | Messaging owns message delivery contracts. Outbox.EntityFrameworkCore owns persistence and relay and now references Outbox too. The adapter on main is absent from the draft. | Messaging targets .NET 8/9/10. EF integration targets .NET 10. Run a broker-free store and a database-free publisher separately. |
| ACTIVE_PR | Bus depends on Messaging, Delivery, Messaging.Diagnostics and DI abstractions. Delivery classifies failures. Messaging.Diagnostics emits telemetry. Messaging.Testing captures test evidence. | .NET 8/9/10. Exercise scoped middleware without a broker. Keep Testing and the exporter choice outside Bus. |
| ACTIVE_PR | Transport alone references RabbitMQ.Client. Outbox owns durable state and delivery leases. Scheduling and Workflows independently depend on Outbox. | .NET 8/9/10. Run transport without EF and a state transition without RabbitMQ. Apply the [delivery gates](../adr/0005-native-delivery.md). |

The [meta-package](../../src/AstraFlow/AstraFlow.csproj) still references only Contracts, Mediator and Mapper. The [dependency check](../../scripts/verify-native-dependencies.ps1) screens for MassTransit. Separately inspect the packed graph for accidental EF, TestHost, broker or compiler dependencies in a core-only install.

## Proposed boundaries and alternatives

| Consumer need | Smallest owner and current verdict | Evidence needed to reconsider |
| --- | --- | --- |
| Consistent context, replay, transactions, validation | Expand existing policy tests and host recipes. Defer Context, Idempotency, generic EF and Validation packages. Keep FluentValidation optional. | A second host needs the same isolated contract, plus concurrency, migration and removal evidence. |
| Architecture recipes, CQRS, domain events, presets | CLI, Features and Templates own editable examples. Defer Kit, DomainEvents, a recipe framework and mandatory domain base types. | Repeated manual errors across independent teams after trying editable source. |
| Module boundaries, schema diffs, SARIF and agent queries | Diagnostics and CLI own versioned artifacts. Defer a stand-alone graph service, IDE or MCP package. | Two consumers need the same stable evidence, with explicit trust, path and redaction tests. |
| Client generation for TypeScript or Dart | Try a pinned OpenAPI generator against one endpoint in a sample. Defer a client SDK or protocol. | Consumer demand and reproducible nullability, problem details and breaking-schema tests. |
| Failure injection, trace correlation, test recipes | Extend existing Testing, Messaging.Testing, Assertions, samples and OpenTelemetry where supported. Defer a separate Failure Lab, dashboard or telemetry backend. | Demonstrate a repeatable cross-application failure that cannot be covered with existing probes or host tools. |
| Recurrence, durable orchestration, additional transports and webhooks | Evaluate host schedulers and protocol adapters. Keep one-shot scheduling and versioned transitions bounded. Defer BackgroundJobs, Webhooks, new providers and a replay engine. | Named operations owner, real infrastructure, migration, retention and outage tests per provider. |

## Historical portfolio map

These priorities predate the development kit. The source inventory above supersedes their implementation status. In particular, the earlier MassTransit integration suggestion explains an alternative on main. It is excluded from the native candidate.

The [development kit review](../plans/development-kit.md) ranks experiments by the problems they unblock. The priorities below describe individual opportunities. Value alone does not determine delivery order.

| Candidate | User's recurring problem | Preferred strategy | Hard failure mode | Promotion priority |
| --- | --- | --- | --- | --- |
| `AstraFlow.Templates` | First working feature requires manual assembly | Compare one API starter with the existing sample | Stale pins, secrets or broken generated projects | Candidate for distribution after pilot |
| `AstraFlow.Context` | API and worker disagree on caller or tenant | Test a host-owned scoped value before extracting a package | Trusting unverified identity or leaking scope | Candidate for isolation tests |
| `AstraFlow.Kit` | Repeated mistakes selecting stable packages | Compare a documented preset and starter first | Hidden behavior, dependency conflicts or lost compiler assets | Research after adoption proof |
| `AstraFlow.Caching` | Repeated read-query work | Adapter to IMemoryCache/HybridCache | Tenant bleed, stampedes, stale invalidation | Candidate, medium-high |
| `AstraFlow.Idempotency` | Duplicate payment/order/webhook command | Storage abstraction + atomic state transitions | Concurrent requests and crash-retry uncertainty | Candidate, high-value/high-risk |
| `AstraFlow.Authorization` | Cross-cutting handler access control | ASP.NET Authorization adapter or explicit policy | Wrong principal/context/scope, bypass | Candidate |
| `AstraFlow.EntityFrameworkCore` | Scoped transaction behavior | EF Core integration, not a new ORM | Nested transactions, ambient scopes, retries | Candidate |
| `AstraFlow.Outbox` | Publish after committed writes | Optional persistence and relay bridge | Delivery duplication, failure recovery | Research |
| `AstraFlow.Resilience` | Network/transient failure policies | Adapter to Polly/.NET resilience | Retrying a non-idempotent action | Candidate |
| `AstraFlow.BackgroundJobs` | Dispatch work later | Hangfire/Quartz/other adapter | Serialized sensitive payload, versioning | Research |
| `AstraFlow.DomainEvents` | Aggregate-to-application event transition | Explicit bridge | Events emitted before transaction commit | Candidate |
| `AstraFlow.Webhooks` | Reliable event delivery | Focused endpoint/client adapter | SSRF, replay, signing keys, retry storm | Research |
| `AstraFlow.Workflows` | Durable multi-step processes | Separate feasibility study | Ownership of state engine and ops burden | Research |
| `AstraFlow.Validation` | Validation needs | Continue FluentValidation integration | Duplicate rule engines and messages | **Do not clone** without new evidence |
| `AstraFlow.Messaging` | Cross-process messages | Adapters to established brokers/MassTransit | Pretend in-process mediator = durable bus | Research only |
| Identity/Auth | Sessions, OAuth/OIDC and easy setup | **Separate prospective product**, reuse .NET standards stack | Critical security maintenance | Separate research |
| Excel/serialization/ORM replacements | Other popular commercial software | Independent products if at all | Diluted scope and loss of focus | Outside AstraFlow |

### Idempotency candidate — do not confuse a cache with correctness

Before approving: define request fingerprint, tenant/user scope, atomic acquire/complete/fail transitions, timeout and recovery semantics, failure response replay policy, request changes and storage adapter guarantees. Test simultaneous requests, crashed owner, expired lease, replayed requests, non-replayable response, cancellation and idempotency-key disclosure. Avoid storing command payloads by default.

### Caching candidate — semantics before API

Use `IMemoryCache`/`HybridCache` instead of new storage. Clarify key partitioning, TTL, invalidation, tenant/user scoping, concurrency stampede protection and stale data. A cache behavior must never accidentally make mutation commands cacheable.

### Outbox candidate — no exactly-once promises

Outbox can improve reliability when storage and message enqueue share a transaction, but consumers must still be idempotent and duplicate deliveries possible. Requires clear persistence adapter, delivery lease/backoff, poison message handling and operational metrics. Do not ship with an application-wide database assumption.

## Separate authentication opportunity: possible AstraAuth

A developer-first .NET identity library with convenient provider configuration, strong integration testing and optional app adapters may be worth researching. But it needs a separate repository, package policy, maintenance ownership, vulnerability disclosure, threat model and security release cadence. Evaluate ASP.NET Core Identity and OpenIddict before inventing identity protocols. Better Auth's TypeScript experience is product inspiration, not a reason to port arbitrary code or assume its runtime contracts fit .NET. Reuse must comply with upstream licenses and notices.

A proposed design research packet should include: session management, passkeys, OAuth/OIDC providers, rate limits, CSRF/state/PKCE, MFA recovery, refresh rotation, audit hooks, migration and database adapters—**as research topics**, not v1 promises.

## Market and competitive research lanes

| Lane | Why investigate | Required verification |
| --- | --- | --- |
| Mediator commercial licensing | Low-friction alternative demand | Current MediatR packages, license eligibility/terms, migration friction |
| Mapping commercial licensing | Alternative value and lock-in | Current AutoMapper terms and migration path |
| Generated mapping leadership | Performance and compiler ergonomics | Mapster/Mapperly current docs, supported shapes, benchmark equivalence |
| FluentValidation/Polly | Integration users, not replacement hypothesis | Actual current open-source licensing and maintained APIs |
| Durable jobs/messaging | Operational ecosystem demand | Hangfire/Quartz/MassTransit/NServiceBus tradeoffs and support cost |
| Identity providers | Potential independent product | ASP.NET Identity, OpenIddict, Duende and Better Auth comparison |

Verify all licensing and release details at **decision time**; do not embed stale version or pricing assertions in a permanent roadmap.

## Admission gate: no feature without an accountable payoff

A candidate moves from Research → Candidate → Planned only when:
1. **Problem:** two distinct real application scenarios or credible independent demand recorded.
2. **Alternatives:** best existing .NET library/adapter and the simplest in-app solution evaluated.
3. **Differentiation:** measurable hours/bugs saved, safer invariant or compelling maintainability gain.
4. **Ownership:** named maintainer; release, security response and test support cost estimated.
5. **Isolation:** no optional provider/framework dependency leaks into `Contracts`, `Mediator` or `Mapper`.
6. **Correctness:** clear state model, concurrency/failure cases, secure defaults and diagnostics.
7. **Evidence:** clean sample consumer, package verification, compatibility and migration guidance.
8. **Exit:** cancellation criteria if adoption and quality expectations aren't met.

**Default decision:** defer. Building the best mapper/mediator is more valuable than maintaining ten superficial integrations.

For a pipeline package, document response, void and stream behavior separately, including how unsupported combinations fail. Show order, safe diagnostics, cancellation and failure tests, test doubles where useful, clean install, upgrade and removal. For storage or delivery, identify who owns recovery and run the [failure scenarios](../plans/development-kit.md#optional-integrations) against the intended infrastructure.

References: [North Star](north-star.md), [Evidence and gates](evidence-and-gates.md), [Research ledger](research-ledger.md).
