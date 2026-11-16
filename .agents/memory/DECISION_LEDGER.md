# Decision Ledger

Durable choices for the active AstraFlow release work. Source and verification status are recorded separately from publication status.

## 2026-11-16 — AstraFlow 2.5.0 scope

- **Decision:** Develop two independent 2.5.0 tracks: bounded async-enumerable assertions and explainable Flow Intelligence. The maintainer selected both tracks after reviewing them separately. A delayed track may be deferred intact; it must not widen the other track.
- **Assertions boundary:** Keep `AstraFlow.Assertions` runner-neutral and dependency-free. The selected API is `CompleteWithinAsync`, `NotCompleteWithinAsync`, `ThrowWithinAsync<TException>`, and `NotThrowWithinAsync`. Caller cancellation reaches the enumerator; timeout signals cancellation, observes late faults, and cannot force a non-cooperative source to stop. Exact CLI migration mappings remain conditional on real migration cases and behavior proof.
- **Flow Intelligence boundary:** Use captured Diagnostics registration metadata and mapping-plan providers, with `AstraFlow.Cli diff` comparing saved manifests. The manifest is versioned and permanently marked partial for v1. Include explicit unknown edges when a captured factory hides a mediator implementation. Preserve projection implementation/name metadata when captured. Do not execute consumer projects from the CLI, capture payloads, or claim whole-program/runtime execution certainty.
- **Evidence status:** Both tracks have source implementations and focused tests on `codex/v2.5.0`; CLI consumer smoke verified partial before/after manifest diffs. The full Release solution run passed (626 tests); API baselines, 2.4.1 compatibility, all 16 packed package consumers, the 2.4.1-to-2.5.0 upgrade smoke, and 15 sample builds passed. The portal typecheck, lint, production build, and 122/122 desktop/mobile browser suite passed on the shared worktree, and the six release metadata/changelog cases passed in a final focused rerun. The portal run included separate uncommitted portal stabilization edits and is not a clean-checkout result. NuGet vulnerability metadata was unreachable for restore attempts that emitted `NU1900`; the isolated upgrade consumer used `NuGetAudit=false`. External adopter demand is not established by the prior issue search; hosted CI and maintainer/adopter review remain before either track is release-ready.
- **Reopen if:** Timeout cleanup or supported-target behavior is unsafe; manifest identities are noisy or ambiguous; partial/unknown status is misleading; packed consumers fail; privacy data appears; or a consumer review shows the diff does not help.
- **Publication:** `Directory.Build.props` now declares source version `2.5.0`; NuGet and the portal's latest-published metadata remain at `2.4.1`. Local `2.5.0` package artifacts are previews only. The branch is not pushed and no PR exists. Do not publish or push without explicit authorization.

## 2026-11-16 — 2.4.x release reconciliation

- **Decision:** Treat 2.4.0 and 2.4.1 as completed releases based on the release records and NuGet publication evidence already in the repository/history. Do not describe 2.4.x candidate work as pending release work.
- **2.4.0 baseline:** Standalone `AstraFlow.Assertions`, the bounded assertion migration tool, and mapper generator support for inherited properties, nullable scalars, records/primary constructors, and init-only targets.
- **2.4.1 baseline:** NuGet README image URL correction and portal synchronization. Preserve patch releases for compatible fixes and release hardening; no new assertion APIs in 2.4.x.
- **Reopen if:** Current NuGet or GitHub release evidence contradicts the repository's published-version records.
