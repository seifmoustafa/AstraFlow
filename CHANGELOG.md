# Changelog

All notable AstraFlow changes are tracked here.

## [2.7.1] (Unreleased)

### Breaking Changes

None.

### Added

- New messaging package IDs for the bus, RabbitMQ transport and delivery policies. Existing assemblies and namespaces are unchanged.

### Changed

- Reuse a read-only empty header collection when creating message metadata without headers. Correlation and trace validation remain unchanged.
- Clarify package setup and migration guidance in the CLI and documentation.

### Fixed

- Pin generated starter projects to the CLI package version even when the assembly version stays unchanged across patches.
- Correct the published version shown in the package README.

### Deprecated

- `AstraFlow.Bus` is a compatibility package. Use `AstraFlow.Messaging.Bus`.
- `AstraFlow.Transport` is a compatibility package. Use `AstraFlow.Messaging.RabbitMQ`.
- `AstraFlow.Delivery` is a compatibility package. Use `AstraFlow.Messaging.Delivery`.

### Removed

None.

### Security

None.

## [2.7.0] - 2027-01-01

### Added

- Dispatch plain records through scoped operations with AstraFlow.Features. Use SendBatchAsync for ordered requests with cancellation.
- Start an API with AstraFlow.Templates. Generate Minimal API, controller, worker and library projects, or add single-file and CRUD operations to existing projects.
- Inspect request and handler candidates with `astraflow doctor` and `astraflow explain`. Check generated files and recover missing files without overwriting edits.
- Configure request context, request and stream access checks, and item filtering with AstraFlow.Authorization.
- Cache partitioned responses and invalidate entries with AstraFlow.Caching.
- Apply deadlines, retries, exception handling and host-owned transaction and idempotency policies with AstraFlow.Resilience.
- Publish typed messages with bounded headers and correlation through AstraFlow.Messaging. Register scoped consumers, middleware and retry policies through AstraFlow.Bus and AstraFlow.Delivery.
- Route confirmed RabbitMQ publications through direct, topic or fanout exchanges with optional quorum queues in AstraFlow.Transport.
- Stage outgoing deliveries, schedule work and apply versioned state transitions using AstraFlow.Outbox, AstraFlow.Scheduling and AstraFlow.Workflows.
- Inspect local health and metrics through AstraFlow.Messaging.Diagnostics. Inject faults and await outcomes with AstraFlow.Messaging.Testing.
- Persist messages, deduplicate deliveries and relay pending work with AstraFlow.Outbox.EntityFrameworkCore.
- Assert JSON responses and problem details with AstraFlow.Assertions.Http. Exercise real routing with AstraFlow.Testing.AspNetCore.
- Verify eventual outcomes, result adapters, notification order, pipeline execution and rollback-only database tests.
- Map constructors explicitly, convert typed identifiers, apply partial updates, synchronize keyed collections and check mapping and projection coverage.
- Preview and create a .NET 10 API and tests with `astraflow feature add`. Review request and validator limits separately with `astraflow feature inspect`.
- Generate request mappings for explicitly supplied optional primary constructor parameters. Compare convention plans with `MappingPlanDiff.Compare`.
- Exercise real request scopes through `FeatureTestHarness`, compare validation property sets and check stream prefixes with `StartWithAsync`.
- Run a native messaging sample in memory or opt into a local RabbitMQ broker.
- Opt into FluentValidation for mediator streams with `AddAstraFlowStreamValidation()`. Invalid requests fail on the first move before the handler runs.
- Measure stream duration, item counts and outcomes with `AddAstraFlowStreamTelemetry()`.
- Test streams with `StreamPipelineTestHarness<TRequest, TResponse>` and inspect declarations with `astraflow inspect streams`.
- Try a validated, mapped NDJSON order export in the ASP.NET Core sample.

### Changed

- Explicit object mapping checks rules without allocating a query per item. Array inputs preallocate the destination list, and successful projection lookups avoid temporary match arrays.
- Generated mappings can preserve nulls when explicit converters handle nested objects and typed IDs. An exact nullable converter still takes precedence.
- Warn at registration when a built-in cache or idempotency replay can return a response before its authorization gate.
- Exercise cancellation, redelivery and durable duplicate detection with the RabbitMQ recovery example.
- Mediator dispatch reuses handler and behavior arrays supplied by dependency injection. Request, stream and notification dispatch avoid redundant copies while keeping registration order.
- The CLI includes plain-record features in `doctor` and `explain`. Review missing or ambiguous registration candidates alongside request handlers.
- Generated Minimal API and MVC tests share startup code with the application. Route and service changes now reach the HTTP tests.
- Mapper generator diagnostics identify converter types that generated code cannot access.

### Fixed

- The EF outbox relay now returns `LeaseLost` when it observes an expired claim before publication or settlement, preserving the row and its failure budget for recovery.
- Keep ordinary and parameterized projection lookups separate so a missing ordinary projection returns false from `TryGet` instead of throwing an invalid cast.
- Keep converted constructor values when a writable property has the same name.
- Reject slice names that would collide with generated C# types before writing files.
- Preserve a feature factory that the host registered before adding the feature.
- Discard cache fills cancelled during the storage decision.
- Reject malformed response bytes in JSON assertions instead of comparing replacement characters.
- Prevent new outbox arrivals from continually delaying due retries and expired leases.
- Preserve the retry budget when a transport cancels publication independently of the worker.

### Breaking Changes

- None.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.6.0] - 2026-12-27

### Breaking Changes

- None.

### Added

- Resolve assertion receiver types from unambiguous built project references without executing inspected code.
- Add formatted failure reasons to nullable `BeOneOf` and `NotBeOneOf` calls with an array.
- Add `AllowUnmappedSource` to acknowledge an unused property on a single convention map. The plan records the omission as an informational finding.

### Changed

- Report tied included or flattened source paths as `AFC003` instead of selecting the first match. Use an explicit member mapping to resolve the tie.
- Distinguish enum values in assertion failures, including flags and unnamed values.

### Fixed

