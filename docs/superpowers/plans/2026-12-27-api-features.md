# API features implementation plan

> Use Superpowers executing-plans to work through the checks below.

**Goal** — Build and test an editable API feature without adding a runtime framework to existing services.

**Architecture** — Keep authorization, binding and response policy visible in the host. Compose generated mappings and explicit command and validator types with the existing mediator. Keep test dependencies in test projects and messaging in a standalone sample.

**Tech stack** — .NET 10, Roslyn, ASP.NET Core, FluentValidation, xUnit and an optional MassTransit transport.

**Spec** — [Development kit review](../../plans/development-kit.md) and [roadmap](../../roadmap.md). January 1 is a target subject to compatibility review.

## Global constraints

Preserve existing public members and supported targets. Never merge HTTP and command validation automatically. Unknown mappings and ambiguous registration must be visible. Avoid automatic edits to existing files. No secrets or private application details in examples.

## Tasks

- [x] **Mediator** — Check opt-in stream execution, denial before handler execution, cancellation, exceptions and disposal in the validation and OpenTelemetry suites.
- [x] **Mapper** — Compare two convention plans deterministically, including intentional omissions. Cover changed paths, repeat comparisons and safe diagnostics in Mapper.Conventions.Tests.
- [x] **Assertions** — Cover a bounded stream prefix and validation failure checks. Test empty input, cancellation, partial enumeration and redaction. Keep validation dependencies optional.
- [x] **Testing** — Exercise a feature through real mediator wiring from a reusable fixture. Verify short circuit, success and repeated runs without sharing scope.
- [x] **Generators** — Test direct request-to-command mapping with immutable record shapes, nullable fields and compile-time rejection of unsafe conversions. Preserve the compiler host floor.
- [x] **CLI and starter** — Test read-only inspection and preview by default. Generate only explicitly requested new files, fail on collisions and invalid identifiers. Build the resulting sample from local packages, call its endpoint and run its tests.
- [x] **Messaging** — Exercise one consumer through an isolated transport and document RabbitMQ setup, duplicate handling, failure and recovery limits.
- [ ] **Release** — Synchronize the portal and examples, test production build and browser checks, pack, compare to 2.6.0, run isolated application tests and verify PR checks. Separate all skipped external scenarios from passing checks.
