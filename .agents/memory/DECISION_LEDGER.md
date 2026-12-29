# Decision Ledger

## 2026-12-28 · Evolution review alongside native messaging

Continue the nine-package engineering and real-consumer acceptance task on draft #132. Track the additional product strategy assignment in [the execution ledger](../../docs/strategy/evolution-execution-ledger.md) and [candidate plan](../../docs/plans/v2.7-release.md). Keep the 2.6 upgrade path and runtime dispatch. New manifest and transport decisions remain proposed. No release action follows from a green build.

Durable choices for the active AstraFlow release work. Source and verification status are recorded separately from publication status.

## 2026-12-26 — Development kit planning review

- [DEC-20 and DEC-21](../../docs/strategy/decision-log.md#development-kit-review) record proposed priorities. Keep the existing 2.6 preview scope separate from stream integration and starter experiments.
- Local preview compiler assets failed the SDK 10.0.400 consumer. See the [comparison and reproduction](../../docs/plans/development-kit.md#compiler-consumer-check) for exact builds and limits. Reassess after repacking and testing the declared compiler hosts.
- Require independent pilot evidence, isolation and ownership before adding optional packages. No implementation, version allocation or publication follows from this review.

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

## 2026-11-18 — 2.5.0 baseline and 2.6.0 deferrals

- **Published baseline:** Current `main` and merged [PR #107](https://github.com/seifmoustafa/AstraFlow/pull/107) record AstraFlow 2.4.7 as the latest published NuGet family version. The 2.5.0 compatibility baseline and synchronized docs must use 2.4.7, not the candidate's earlier 2.4.4 baseline.
- **Scope freeze:** Keep 2.5.0 limited to the two approved independent tracks: bounded async-enumerable assertions and partial runtime Flow Manifest snapshots with saved-manifest CLI diffs. The runtime snapshot is the selected source; static source analysis remains out of scope.
- **Deferred issues:** Keep #103 (mapping-scoped, plan-visible source-member omission acknowledgements) and #104 (formatted context for nullable `BeOneOf`) open in the 2.6.0 planning queue. No implementation or scope expansion belongs in 2.5.0. Before #103 implementation, decide whether the omission records should appear in Flow Manifest.
- **New consumer report:** A sanitized report about enum `Be` failure rendering is a 2.6+ candidate for design review, including value-safe formatting and formatted context. Comparison behavior is correct; no 2.4.x fix was requested and no public issue was created.
- **SCRIPE CLI report triage:** A selected `TestCommon.csproj` report used `project-assets-metadata` but still returned unknown assertion bindings; solution-wide host-framework-only results across thousands of files match the documented limitation. The sanitized report did not include the project file or `project.assets.json`, so it cannot distinguish an absent assertion package compile asset (including delivery through an unsupported project reference) from a defect binding a valid direct package asset. Keep 2.5.0 frozen and do not call this a confirmed defect. Request a minimal sanitized project/assets fixture before code changes; if it proves an existing direct-package-asset contract regression, consider a narrow compatible 2.5.x fix; project-reference/MSBuild-aware analysis is a separate 2.6.0 design candidate.
- **Verification/publication:** Previous local checks on `b4fd30f` are historical. The reconciled branch has passed its local Release/package/API/compatibility/upgrade/sample/reproducibility/SourceLink checks and portal typecheck/lint/build/E2E gates. Candidate hosted CI and remote SourceLink cannot be observed until the branch is pushed; no push or publication is authorized by this decision.

## 2026-12-12 — Local 2.6.0 preview

- Preserve release/2.5.0 at d6477f1. Develop #104, safe enum rendering and #103 on feature/2-6-0-developer-experience. Publication and hosted review remain separate.
- Record intentional unused source properties as informational AFC020 per pair. Flow Manifest v1 excludes findings. Reopen only with a concrete policy-diff use case and schema review.
- The sanitized project-reference reproduction yielded two AFCLI2404 findings versus zero with the type in the selected project. Keep unresolved calls unknown. See [pilot criteria](../../docs/plans/v2.6-preview.md) before making adoption claims.

## 2026-12-26 — 2.6 preview review

- Pair nullable inclusion and exclusion reason overloads. Keep the variadic APIs, null behavior and failure-only formatting. Revisit string overloads only with binding evidence.
- Count a successfully consumed nested path against its source root. Keep the path in the plan. Prefer exact names within an included parent or unflattened lookup and report ambiguous fallback candidates via AFC003. Review cross-parent ordering separately.

## 2.6 preview follow-up

- Do not pick a source path by ordering when included or flattened matches tie. Prefer exact spelling within the group and require an explicit selection on ties. Preserve the selected path for plan review.
- Resolve project-reference placeholders against one local Debug or Release output for the selected target. Skip ambiguous or invalid metadata. Never invoke the consumer build. Revisit additional configurations only with explicit selection and coverage for stale outputs.

## 2.6.0 release candidate

- Review the full capability portfolio for each minor release. Combine complementary work into a measurable app scenario. See DEC-22. Later release numbers remain proposals.
- Restored compiler compatibility in the tested SDK matrix. The two real app unit suites establish compatibility, while adoption pilots still need separate evidence.

## 2.7.0 native messaging candidate

Keep typed contracts independent of the broker. Bus owns scoped dispatch. Transport owns AMQP connections and confirmations. Workflows and Scheduling use Outbox for persisted state, claims and replay. The existing EF integration remains optional. Hosts authorize tenant partitions before processing inbound messages. See docs/evidence/native-messaging.md for delivery limits and verification.