- Restore analyzer and generator loading on SDK 10.0.400 and align dependency injection references with the published 2.5.0 baseline.
- Count successfully mapped nested source paths as used in strict convention maps. Report ambiguous included and unflattened matches with `AFC003`.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.5.0] - 2026-12-26

### Breaking Changes

- None.

### Added

- Add time-bounded async-enumerable completion and exception assertions on .NET 8+ targets, with cooperative cancellation and observed late faults.
- Add partial versioned Diagnostics flow-manifest snapshots and saved-manifest semantic diffs through AstraFlow.Cli.

### Changed

- None.

### Fixed

- Align bundled package installation and project-reference examples with the current AstraFlow family version; verify version pins in every packed package.

### Deprecated

- None.

### Removed

- None.

### Security

- Update the Diagnostics JSON dependency to 10.0.16 to address upstream security advisories.

## [2.4.7] - 2026-11-18

### Breaking Changes

- None.

### Added

- None.

### Changed

- Make `astraflow scan` parse C# namespace/API references and declared package references in project, props, and targets files.
- Sort migration scan findings consistently for JSON and Markdown reports.

### Fixed

- Ignore legacy package names that appear only in comments, string literals, or negative assertion search text.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.6] - 2026-11-18

### Breaking Changes

- None.

### Added

- Add formatted failure context to non-nullable BeGreaterThanOrEqualTo comparisons.
- Add null and non-null checks to dictionary assertion chains.

### Changed

- None.

### Fixed

- None.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.5] - 2026-11-18

### Breaking Changes

- None.

### Added

- Add formatted failure context to string prefix checks, finite-timeout regex checks, nullable equality and inclusive comparisons, reference identity checks, and GUID inequality checks.
- Support nullable-to-nullable `Be(T?)` equality, including matching null to null.

### Changed

- None.

### Fixed

- None.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.4] - 2026-11-17

### Breaking Changes

- None.

### Added

- Add formatted failure-context overloads for type identity, numeric comparisons, collection and dictionary count/containment/prefix/single-item checks, dictionary key exclusion, predicate matching, and synchronous/asynchronous exception assertions; add case-insensitive string `NotContainEquivalentOf`.

### Changed

- None.

### Fixed

- None.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.3] - 2026-11-16

### Breaking Changes

- None.

### Added

- Add `BooleanAssertions.Be(bool)` and formatted failure-context overloads for null/presence, non-whitespace, negative string/sequence containment, and positive dictionary-key assertions.

### Changed

- None.

### Fixed

- Fix nullable-flow analysis in assertion reason formatting for `netstandard2.0`, preventing CS8602 build errors.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.2] - 2026-11-16

### Breaking Changes

- None.

### Added

- Add formatted reason/context overloads for common boolean, value, string, collection, dictionary, GUID, and throw assertions.
- Add explicit typed result access for runtime type and assignability assertions, dictionary value access after `ContainKey`, and missing negative/type collection checks used during migration.
- Add collection equivalency overloads for params and collection-expression call sites, plus `WithStrictOrdering()`.
- Add compile-tested migration examples for common fluent assertion patterns.

### Changed

- Refresh assertion and generator package documentation and correct the 2.4.1 publication guidance.

### Fixed

- None.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.1] - 2026-11-15

### Breaking Changes

- None.

### Added

- Add formatted failure context to non-nullable `BeGreaterThanOrEqualTo` comparisons.
- Add null and non-null checks to dictionary assertion chains.

### Changed

- None.

### Fixed

- Use an absolute raw GitHub image URL so the package README banner renders on NuGet.org.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## [2.4.0] - 2026-11-15

### Breaking Changes

- None.

### Added

- Add temporal ordering, inclusive precision, kind, offset, and duration-sign assertions, with date-only and time-only support on modern targets.

- Add absolute-tolerance numeric assertions and floating-point NaN and finite checks.

- Add typed nullable-value assertions for presence, equality, comparison, ranges, membership, enum definition and flags, GUID emptiness, nullable numeric precision/sign/classification, and nullable temporal ordering/precision.

- Add stream capability and seekable metadata assertions that inspect state without reading, seeking, changing position, or disposing the stream.
- Add exact byte-content stream assertions with bounded-memory reads, value-safe failures, and restoration of seekable stream positions.
- Add collection subset and intersection assertions, inclusive count bounds, and null-item checks with one-pass inputs and value-safe failures.
- Add exact-runtime-type and assignability checks over collection items, typed chaining for generic all-item checks, and runtime-type overloads with one-pass enumeration.
- Add indexed sequence-item assertions that return the verified item and avoid re-enumerating lazy inputs.
- Add immediate predecessor and successor assertions that use default equality, inspect the first matching pivot in one pass, dispose enumerators, and omit compared values from failures.
- Add ordered collection prefix and suffix assertions with optional equality comparers, one-pass inputs, and value-safe failures.
- Add enumerable expected-sequence overloads and negative ordered/consecutive-containment checks with one-pass enumeration, duplicate-aware matching, and safe failures.
- Add ascending and descending sequence-order checks by a selected key, evaluating each key once and accepting an optional comparer.
- Add structural-equivalency membership, negative membership, and all-item sequence checks with per-call options, matched-item access, one-pass outer enumeration, and shared snapshots for nested one-shot collections.

- Add finite-timeout completion and non-completion checks for async actions and functions, with cancellation limited to the assertion wait and result access for async functions.

- Add typed exception checks for exact and assignable runtime types, immediate inner exception presence/type/message checks, and chainable inspection of nested exceptions.
- Add synchronous and asynchronous `ArgumentException` parameter-name checks with ordinal case-insensitive matching and value-safe failures.
- Add bounded completion and non-completion assertions over existing generic and non-generic task completion sources, including generic result capture and assertion-only cancellation.
- Add deferred action, function, async `Task`, and lazy-sequence authoring helpers for subject methods and expected-exception assertions, with one-pass iterator disposal; subject `ValueTask` adapters are available on `net8.0` and later.
- Add compile-checked typed property-value selection for reference subjects, including nested paths and single getter evaluation.

- Add strict positive and negative checks for the eight standard signed and unsigned integer types.

- Add strict positive and negative checks for `float`, `double`, and `decimal`; floating-point NaN satisfies neither sign check.

