# AstraFlow CLI Tool

`AstraFlow.Cli` installs the `astraflow` command-line tool for inspecting handlers, validating contracts, diffing snapshots, generating JSON/Markdown/SARIF reports, exporting architecture graphs, and reviewing assertion migration candidates from source trees in local workflows and CI pipelines.

The 2.4.0 release adds read-only assertion migration review through `astraflow assertions analyze`. Results include relative locations, method names, behavior-verified mappings where available, review candidates, and syntax warnings; the command never modifies source files.

**New in 2.5.0** Compare two saved Diagnostics flow manifests to see which registrations, relationships and mappings changed.

Run `astraflow inspect streams samples/AspNetCoreSample --detail -o json` on a directory or C# file to find stream request, handler and behavior declarations and calls to the validation and telemetry registration methods. This opt-in syntax scan skips comments. Aliases and generated registrations can be missed, and unrelated types with the same names can match. Verify actual service registration and execution order in the running host.

## Installation

Install `AstraFlow.Cli` locally in your repository tool manifest or globally:

```bash
# Local repository tool (recommended for CI reproducibility)
dotnet new tool-manifest
dotnet tool install AstraFlow.Cli

# Or global installation
dotnet tool install -g AstraFlow.Cli
```

Invoke the CLI locally with `dotnet tool run astraflow` (or `astraflow` when installed globally):

```bash
astraflow inspect ./src
```

## Available Commands

| Command | Usage | Purpose |
| --- | --- | --- |
| `inspect` | `astraflow inspect [handlers\|streams\|notifications\|mappings\|projections] [path] [--detail] [-o json\|markdown\|sarif\|text]` | Lists discovered AstraFlow registrations and candidates across modules |
| `validate` | `astraflow validate [path] [-o json\|markdown\|sarif\|text]` | Audits wiring and emits structured validation findings for CI gates |
| `report` | `astraflow report [path] [-o json\|markdown\|sarif\|text]` | Generates a full architectural inspection report |
| `diff` | `astraflow diff <before.json> <after.json> [-o json\|markdown\|text]` | Compares saved CLI reports or Diagnostics flow manifests to surface added, removed, and changed records |
| `graph` | `astraflow graph [path] [--style relational\|pipeline\|events] [--group-by module\|feature] [-f\|--format mermaid\|dot\|canvas-json] [--direction TB\|LR] [-o graph.json]` | Exports dependency and flow diagrams in Mermaid, Graphviz DOT, or Canvas JSON |
| `scan` | `astraflow scan [path] [-o json\|markdown\|text]` | Scans repositories for AstraFlow conventions and migration opportunities |
| `assertions analyze` | `astraflow assertions analyze [path] [--format text\|json]` | Read-only Roslyn migration review with optional project compile metadata; reports verified mappings and review-required candidates without editing source |

## Review handler candidates

Run `astraflow doctor ./MyApp` to see candidate counts, then `astraflow explain Fetch ./MyApp` to inspect one request. Include shared interfaces and implementations in the same scan. A feature directory alone can omit inherited contracts.

In 2.7.0, check indirect implementations manually when a count is zero. Starting with 2.7.1, the CLI follows request and stream handler interfaces by simple name and generic arity. For example, `IQueryHandler<R, Q> : IRequestHandler<Q, R>` links `IQueryHandler<int, Fetch>` to `Fetch`. If an alias is unresolved, check for duplicate names and missing interface declarations. Verify registrations in the running application.

## Migration candidate scan

The `scan` command reviews C# source and project metadata for mediator and mapping migration candidates. The published 2.4.7 release parses namespace imports and qualified API type references, and reads explicit `PackageReference` and `PackageVersion` declarations from project, props, and targets XML. Comments, string literals, and unrelated assertion search text do not count as package usage. Scanning is read-only and does not evaluate MSBuild, restore packages, or execute project code; findings use stable item, source, and type ordering in JSON and Markdown.

## CI Pipeline & SARIF Integration

Generate SARIF reports for GitHub Code Scanning or pull-request review artifacts, or track structural contract changes across releases with `diff`:

```bash
# Export SARIF validation findings
astraflow validate ./src -o sarif > astraflow.sarif

# Export a Mermaid architecture graph grouped by module
astraflow graph ./src --style pipeline --group-by module -f mermaid --direction LR
```

```bash
# Snapshot baseline and compare against current branch
astraflow report ./src -o json > baseline.json
astraflow diff baseline.json current.json -o markdown
```

