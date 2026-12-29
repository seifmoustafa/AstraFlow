# ADR-0004 — Evidence for flow and policy findings

**Proposed for a 2.8 experiment.** CLI, Diagnostics and policy maintainers review together. No schema, command or enforcement rule is approved. [ADR-0003](0003-flow-manifest.md) remains the v1 contract.

## Problem and baseline

Reviewers need to distinguish a real authorization and cache ordering change from a possible match in source. The [CLI source scanner](../../src/AstraFlow.Cli/SourceContracts.cs) parses syntax and compares simple names. The [v1 snapshot](../../src/AstraFlow.Diagnostics/AstraFlowManifest.cs) captures registrations and mapping plans, including unknown implementations. A descriptor cannot establish that a factory ran, that a handler completed or that a caller was authorized. The [CLI diff](../../src/AstraFlow.Cli/Program.cs) rejects incompatible inputs and warns about partial coverage.

## Options

1. Keep v1 only. This preserves compatibility and leaves source-to-registration reconciliation manual.
2. Infer registrations from source and fail CI for suspected gaps. Aliases, generated handlers, open generics and conditional factories can make that verdict wrong.
3. Prototype a separate opt-in report for one closed request. Compare supported relationships while retaining incomplete evidence. Prefer this only if it passes the gates below.

## Proposed contract

Keep the .NET 10 CLI responsible for joining explicitly supplied artifacts. Retain existing Diagnostics targets, including .NET Standard 2.0. Leave the host responsible for producing any runtime evidence. Inspection must never build the target, load its assemblies or activate its services.

* Record schema and producer versions, scope, evidence source and completeness. Identify a node by assembly identity, qualified type including generic arguments and role. Preserve duplicate occurrences and keep pipeline order as compared data. Store relative locations separately from identity. Detect identity collisions and mark them unresolved.
* Classify each relationship separately. Syntax is a candidate. A bound symbol proves only the declaration. A descriptor establishes the captured registration. An instrumented execution establishes only that run. Keep conflicting sources visible. Unknown and inapplicable require distinct reasons. Never fill an evidence gap from name similarity.
* Sort unordered records deterministically. Compare only compatible versions and scopes. Report additions, removals and execution-order changes separately from source relocation. Reject unknown schemas. Keep v1 read, export and diff intact. A future conversion must preserve every unknown and have versioned fixtures.
* Permit diagnostics only from an allowlist of structural fields. Exclude raw expressions, literals, absolute paths, request data, user and tenant identifiers and live configuration. Treat type names and report locations as sensitive artifacts. A SARIF location requires an actual source span. Leave speculative findings advisory.

## Policy example and release gate

In the [response pipeline](../../src/AstraFlow.Mediator/AstraFlowMediator.cs), pre-processors run before the first behavior. The first registered behavior wraps later ones. A successful cache hit can skip inner checks while post-processors still run. A post-processor failure can follow a cache fill. A transaction behavior does not own post-processors. See [request policies](../request-policies.md).

For a supported request capture the ordered behavior registrations, short-circuit points, trusted context source, partition dimensions, retry owner, transaction boundary and external effects without storing live keys. Compare authorization outside cache with the reverse. Describe the order change only where the ordering is known. A factory that may replace a behavior must yield an unresolved finding. Never automatically reorder registrations or certify security.

Before promoting the report, use a packed external host to reproduce the order change, demonstrate denied access on a warm cache and replay, and show that swapping roots or shuffling unrelated files yields no semantic diff. Require a stable source location for a bound finding and no false blocking finding for duplicate short names or unknown factories. Reopen the design if identity is unstable, evidence leaks, or v1 breaks. A CI error policy needs separate review after observing false positives. Defer module enforcement and agent access until their trust boundaries have owners.