- Add null-aware sequence checks, count relations, ascending and descending order, unique and multiset matching, per-item actions, and consecutive-item checks with at-most-once subject enumeration.

- Add dictionary and key-value-pair sequence checks for empty state, comparer-aware key batches, value batches, same-count checks, and count thresholds.
- Add order-independent dictionary mapping equality and inequality checks with default key/value comparers, one-pass expected entries, duplicate-key validation, and value-safe failure messages.
- Add complete dictionary assertions through ordinary `Should()` calls for read-only dictionary and key-value-pair sequence subjects, including comparer-aware lookups, mapping equality, count checks, and value-safe diagnostics.
- Add exact runtime `Type` equality and negative dictionary entry checks by key/value pair or single-pass predicate, with value-safe failures.

- Add structural object-graph equality and inequality for expected public-property shapes, ordered or optionally order-independent sequences, and dictionaries, with cycle tracking, safe mismatch paths, per-call name and nested-path exclusions, type-wide and path-specific comparers, and a bounded depth option.

- Add ordinal negative string checks, explicit comparison modes, length checks, wildcard and timeout-bounded regex matching, object predicates, and negative enum-definition checks.
- Add explicit assertion scopes that aggregate checked synchronous and asynchronous assertion failures, with nested-scope forwarding and safe combined messages.
- Add asynchronous sequence assertions for empty state, count, value/predicate membership, per-item constraints and callbacks, uniqueness and duplicate-aware multiset checks, positive and negative ordered/consecutive matching, single-item capture, ordered equality, and expected producer exceptions on .NET 8 and later targets, with cancellation forwarding and async-enumerator disposal.

- Add the first clean-room `AstraFlow.Assertions` package foundation for value, string, collection, type, and sync/async exception assertions, with no production package dependencies.
- Add predicate and multiple-item sequence membership, key lookup on key-value-pair sequences, and ordinal wildcard checks for synchronous and asynchronous exception messages.
- Add safe captured-exception inspection with exact/assignable type checks, generic and runtime-type inner-exception chaining, inner-message matching, and single-invocation positive/negative predicates.
- Add namespace-aware XML document and element assertions for roots, direct children, attributes, attribute values, text values, and deep equivalency with value-safe failures.
- Add non-consuming XML reader cursor assertions for current read state, node type, depth, and namespace-aware expanded name.
- Add non-consuming HTTP response status and response/content-header assertions with exact value checks and value-safe failures.
- Add opt-in public instance-field comparison to object-graph equivalency, preserving property behavior and per-call exclusions.
- Add path-based member selection to object-graph equivalency; selected values retain structural comparison, and nonexistent expected paths fail explicitly.
- Add metadata-only type assertions for inheritance, interfaces, sealed/abstract/static shape, public properties, method overloads, and constructors.
- Add asynchronous HTTP response text assertions for exact body equality and ordinal substring presence/absence, with safe failures and explicit read/buffer semantics.
- Add assembly assertions for dependency boundaries and declared types by exact full name or runtime type identity.
- Add explicit event monitoring for standard and custom event delegates, with raise/count/order and property-change assertions, arbitrary payload capture, thread-safe occurrence snapshots, payload-safe failures, and reverse-order unsubscription on disposal.
- Add single-run synchronous and asynchronous delegate and subject-method timing that returns `TimeSpan` and propagates operation failures unchanged.
- Expand stream assertions with read-only/write-only modes, negative length/position checks, and `BufferedStream` size checks while preserving non-consuming behavior.
- Add a read-only CLI analysis report for fluent assertion migration candidates, with Roslyn symbol checks, relative locations, method names, safe suggestions, and incomplete-context notices; existing single-target package compile metadata can be read without executing the project, and verified ordinal string equality mappings are separated from manual findings.
- Add empty/null string assertions, exact runtime-type checks for sequence objects, and reason text for equality failures.
- Add ordered subsequence assertions, `And` chaining, and `Which`/`Subject` access for captured items and exceptions.
- Add sync and async assertion entry points for value-returning functions, and reference-identity checks on sequence and dictionary results.
- Expand executable generated mapping to inherited source properties, `Guid`/date scalars, safe nullable value flows, record/primary-constructor destinations, and public init-only properties assigned through object initializers.

### Changed

- Migrate AstraFlow's test projects to the runner-neutral `AstraFlow.Assertions` package.

### Fixed

- Cover collection-like structs, empty and null strings, key-value-pair sequences, and asynchronous exception message chaining found during the internal consumer migration.

### Deprecated

- None.

### Removed

- None.

### Security

- Keep assertion failure messages from rendering arbitrary object values, string contents, GUID values, or exception message contents by default.

## [2.3.0] - 2026-11-10

### Breaking Changes

- None.

### Added

- Add target-specific, version-controlled public API baselines for all documented library packages.
- Fail CI when public XML documentation member IDs differ from their reviewed baselines.
- Add regression tests for baseline drift detection and Obsolete replacement guidance.
- Require release changelog entries to classify breaking changes, additions, changes, fixes, deprecations, removals, and security work.
- Run published-package API compatibility and previous-version upgrade smoke checks in pull request CI.
- Add relational request/handler/response Mermaid graphs, pipeline and notification views, Canvas JSON export for handlers, notifications, mappings, and projections, graph-file output, and module/feature grouping to `AstraFlow.Cli`.
- Generate direct collection projections for enumerable scalar elements and flat class elements with safe property mappings.
- Add `[AstraValueConverter]` declarations for validated static scalar conversion methods in generated mappings.
- Add explicit polymorphic collection mappings with declared subtype dispatch and a fail-fast fallback for unknown subtypes.
- Add a version and upgrade guide comparing the `1.13.0`, `2.2.0`, and `2.3.0` lines, with consumer impact, package boundaries, migration scope, and verification limits.

### Changed

- Update API governance, release branch, support window, and API review guidance for the v2.3.0 governance release.
- Advance package source metadata to 2.3.0.

### Fixed

- Escape Mermaid cluster identifiers independently from graph nodes, and emit readable JSON generic signatures and escaped Markdown table cells.

