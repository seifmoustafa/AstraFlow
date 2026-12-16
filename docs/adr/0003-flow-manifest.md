# ADR-0003 — Explainable Application-Flow Manifest

**Status: Selected for bounded v2.5.0 development on 2026-11-16; implemented on the local `release/2.5.0` candidate, not shipped.** This ADR records the schema and CLI contract. Release acceptance is tracked in [the v2.5 release scope](../plans/v2.5-release.md).

## Opportunity

AstraFlow has diagnostics, CLI reports/diff/graph output and generator metadata, yet developers may still struggle to answer: *Which handler owns this request? In which order do behaviors run? Why was this DTO member mapped? What changed in this PR?*

The ambitious product is **explainable, reviewable application flow**, not an attractive but misleading full-program call graph.

## Version 1 data model

```json
{
  "format": "astraflow.flow-manifest",
  "schemaVersion": 1,
  "completeness": "partial",
  "scope": "service-descriptor-snapshot-and-mapping-plan-providers",
  "registrations": [{
    "id": "registration|request-handler|...|0",
    "category": "request-handler",
    "serviceType": "...",
    "implementationType": "...",
    "lifetime": "Scoped",
    "registrationOrder": null,
    "provenance": {"kind": "service-descriptor-snapshot", "confidence": "known"},
    "name": null
  }],
  "relationships": [{
    "id": "relationship|handles-request|...",
    "kind": "handles-request",
    "source": "...",
    "target": "...",
    "order": null,
    "provenance": {"kind": "service-descriptor-snapshot", "confidence": "known"}
  }],
  "mappingPlans": [{
    "id": "mapping|...|0",
    "sourceType": "...",
    "destinationType": "...",
    "members": [{"id": "mapping|...|0|DestinationMember", "destinationMember": "...", "sourceMember": "...", "decision": "mapped"}],
    "provenance": {"kind": "mapping-plan-provider", "confidence": "known"}
  }]
}
```

`IAstraFlowDiagnosticsReporter.CreateFlowManifest()` returns the typed model, and `CreateFlowManifestJson()` serializes deterministic camelCase JSON. IDs use namespace-qualified type names and duplicate occurrence numbers; ordered mediator stages record their position among descriptors for the same service contract, so adding another request's pipeline does not renumber them. Schema v1 does not distinguish types with the same fully qualified name from different assemblies; such applications may see ambiguous registration identities. The snapshot includes request and notification handlers, request/stream behaviors, pre/post processors, exception actions/handlers, projections, and mapping plans. Projection registrations include implementation type and optional name when available. Mapping member reasons and findings are omitted because provider text is not needed for semantic comparison. The model contains no payload values or source expressions.

### Relationship evidence

| Confidence | Meaning |
| --- | --- |
| `known` | The captured descriptor, projection metadata, or mapping-plan provider establishes this type-level relationship. |
| `unknown` | A captured factory descriptor establishes the service contract, but does not expose its concrete implementation type. |

Every relationship and mapping plan carries provenance and confidence. The snapshot includes recognized AstraFlow descriptors and projection metadata captured when diagnostics was registered, plus mapping plans returned by providers. A factory-only handler remains an explicit unknown target; a projection relationship can still establish its source and destination types while its registration leaves the concrete implementation unknown. Later registrations, application execution paths, and dynamic behavior are not inferred. Completeness remains `partial`; a missing relationship **never** proves absence of runtime behavior.

## Implementation architecture

1. Diagnostics exports snapshots from captured service descriptors and mapping-plan providers; it adds no hosted service.
2. CLI `diff` recognizes two version 1 manifests, rejects mixed formats, mismatched scopes or unsupported schema versions, malformed required fields/record collections, duplicate IDs, and compares records by stable ID and canonical content.
3. CLI reports added, removed, and changed registration, relationship, mapping-plan, and mapping-member records. Pipeline-order changes show as changed record data.
4. Every manifest comparison emits warning `AFCLI2408` to keep partial-snapshot limits visible.
5. Consumers create snapshot files from app or test setup. The CLI reads the files and never builds or executes consumer code.
6. Add mapping-plan member provenance only where the available data actually records it.
7. Consider richer graph views or IDE extensions **after** a useful diff exists for real consumers.

## Security and governance

- No request, DTO, identity token, header, user-specific ID or credentials in the manifest.
- Registration/type names themselves may be sensitive in some environments: publishing artifacts is an explicit user/CI decision.
- CI snapshot reports distinguish analyzer revisions from code changes.
- Schema evolution has explicit backwards-compatibility and diff migration tests.
- A failure to scan part of an app marks the report `partial` rather than giving false confidence.
- The manifest is an **architecture aid**, not proof of authorization or complete runtime coverage.

## Evidence gates

Deterministic output from two identical inputs; stable IDs across harmless descriptor ordering; partial-assembly, open-generic, factory-only unknown-edge, duplicate-projection, and sensitive-data fixtures; supported-schema and semantic add/remove/change diff tests; clean packed-consumer snapshots and a before/after diff; bounded false-positive/noise review; no mandatory new hosted dependency.

**Out of scope:** whole-program control-flow certainty, automatic security compliance certification, hosted dashboards, tracing all production payloads, visual design tools before users request them. See the [v2.5 Flow Intelligence plan](../plans/v2.5-flow-intelligence.md).
