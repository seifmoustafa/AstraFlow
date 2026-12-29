# Evolution review and candidate verification

**Engineering checkpoint · 2026-12-28.** The [execution ledger](../strategy/evolution-execution-ledger.md) records the starting branch, active task, source and NuGet audit. This report distinguishes the tested revisions. A change to the PR head requires a fresh CI check.

## Results by revision

| Revision and scope | Reproduction | Result and limit |
| --- | --- | --- |
| Published 2.6.0 | Inspect NuGet flat-container indexes and archive metadata, install the CLI as described in the ledger | 16 baseline IDs, CLI help worked. The earlier GitHub 2.7 stream tag is a separate artifact. |
| [dffea3d CI packages](https://github.com/seifmoustafa/AstraFlow/actions/runs/52296611620) | Download the package artifact into a clean feed. Compare the PR merge tree with the branch tree and verify package hashes before running the consumer. | CI built d8d23350, tree e7ef31d44e8e8cb644153f0292f72fbfaceee89c matching dffea3d. The isolated application used 20 matching archives, 18 runtime assemblies and 69 restored project graphs without MassTransit. |
| Same feed, independent restore projects | Use exact 2.7.0 references, a new package cache and NuGet.org for targeting packs. Run `dotnet restore` then `dotnet build -c Release --no-restore`. Treat NU1605 and CS9057 as errors. | Mediator and Bus with DI abstractions [10.0.2] built on net8.0, net9.0 and net10.0. Both EF integrations with Relational [10.0.15] built on net10.0, resolving DI abstractions 10.0.15. Zero warnings or errors. Earlier fixture attempts inherited central package management or lacked SDK packs. |
| Private ASP.NET Core trial using the same packages | `dotnet test -c Release --no-build --filter FullyQualifiedName~NativeHostTests` under the Windows broker launcher, fresh local PostgreSQL database each time | Derived event test passed twice in 39 and 43 seconds. Full host rebuild had 3,558 warnings, zero errors. The initial unscoped fixture write failed as expected. See [scope and controls](native-messaging.md#application-regression-evidence). The private harness is not a public CI job. |
| [ded110d CI](https://github.com/seifmoustafa/AstraFlow/actions/runs/52303151180) | `gh run view 52303151180 --json headSha,status,conclusion` | Successful Windows build/test/pack, clean install, API and upgrade checks, compiler consumers, single-broker and quorum jobs. Final release evidence excluded on PRs. |
| 6f8014f engineering tree | `dotnet build AstraFlow.slnx -c Release --no-restore -m:3` and `dotnet test AstraFlow.slnx -c Release --no-build -m:3` | Release build had zero warnings and errors. 893 passed, zero skipped. No Mapper or Mapper test changes against f24f771. |
| Broker checks added in ded110d and 6f8014f | `dotnet build examples/Messaging/Messaging.csproj -c Release --no-restore`, then `./scripts/verify-rabbitmq.ps1 -RabbitMqHome $RabbitMqHome -ErlangHome $ErlangHome -WorkRoot $WorkRoot -NoBuild` with the built checkout and recovery projects | Windows RabbitMQ 4.4.2 preserved derived fields and quarantined unknown types, invalid UTF-8, case-colliding names, excess count and aggregate byte overflow. Restart, lease recovery and duplicate business-effect checks passed. The companion [Docker script](../../scripts/verify-rabbitmq-docker.sh) runs the shared broker checks. |
| Updated portal content | In portal run `npm run typecheck`, `npx eslint . --max-warnings 0`, `npm run build` and `npm run test:e2e` | All passed, 128 browser tests. Public guidance changed only in the two product articles. Existing Warm Forest layout, version constants, product-only content boundary and stable pins retained. |

## Document changes and review trail

Paths below are relative to the repository root. For each package, the [trace table](../strategy/evolution-execution-ledger.md#package-and-behavior-trace) links evidence to user guidance.

| Files | Review decision and evidence |
| --- | --- |
| README.md, docs/api-reference.md, docs/package-selection.md, docs/compatibility.md | Identify the 16 published packages, preview-only choices, CLI target, Assertions publication and EF dependency resolution. Verify against the package ledger. |
| docs/roadmap.md, docs/plans/astraflow-master-evolution-blueprint.md, docs/plans/v2.7-release.md | Preserve older snapshots, reconcile all 14 proposals and make the candidate decision explicit. |
| docs/engineering-blueprint.md, docs/strategy/north-star.md, docs/plans/development-kit.md | Link older design rationale to the current review without rewriting prior proposals. |
| docs/strategy/decision-log.md, docs/adr/0004-flow-evidence.md, docs/adr/0005-native-delivery.md, .agents/memory/DECISION_LEDGER.md | Record options and stop conditions. Both ADRs are proposals. |
| docs/strategy/research-ledger.md, docs/strategy/comparison-sources.md | Dated comparison decisions and upstream package metadata. 141 unique URLs responded during research. No peer performance claim follows. |
| docs/strategy/ecosystem-portfolio.md, docs/strategy/validation-matrix.md, docs/strategy/evolution-execution-ledger.md, docs/evidence/evolution-validation.md | Separate package ownership, negative tests, actual support evidence and outstanding work. |
| docs/generators.md, docs/mediator.md, docs/request-policies.md, docs/observability.md | Clarify published generation, preview dispatch, revocation and sampling boundaries. |
| docs/messaging.md, docs/evidence/native-messaging.md, examples/Messaging/BrokerChecks.cs | Demonstrate derived JSON contract behavior, quarantine and the scope of real database trials. |
| docs/version-upgrade-guide.md, docs/release-checklist.md, docs/publishing.md | Separate upgrade from opt-in, distinguish rollback from data migration, correct the expanded suite to 33 packages and 32 symbol archives. |
| portal/src/content/docs/messaging.md, portal/src/content/docs/package-selection.md | Explain permitted derived types and optional packages. Portal tests above. |

**Reviewed without changing product contracts.** CHANGELOG.md remains upcoming. No new user API shipped in this review. The portal catalog, guides, locales, changelog and site configuration already distinguish preview and published content. CLI, feature kit, mapping upgrades, HTTP testing and testing guides already cover the current commands and candidate features. Existing ADRs 0001–0003, claim policy and historical benchmarks remain in force. No new CLI verb, generator path, template, performance claim or dependency was introduced.

## Holds and continuation

**BLOCKER for publication.** Require approved integration, final-tree compatibility and package checks, signatures, attestation and source provenance under the [publishing rules](../publishing.md). Do not redirect the existing tag. **HOLD** independent review, human adoption and the three known application fixture failures also seen with the 2.6 control. **DEFER** unsupported provider claims, generated dispatch and autonomous template updates.

**NOT RUN in this review** — peer benchmarks, AOT publish/run and IDE latency trials because execution engines did not change and no such claim is proposed. Production deployment, human trials and final signed publication were not authorized. The Droprompt helper was absent. Repository guidance, current sources and local tests supplied the evidence instead.

1. **Critical path.** Verify the new PR head with `gh pr checks 132` and match its run SHA. Inspect the broker log for both new checks. Resolve failures before seeking review.
2. **Critical path.** Repeat the packed-consumer and rollback matrix on the reviewed tree. Require a matching package set, separate dependency floors and no new baseline failures.
3. **Critical path.** Reproduce the three original provider fixture failures against both versions and submit fixture corrections separately with application-owner approval. Keep human feedback pending until two independent trials exist.
4. **Follow-up.** Build a public HTTP-to-EF-to-worker failure recipe using existing samples. Require duplicate replay and a verified rollback under a disposable broker.
5. **Follow-up.** Run the [single-request evidence experiment](../plans/astraflow-master-evolution-blueprint.md#first-proposed-28-experiment). Require deterministic output, an explicit unknown for dynamic registrations and no payload disclosure before discussing enforcement.