### Deprecated

- None.

### Removed

- None.

### Security

- None.

## 2.2.0

- Enable `CI=true` and verify repeat package hashes and packaged SourceLink metadata before release.
- Add an SPDX SBOM and GitHub OIDC/Sigstore provenance for release package artifacts.
- Replace implicit unsigned tag creation with an identity-checked, keyless Sigstore/gitsign signed tag before GitHub Release creation.
- Review dependency changes for high and critical vulnerabilities; enable weekly NuGet and GitHub Actions update proposals.
- Verify each published NuGet package's repository signature after Trusted Publishing completes.
- Document security advisory reporting, recommended branch protection, artifact verification, and maintainer-controlled GitHub settings.

## 2.1.0

- v2.1.0 source is merged and a GitHub Release exists. NuGet publication has not been verified, so this version is not listed as published in the compatibility table.
- Adds opt-in `[AstraGenerateMapping]` partial methods that emit direct typed assignments for a conservative scalar-property subset; unsupported and sensitive-name declarations report `AFM001`.

## 2.0.0

### Added

- Added `AstraFlow.Security`, a shared secure governance package with sensitive-name classification and value redaction policy primitives.
- Added default sensitive-name taxonomy coverage for passwords, secrets, tokens, API keys, credentials, connection strings, hashes, salts, and recovery codes.
- Added tests for sensitive-name classification, value redaction, custom taxonomy, and custom redaction replacement.

### Changed

- Updated `AstraFlow.OpenTelemetry` so `AstraFlowDefaultTelemetryRedactor` uses the shared redaction policy.
- Updated `AstraFlow.Mapper.Conventions` so convention sensitive-member defaults use the shared sensitive-name taxonomy.
- Updated package scripts, install verification, API compatibility verification, upgrade smoke package lists, and GitHub workflows to include `AstraFlow.Security`.

### Fixed

- None.

## 1.13.1

### Added

- Added compile-checked host compatibility samples for console, worker, class library, test project, and shared contracts/client project layouts.
- Added a compile-checked migration cookbook sample that demonstrates AstraFlow mediator and mapper upgrade flows.
- Added `scripts/verify-sample-builds.ps1` and publish workflow coverage so samples are an explicit release gate.
- Added Microsoft.Extensions.DependencyInjection scoped consumer coverage for the combined AstraFlow registration path.
- Added package deprecation and versioned documentation strategy guidance.

### Changed

- Updated package metadata, compatibility guidance, migration cookbook guidance, publishing guidance, and README package snippets for `1.13.1`.
- Updated public API compatibility and upgrade smoke baselines to compare against the published `1.13.0` line.
- Updated roadmap status to mark the v1.13 compatibility, migration, and consumer confidence lane complete through `1.13.1`.

## 1.13.0

### Added

- Added `scripts/verify-api-compatibility.ps1` to compare public XML documentation member IDs against the previous published package version.
- Added `scripts/verify-upgrade-smoke.ps1` to build a clean previous-version consumer, upgrade it to locally packed current packages, and run the same smoke flow.
- Added publish workflow gates for public API compatibility and previous-version upgrade smoke verification.
- Added API governance and migration cookbook documentation.

### Changed

- Updated package metadata, compatibility guidance, package selection guidance, release checklist, and README links for `1.13.0`.
- Updated roadmap status to mark the v1.13 compatibility, migration, and consumer confidence lane complete.

### Fixed

- Fixed stale analyzer guide roadmap text that described ASP.NET Core and FluentValidation integration as `1.12.0` scope instead of `1.11.0`.

## 1.12.0

### Added

- Added `AstraFlow.OpenTelemetry`, a dependency-light observability package built on `ActivitySource` and `Meter`.
- Added request and void-request telemetry pipeline behaviors.
- Added notification publish telemetry through `AstraFlowTelemetryPublisher`.
- Added stable telemetry names for activities and metrics.
- Added request duration, request failure, notification duration, notification failure, and validation finding metrics.
- Added telemetry disable and activity sampling switches.
- Added redaction primitives and safe defaults that avoid request payloads, DTO payloads, and high-cardinality type tags by default.
- Added mapper/projection validation telemetry helpers.
- Added OpenTelemetry tests for activities, metrics, redaction defaults, disable switches, sampling, notification telemetry, and validation finding metrics.

### Changed

- Updated package metadata, package selection guidance, release docs, CI, publish workflow, package scripts, and clean-install verification for `1.12.0`.
- Updated roadmap status to mark the v1.12 observability lane complete.

### Fixed

- None.

## 1.11.0

### Added

- Added `AstraFlow.AspNetCore` for minimal API helpers, controller helpers, endpoint filters, problem-details mapping, redacted diagnostics endpoints, and health summaries.
- Added `AstraFlow.FluentValidation` for response and void request validation pipeline behaviors.
- Added aggregate validation errors, fail-fast validation, a localization hook, validation diagnostics, and grouped problem-details error export.
- Added framework-neutral validation assertions in `AstraFlow.Testing`.
- Added ASP.NET Core and FluentValidation test projects covering the v1.11 integration gates.

### Changed

- Updated the ASP.NET Core sample to use the new integration package and diagnostics/health endpoints.
- Updated package metadata, package selection guidance, release docs, and roadmap status for `1.11.0`.
- Updated package scripts and clean-install verification to pack and install `AstraFlow.AspNetCore` and `AstraFlow.FluentValidation`.

### Fixed

- Fixed validation behavior so each FluentValidation validator receives a fresh validation context, preventing prior failures from leaking into later validator results.

## 1.10.0

### Added

- Added `AstraFlow.Cli`, a .NET tool package that installs the `astraflow` command.
- Added `astraflow inspect [path]` plus handler, notification, mapping, and projection inspection categories.
- Added `astraflow validate`, `astraflow report`, `astraflow diff`, `astraflow graph`, and `astraflow scan`.
- Added JSON, Markdown, SARIF, Mermaid, DOT, and text output paths for CLI workflows.
- Added migration candidate scanning for mediator and mapping references.
- Added CLI command tests covering reports, validation, SARIF, diffing, graph output, migration scanning, and process smoke execution.

