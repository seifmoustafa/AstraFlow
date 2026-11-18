# Decision Ledger

Durable choices for the active AstraFlow release work. Source and verification status are recorded separately from publication status.

## 2026-11-16 — AstraFlow 2.5.0 scope

- **Decision:** Develop two independent 2.5.0 tracks: bounded async-enumerable assertions and explainable Flow Intelligence. The maintainer selected both tracks after reviewing them separately. A delayed track may be deferred intact; it must not widen the other track.
- **Assertions boundary:** Keep `AstraFlow.Assertions` runner-neutral and dependency-free. The selected API is `CompleteWithinAsync`, `NotCompleteWithinAsync`, `ThrowWithinAsync<TException>`, and `NotThrowWithinAsync`. Caller cancellation reaches the enumerator; timeout signals cancellation, observes late faults, and cannot force a non-cooperative source to stop. Exact CLI migration mappings remain conditional on real migration cases and behavior proof.
- **Compatibility baseline:** v2.4.4 is the latest published release and is the 2.5.0 compatibility baseline. Its formatted assertion overloads, the 2.4.2/2.4.3 migration APIs, and all earlier 2.4.x behavior are not new 2.5.0 scope. Keep the 2.5.0 Assertions track focused on timed async-enumerable behavior.
- **Flow Intelligence boundary:** Use captured Diagnostics registration metadata and mapping-plan providers, with `AstraFlow.Cli diff` comparing saved manifests. The manifest is versioned and permanently marked partial for v1. Include explicit unknown edges when a captured factory hides a mediator implementation. Preserve projection implementation/name metadata when captured. Do not execute consumer projects from the CLI, capture payloads, or claim whole-program/runtime execution certainty.
- **Evidence status (2026-11-18):** The candidate has been rebased onto the published 2.4.4 mainline and the two feature tracks are present. Earlier candidate build/test/package/portal results were collected on a different 2.4.3-based tree and are historical only. Exact merged-branch verification against 2.4.4 is pending; do not claim release readiness until the gates in `docs/plans/v2.5-release.md` pass. The previous issue search did not establish adopter demand. Hosted CI and maintainer/adopter review remain external gates.
- **Reopen if:** Timeout cleanup or supported-target behavior is unsafe; manifest identities are noisy or ambiguous; partial/unknown status is misleading; packed consumers fail; privacy data appears; or a consumer review shows the diff does not help.
- **Publication:** `Directory.Build.props` declares source version `2.5.0`; v2.4.4 remains the latest published release and portal publication metadata stays at 2.4.4. No current package artifacts are accepted as release previews until exact-commit verification is complete. The branch is local and unpushed. Do not publish or push without explicit authorization.

## 2026-11-16 — 2.4.x release reconciliation

- **Decision:** Treat 2.4.0 and 2.4.1 as completed releases based on the release records and NuGet publication evidence already in the repository/history. Do not describe 2.4.x candidate work as pending release work.
- **2.4.0 baseline:** Standalone `AstraFlow.Assertions`, the bounded assertion migration tool, and mapper generator support for inherited properties, nullable scalars, records/primary constructors, and init-only targets.
- **2.4.1 baseline:** NuGet README image URL correction and portal synchronization. Preserve patch releases for compatible fixes and release hardening; no new assertion APIs in 2.4.x.
- **Reopen if:** Current NuGet or GitHub release evidence contradicts the repository's published-version records.