Partial JSON flow manifests from `AstraFlow.Diagnostics` can be compared with `diff`. Generate before and after snapshots from the relevant application or test service setup with `CreateFlowManifestJson()`, then compare those files. The CLI reads saved JSON and does not build or run consumer projects. Manifests include request and notification handlers, request and stream behaviors, request processors, exception stages, projections, and mapping plans. Ordered mediator stages are compared within their matching service contract. The CLI requires the same supported schema version and scope, unique record IDs, and valid required fields and record collections. Manifest-specific fields require the `astraflow.flow-manifest` format discriminator; malformed manifests are rejected instead of being treated as empty CLI reports. Factory-only registrations remain unknown edges. A missing relationship only means it was not present in the captured snapshot; it does not prove that application behavior is impossible.

## Assertion migration analysis

The 2.4.0 release adds `astraflow assertions analyze`, a read-only analysis of fluent assertion calls in C# source. It scans one C# file, a `.csproj`, `.sln`, `.slnx`, or a directory recursively. If `path` is omitted, it scans the current directory.

```bash
astraflow assertions analyze
astraflow assertions analyze ./src/Checkout
astraflow assertions analyze ./src/Checkout/PaymentTests.cs --format json
```

In 2.6.0, select a restored single-target `.csproj` to resolve assertion receivers from referenced projects. The analyzer checks existing `bin/Debug/<tfm>` and `bin/Release/<tfm>` outputs of the selected project for DLLs named by restored project compile placeholders. It reads metadata only. Missing, mismatched or ambiguous outputs can leave calls unknown (`AFCLI2404`). A build can be stale, so verify suggestions against current code. The CLI never builds the project.

Reports include a schema version, relative locations, method names, classifications, and safe suggestions. When a single-target project is selected and its existing restore assets are available, the command reads package compile metadata for Roslyn binding. A small set of string equality calls has a behavior-verified AstraFlow mapping; other bound calls require manual review and unresolved calls remain unknown. The command never runs MSBuild, restore, project targets, generators, scripts, or inspected project code, and it never edits source files. Syntax errors, conditional branches, and unevaluated project settings keep results partial. Output omits source expressions and literal values.

| Exit code | Meaning |
| --- | --- |
| `0` | Reserved for a complete analysis; current reports remain partial. |
| `2` | Analysis is partial or at least one finding needs review. |
| `1` | The command, path, output option, or scan encountered a usage or operational error. |

The Roslyn analysis dependency is confined to `AstraFlow.Cli`; `AstraFlow.Assertions` remains dependency-free.

## Output Formats

- **`text`:** Compact human-readable summary for interactive terminal sessions.
- **`markdown`:** Ready to append to pull request summaries or GitHub Step Summaries.
- **`json`:** Deterministic camelCase JSON payload compatible with `astraflow diff` and custom scripts.
- **`sarif`:** Static Analysis Results Interchange Format (`validate`, `inspect`, `report`) for security and code-quality dashboards.

## Related Guides

- Inspect live DI state at runtime in [Startup Diagnostics & Health Reports](/docs/diagnostics).
- Enforce build-time checks inside your IDE via [Build-Time Roslyn Analyzers](/docs/analyzers).

## Editable feature starter

Use AstraFlow.Cli 2.7.0 with .NET 10. Start in a trusted empty directory outside any parent build customizations.

```sh
astraflow feature add CreateProduct
astraflow feature add CreateProduct --write
astraflow feature inspect CreateProduct
dotnet test CreateProduct/Tests
dotnet run --project CreateProduct/Api -- --urls http://127.0.0.1:5108
```

POST `{"name":" Ada ","notes":"example"}` to `/preview` for a trimmed name. The host rejects names over 100 characters. The command validator rejects empty names and names over 80. Test 80, 81, 100 and 101 separately. Edit `Api/Feature.cs` for the request, generated mapping declaration, command, rules and handler. Keep authorization, binding, error responses and persistence explicit before replacing the stateless preview with a write. Tests own expected outcomes.

Preview creates nothing. Use an uppercase initial and up to 64 ASCII letters or digits. An optional existing parent directory follows the name. Writing refuses existing destinations. For an existing project, preview `astraflow feature add Book ./MyApp --preset slice` or use `--preset crud` for four operations. Add `--write` to create the files. Register the operations you intend to expose. The slice reserves Input, Output, Task, CancellationToken and IFeature. Run `astraflow doctor ./MyApp` or `astraflow explain Book ./MyApp` to review feature registrations by simple name.

Inspection reads C# syntax under a directory, skipping linked entries, hidden directories, bin, obj and node_modules. It lists selected contracts, simple length annotations and direct RuleFor length chains. A question mark means an unresolved limit. Aliases, conditional rules and generated code may be missed. Review the two owners independently. This report cannot prove runtime registration or policy equivalence.