### Changed

- Updated release-facing documentation, package metadata, package selection guidance, roadmap status, and release guidance for `1.10.0`.
- Updated package verification scripts to pack `AstraFlow.Cli` and verify clean local .NET tool installation.

### Fixed

- Fixed getting-started step numbering around validation and diagnostics setup.

## 1.9.0

### Added

- Added `AstraFlow.Benchmarks`, a non-packable BenchmarkDotNet project covering mediator request dispatch, cold start, service registration, pipeline depth, notification fan-out, object mapping, collection mapping, projection lookup, and generated mapper metadata lookup.
- Added benchmark smoke mode with allocation capture for release and CI verification.
- Added an on-demand benchmark workflow and `scripts/run-benchmarks.ps1` helper.
- Added benchmark methodology, environment template, and claim policy documentation.

### Changed

- Updated release-facing documentation, package metadata, and roadmap status for `1.9.0`.

### Fixed

- None.

## 1.8.4

### Added

- Added generated mapper and projection metadata through `AstraFlow.Generators`.
- Added `IGeneratedMapperMetadataProvider`, `GeneratedMapperMetadata`, `GeneratedMappingRuleMetadata`, and `GeneratedProjectionMetadata`.
- Added generated `AddAstraFlowGeneratedMapperMetadata()` and `GetAstraFlowGeneratedMapperMetadata()` helpers.
- Added generator tests for mapping rule metadata, declared-rule flags, projection metadata, named projection flags, parameterized projections, empty projects, and unsupported mapper shapes.

### Changed

- Updated release-facing documentation, package metadata, and roadmap status for `1.8.4`.
- Kept runtime mapper/projection scanning as the fallback path while adding compile-time metadata for diagnostics, CLI, AOT, and future optimization.

### Fixed

- None.

## 1.8.3

### Added

- Added the new `AstraFlow.Generators` compiler package.
- Added deterministic generated mediator component registration through `AddAstraFlowGeneratedMediatorRegistrations`.
- Generated registrations cover closed request handlers, notification handlers, stream handlers, request processors, post-processors, exception actions, and exception handlers.
- Added generator tests for deterministic output, empty projects, open generic skipping, and inaccessible nested component skipping.

### Changed

- Kept runtime mediator scanning available as the fallback path while adding the generated registration foundation.
- Updated clean install verification, packaging scripts, CI asset checks, and release documentation for ten packages.

### Fixed

- None.

## 1.8.2

### Added

- Added mapper and projection analyzer warnings `AFAN0201`, `AFAN0202`, and `AFAN0301` through `AFAN0304`.
- Added undeclared mapping rule diagnostics for concrete `IObjectMappingRule` implementations that do not expose `IDeclaredObjectMappingRule` mapping pairs.
- Added reverse convention mapping sensitive-write diagnostics for `ReverseMap` calls that target destination types with password, token, key, credential, or secret-style members.
- Added raw public ID projection diagnostics for `IProjection<TSource, TDestination>` destination types that expose `Guid` `PublicId` members.
- Added mapper-call-inside-query diagnostics for `IMapper.Map` calls inside `IQueryable` or projection expressions.
- Added custom projection method diagnostics for user methods called inside projection expressions.
- Added complex projection capture diagnostics for non-scalar instance fields captured inside projection expressions.

### Changed

- Release-facing documentation now points current package install examples at `1.8.2`.
- Marked `v1.8.2` mapper and projection analyzer work as complete in the roadmap and future ideas bank.
- Analyzer documentation now lists the mapper and projection rule catalog, recommended fixes, and static-analysis limits.

### Fixed

- None.

### Docs

- Expanded analyzer, package selection, API reference, roadmap, future ideas, and release guidance for mapper and projection analyzers.

### Tests

- Added analyzer tests for undeclared mapping rules, reverse sensitive writes, raw public ID projection shapes, mapper calls inside queryable lambdas, custom projection methods, and complex projection captures.

### Packaging

- Updated package metadata and release notes for `1.8.2`.

### Breaking changes

- None.

## 1.8.1

### Added

- Added mediator analyzer warnings `AFAN0101` through `AFAN0105`.
- Added missing request handler diagnostics for concrete `IRequest` and `IRequest<TResponse>` types without matching handlers in the current compilation.
- Added duplicate request handler diagnostics for multiple concrete handlers of the same closed handler contract.
- Added ambiguous request contract diagnostics for requests that implement multiple AstraFlow request contracts.
- Added missing stream handler diagnostics for concrete `IStreamRequest<TResponse>` types without matching stream handlers.
- Added singleton handler lifetime diagnostics for `AddSingleton` registrations that include concrete AstraFlow request or stream handlers.

### Changed

- Release-facing documentation now points current package install examples at `1.8.1`.
- Marked `v1.8.1` mediator analyzer work as complete in the roadmap and future ideas bank.
- Analyzer documentation now lists the mediator rule catalog and recommended fixes.

### Fixed

- None.

### Docs

- Expanded analyzer, package selection, API reference, roadmap, future ideas, and release guidance for the first mediator analyzer rule set.

### Tests

- Added analyzer tests for handled requests, missing handlers, duplicate handlers, ambiguous request contracts, missing stream handlers, and singleton handler registrations.

### Packaging

- Updated package metadata and release notes for `1.8.1`.

### Breaking changes

- None.

## 1.8.0

### Added

- Added `AstraFlow.Analyzers` package foundation.
- Added stable analyzer rule ID constants, categories, severity metadata, and descriptor catalog.
- Added `AFAN0001` as a disabled-by-default infrastructure marker descriptor for analyzer package verification.
- Added analyzer test infrastructure using Roslyn compilation and analyzer execution APIs.
- Added analyzer documentation with rule ID policy, severity policy, suppression guidance, and a rule documentation template.

### Changed

- Release-facing documentation now points current package install examples at `1.8.0`.
- Marked the roadmap's next lane as `v1.8.0` analyzer foundation work.
- Clean package install verification now includes `AstraFlow.Analyzers`.

### Fixed

- None.

### Docs

- Added `docs/analyzers.md`.
- Updated package selection, compatibility, release, and publishing guidance for the analyzer package.

### Tests

- Added analyzer foundation tests for rule catalog stability, supported descriptors, and no-op source analysis.

### Packaging

- Added analyzer package packing and CI/publish package asset verification.

### Breaking changes

- None.

## 1.7.2

### Added

- Added projection plan parameter type assertions in `AstraFlow.Testing`.
- Added sensitive and non-sensitive projection parameter assertions for deterministic projection plan tests.

### Changed

- Release-facing documentation now points current package install examples at `1.7.2`.
- Marked the `v1.7.x` stabilization lane with the `1.7.2` projection parameter assertion patch.

### Fixed

- Fixed clean package install verification so target-framework smoke projects are retargeted directly instead of depending on SDK template framework options.
- Fixed clean package install verification temp project names to avoid Windows path-length-sensitive build failures.

### Docs

- Expanded testing, projections, API reference, and release documentation for projection parameter assertions.

### Tests

- Added `AstraFlow.Testing` coverage for projection plan parameter type and sensitivity assertion paths.

### Packaging

- Updated package metadata and release-facing version references for `1.7.2`.

### Breaking changes

- None.

## 1.7.1

### Added

- Added `ProjectionPlanAssertions` in `AstraFlow.Testing` for deterministic projection plan tests.
- Added helpers for locating projection plans, parameterized projection plans, projection parameters, projection member decisions, projection plan findings, and clean projection plans.

### Changed

- Release-facing documentation now points current package install examples at `1.7.1`.
- Marked the `v1.7.x` stabilization lane with the `1.7.1` projection testing helper patch.

### Fixed

- None.

### Docs

- Expanded testing and API reference documentation for projection plan assertions.

### Tests

- Added `AstraFlow.Testing` coverage for projection plan assertion success and failure paths.

### Packaging

- Updated package metadata and release-facing version references for `1.7.1`.

### Breaking changes

- None.

## 1.7.0

### Added

- Added explicit `IParameterizedProjection<TSource, TDestination, TParameters>` support for tenant, user, culture, current-time, and other parameterized read-model scenarios.
- Added `INamedParameterizedProjection<TSource, TDestination, TParameters>` and `IParameterizedProjectionRegistry` for named and unnamed parameterized projection lookup.
- Added `ProjectWith` overloads that bind parameter objects into provider-visible projection expressions without executing queries.
- Added deterministic projection plan export through `IProjectionPlanProvider` and `ProjectionPlan`.
- Added parameter metadata to projection registrations and plans.
- Added `AFP106` diagnostics for raw public ID projection risks.
- Added `AFP107` diagnostics for secure ID infrastructure calls inside query projection expressions.
- Added EF Core parameterized projection translation validation.
- Added EF Core provider metadata through `EfCoreProjectionValidationReport.ProviderName` and `ValidatedProjectionCount`.
- Added `AFPEF002` for unmapped EF entity sources and `AFPEF003` for missing parameter samples during EF provider validation.

### Changed

- Projection duplicate validation now includes parameter object type when grouping parameterized projections.
- EF Core projection validation can accept sample parameter objects for provider translation checks.
- Release-facing documentation now points current package install examples at `1.7.0`.

### Fixed

- None.

### Docs

- Expanded projection, EF Core, API reference, package selection, compatibility, and release documentation for `1.7.0`.
- Added `v1.7.x` stabilization lane to the roadmap.

### Tests

- Added projection tests for parameterized projection application, registry lookup, projection plan export, raw public ID diagnostics, and secure ID projection diagnostics.
- Added EF Core tests for provider metadata, unmapped entity findings, parameterized projection translation, missing parameter samples, and supplied parameter samples.

### Packaging

- Updated package metadata and release-facing version references for `1.7.0`.

### Breaking changes

- None.

## 1.6.2

### Added

- Added explicit `IncludeBase<TBaseSource, TBaseDestination>()` support for convention inheritance mapping.
- Added explicit `IncludeDerived<TDerivedSource, TDerivedDestination>()` support for polymorphic convention dispatch.
- Added `AFC017` diagnostics for included base mapping pairs.
- Added `AFC018` diagnostics for included derived mapping pairs.
- Added `AFC019` diagnostics for derived mappings that can be selected through polymorphic dispatch.
- Added a `v1.6.2` inheritance and polymorphism design note.

### Changed

- Convention mapping resolution can now select an explicitly included derived mapping when mapping a derived source instance into an assignable base destination type.

### Fixed

- None.

### Docs

- Expanded convention mapping and API reference documentation for inheritance and polymorphic mapping.

### Tests

- Added tests for `IncludeBase`, `IncludeDerived`, polymorphic dispatch, and non-polymorphic behavior when derived mappings are not explicitly included.

### Packaging

- Updated package metadata and release-facing version references for `1.6.2`.

### Breaking changes

- None.

## 1.6.1

### Added

- Added explicit convention value transformers through `AddValueTransformer`.
- Added per-pair `BeforeMap` hooks for convention mapping.
- Added per-pair `AfterMap` hooks for convention mapping.
- Added `AFC014` diagnostics for value transformer usage.
- Added `AFC015` diagnostics for before-map hook usage.
- Added `AFC016` diagnostics for after-map hook usage.
- Added a `v1.6.1` candidate follow-up design note.

### Changed

- Convention mapping plans now report transformed member decisions as `Transformed` when no higher-priority decision already describes the member.

### Fixed

- None.

### Docs

- Expanded convention mapping and API reference documentation for value transformers and map hooks.

### Tests

- Added tests for value transformer output and diagnostics, before/after hook order, and hooks around existing-destination updates.

### Packaging

- Updated package metadata and release-facing version references for `1.6.1`.

### Breaking changes

- None.

## 1.6.0

### Added

- Added opt-in flattening for nested source members mapped into flat destination members.
- Added opt-in unflattening for flat source members mapped into nested destination paths.
- Added explicit `ReverseMap` registration; reverse mapping is never implicit.
- Added `IncludeMembers` for composing destination members from selected child source members.
- Added custom source expression support through `MapFrom`.
- Added custom destination path support through `ForPath`.
- Added value resolver support through `IConventionValueResolver`.
- Added mapping plan decisions for `Flattened`, `Unflattened`, `IncludedMember`, and `Resolved`.
- Added resolver diagnostics with `AFC013`.

### Changed

- Convention mapping plans now report nested destination paths and advanced mapping decisions.

### Fixed

- None.

### Docs

- Expanded convention mapping documentation for advanced mapping scenarios.

### Tests

- Added tests for flattening, unflattening, explicit reverse mapping, include members, custom source expressions, custom destination paths, and value resolvers.

### Packaging

- Updated package metadata and release-facing version references for `1.6.0`.

### Breaking changes

- None.

## 1.5.2

### Added

- Added constructor and record binding for opt-in convention mapping, including immutable destination support when constructor parameters can be mapped.
- Added `IConventionMapper` for convention-specific mapping operations.
- Added explicit existing-destination update mapping with `EnableUpdateMapping` and `MapInto`.
- Added constructor ambiguity, constructor availability, and immutable destination diagnostics.
- Added safe same-element collection shape mapping for convention members.

### Changed

- Convention mapping plans now show constructor-bound members so record and immutable destination mappings are inspectable.
- Update mapping is documented separately from read DTO mapping and must be enabled per source/destination pair.

### Fixed

- None.

### Docs

- Expanded convention mapping, API reference, diagnostics, and troubleshooting documentation for constructor binding, record binding, immutable destinations, and safe update mapping.

### Tests

- Added tests for record mapping, immutable constructor mapping, ambiguous constructor diagnostics, explicit update mapping, conditional patch behavior, sensitive destination write protection, and safe collection shape mapping.

### Packaging

- Updated package metadata and release-facing version references for `1.5.2`.

### Breaking changes

- None.

## 1.5.1

### Added

- Added fluent convention member configuration with `ForMember`, `MapFrom`, `Required`, `NullSubstitute`, `ConvertUsing`, and `Condition`.
- Added enum-to-enum validation, enum-to-string convention mapping, nullable compatibility diagnostics, numeric conversion diagnostics, and required-member diagnostics.
- Added mapping plan decisions for converted, conditional, null-substituted, enum-to-enum, and enum-to-string member mappings.

### Changed

- Convention mapping plans now include member-level configuration reasons so automatic and configured decisions are reviewable in diagnostics.

### Fixed

- None.

### Docs

- Expanded convention mapping, API reference, and troubleshooting documentation for member configuration, converters, conditionals, null substitution, and new finding codes.

### Tests

- Added convention mapping tests for explicit member sources, required destinations, null substitution, converters, conditional mapping, enum mapping, nullable diagnostics, numeric diagnostics, and mapping plan visibility.

### Packaging

- Updated package metadata and release-facing version references for `1.5.1`.

### Breaking changes

- None.

## 1.5.0

### Added

- Added optional `AstraFlow.Mapper.Conventions` for opt-in convention mapping.
- Added convention mapping profiles, catalogs, exact source/destination pair registration, exact member matching, and opt-in case-insensitive member matching.
- Added include rules, ignore rules, sensitive-member allow rules, strict mode, and deterministic mapping plan export.
- Added mapper-level `IMappingPlanProvider` and `MappingPlan` diagnostics contracts.

### Changed

- Diagnostics reports now include mapping plan output when a package provides mapping plans.

### Fixed

- None.

### Docs

- Added convention mapping guidance covering registration, profiles, strict mode, sensitive fields, plan export, and troubleshooting.

### Tests

- Added convention mapping tests for opt-in behavior, exact matching, case-insensitive matching, include/ignore rules, unmapped diagnostics, ambiguity, sensitive fields, strict mode, plan export, and diagnostics output.

### Packaging

- Added `AstraFlow.Mapper.Conventions` to solution, CI, pack scripts, package asset verification, and clean install verification.

### Breaking changes

- None.

## 1.4.2

### Added

- Added diagnostics regression coverage for order-sensitive mediator registrations.

### Changed

- Diagnostics registration tables now preserve dependency-injection registration order instead of sorting registrations alphabetically.

### Fixed

- Fixed diagnostics output so notification handlers, pipeline behaviors, processors, stream behaviors, exception actions, and exception handlers reflect runtime registration order.

### Docs

- Clarified that diagnostics registration table order mirrors captured DI registration order for mediator components.

### Tests

- Added report and Markdown assertions that non-alphabetical mediator registrations remain in DI order.

### Packaging

- Updated package metadata and release-facing version references for `1.4.2`.

### Breaking changes

- None.

## 1.4.1

### Added

- Expanded diagnostics registration reporting for existing mediator cross-cutting components: request pre-processors, post-processors, exception actions, and exception handlers.
- Expanded clean package install verification with a runnable consumer smoke test for response requests, void requests, stream requests, and notifications.

### Changed

- Updated package release notes for the `v1.4.x` stabilization scope.

### Fixed

- Added regression coverage for stream cancellation propagation, early stream enumeration disposal, exception action ordering, explicit exception handled-state behavior, and bounded-parallel aggregate notification failures.

### Docs

- Clarified mediator stream cancellation/disposal behavior, processor and exception-flow ordering, notification failure policies, and diagnostics payload safety.
- Added troubleshooting guidance for stream enumeration, post-processor, notification, and exception-handler failure modes.

### Tests

- Added mediator and diagnostics tests for the `v1.4.x` stabilization acceptance gates.

### Packaging

- Clean package install verification now compiles and runs a generated `net10.0` mediator consumer against packed packages.
- CI and publish package verification now resolve the package version from `Directory.Build.props` instead of hard-coding `1.4.0` package names.

### Breaking changes

- None.

## 1.4.0

- Added `AstraFlow.Contracts` as a shared contracts package for request, notification, stream, sender, publisher, and mediator abstractions.
- Moved mediator contracts into `AstraFlow.Contracts` while keeping the `AstraFlow.Mediator` namespace for source compatibility.
- Added void request support through `IRequest`, `IRequestHandler<TRequest>`, `ISender.Send(IRequest, ...)`, and runtime `Send(object)` returning `null` for void requests.
- Added stream request support through `IStreamRequest<TResponse>`, `IStreamRequestHandler<TRequest, TResponse>`, `IStreamSender`, and `IMediator.CreateStream(...)`.
- Added stream pipeline behaviors through `IStreamPipelineBehavior<TRequest, TResponse>`.
- Added void request pipeline behaviors through `IRequestPipelineBehavior<TRequest>`.
- Added request pre-processors and post-processors for response and void request flows.
- Added request exception actions that run side effects and rethrow, plus request exception handlers that must explicitly mark failures as handled.
- Added opt-in `Parallel` and `BoundedParallel` notification publish strategies while keeping sequential publishing as the default.
- Added `AstraFlowMediatorBuilder` registration helpers for explicit behavior, processor, stream behavior, and exception-flow registration.
- Updated pack, publish, CI, and clean-install verification scripts to include `AstraFlow.Contracts`.

## 1.3.0

- Added `AstraFlow.Testing` as a framework-neutral testing package.
- Added fake sender, fake publisher, and fake mediator helpers with request and notification recording.
- Added handler, notification handler, and pipeline test harnesses.
- Added mediator, mapper, projection, diagnostics, exception, mapping-rule, and secure ID assertion helpers.
- Added deterministic `TestSecureIdCodec` for test-only secure ID round trips.
- Kept the testing package independent of specific test runners and mocking frameworks.
- Shipped `AstraFlow.Testing` assets for `netstandard2.0`, `net8.0`, `net9.0`, and `net10.0`.
- Updated CI, publish, pack, and clean-install verification to include `AstraFlow.Testing`.

## 1.2.3

- Added `scripts/verify-package-install.ps1` to install packed packages into clean external consumer projects.
- Verified core packages in `netstandard2.0`, `net8.0`, and `net9.0` consumer projects.
- Verified all packages, including `AstraFlow.Mapper.EntityFrameworkCore`, in a `net10.0` consumer project.
- Wired clean package install verification into local packing, CI, and the publish workflow.
- Updated release documentation so target-framework support must be proven by automated package install checks.

## 1.2.2

- Added real multi-target support for `AstraFlow`, `AstraFlow.Mediator`, `AstraFlow.Mapper`, and `AstraFlow.Diagnostics`.
- Core packages now ship `netstandard2.0`, `net8.0`, `net9.0`, and `net10.0` assets.
- Kept `AstraFlow.Mapper.EntityFrameworkCore` on `net10.0` because it follows the EF Core 10 package line.
- Replaced newer runtime helper APIs in core source with compatibility-safe equivalents where needed.
- Added the `System.Text.Json` package dependency for the `netstandard2.0` diagnostics asset.
- Updated compatibility, release, publishing, and package-selection docs for the actual published target frameworks.

## 1.2.1

- Added compatibility guidance for current `net10.0` support and future multi-target expansion.
- Added package selection guidance for choosing the meta package or focused packages.
- Added release checklist gates for target framework verification, package dependency review, and clean install smoke tests.
- Documented compatibility audit findings for future `netstandard2.0`, `net8.0`, `net9.0`, and direct legacy framework support.
- Updated package release notes for the compatibility and adoption hardening release.
- No runtime behavior changes.

## 1.2.0

- Added projection registry support with deterministic unnamed and named projection lookup.
- Added `INamedProjection<TSource, TDestination>` for explicit multiple projection shapes per source/destination pair.
- Added projection validation with warning-by-default findings for duplicate projections, null expressions, mapper calls, custom method calls, non-deterministic values, complex closure captures, and unsupported construction risks.
- Added diagnostics integration for projection names and projection validation findings.
- Added optional `AstraFlow.Mapper.EntityFrameworkCore` package with EF Core relational translation validation helpers.
- Added SQLite EF Core integration tests and expanded projection registry tests.

## 1.1.0

- Added `AstraFlow.Diagnostics` with framework-neutral registration reports for request handlers, notification handlers, pipeline behaviors, mapping rules, and projections.
- Added severity-coded findings, including duplicate request handlers, ambiguous request contracts, missing request handlers, singleton lifetime warnings, and mapper catalog validation failures.
- Added in-memory diagnostics reports, camelCase JSON output, Markdown output, and a health-check-ready summary object.
- Added diagnostics tests, a diagnostics sample, CI packing, publishing workflow support, and documentation.

## 1.0.1

- Hardened mediator dispatch so request types that implement multiple `IRequest<TResponse>` contracts fail with a clear diagnostic instead of choosing an arbitrary response type.
- Hardened mediator registration with null service checks, null marker-type tolerance, and partial assembly-load tolerance during scanning.
- Clarified mediator registration options documentation and fixed small XML documentation polish issues.
- Documented the `net10.0` target and current .NET support window.
- Expanded and packaged public documentation with API reference tables, architecture notes, mediator scenarios, mapper scenarios, troubleshooting, and publishing guidance for community consumption.

## 1.0.0

- Added `AstraFlow.Mediator` with request dispatch, notification publishing, pipeline behaviors, assembly scanning, duplicate handler detection, missing handler diagnostics, and optional handler coverage validation.
- Added `AstraFlow.Mapper` with explicit mapping rules, declared mapping validation, collection mapping, explicit query projection helpers, and secure ID abstractions.
- Added `AstraFlow` convenience registration package.
- Added package tests, integration tests, samples, NuGet metadata, XML documentation, symbols, SourceLink-ready metadata, and MIT license.

[Unreleased]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.7...HEAD
[2.4.7]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.6...HEAD
[2.4.6]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.5...v2.4.6
[2.4.5]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.4...v2.4.5
[2.4.4]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.3...v2.4.4
[2.4.3]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.2...v2.4.3
[2.4.2]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.1...v2.4.2
[2.4.1]: https://github.com/seifmoustafa/AstraFlow/compare/v2.4.0...v2.4.1
[2.4.0]: https://github.com/seifmoustafa/AstraFlow/compare/v2.3.0...v2.4.0
[2.3.0]: https://github.com/seifmoustafa/AstraFlow/compare/v2.2.0...v2.3.0
