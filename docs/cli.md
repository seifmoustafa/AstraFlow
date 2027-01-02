# AstraFlow CLI

In 2.6.0, select a restored single-target `.csproj` to resolve assertion receivers from referenced projects. The analyzer checks existing `bin/Debug/<tfm>` and `bin/Release/<tfm>` outputs of the selected project for DLLs named by restored project compile placeholders. It reads metadata only. Missing, mismatched or ambiguous outputs can leave calls unknown (`AFCLI2404`). A build can be stale, so verify suggestions against current code. The CLI never builds the project.

`AstraFlow.Cli` is the command-line package for inspection, reporting, migration assistance, diagnostics diffing, and graph output.

**Available since 2.7.0** — Run `astraflow inspect streams samples/AspNetCoreSample --detail -o json` on a directory or C# file to find stream request, handler and behavior declarations and calls to the validation and telemetry registration methods. This opt-in syntax scan skips comments. Aliases and generated registrations can be missed, and unrelated types with the same names can match. Verify actual service registration and execution order in the running host.

## Review handler candidates

Run `astraflow doctor ./MyApp` and `astraflow explain Fetch ./MyApp` from a directory that includes both the shared interfaces and their implementations. Scanning just a feature folder can hide requests defined through interfaces outside the scan.

Starting with 2.7.1, the inventory follows request and stream handler interfaces by simple name and generic arity. For example, `IQueryHandler<R, Q> : IRequestHandler<Q, R>` links `IQueryHandler<int, Fetch>` to `Fetch`. Multiple inheritance paths to the same request count once per implementation. Conflicting interface names or missing generic interfaces ending in `Handler` can produce an unresolved alias warning. Confirm registrations in the running application.

## Install

During local development, run the CLI from source:

```powershell
dotnet run --project src/AstraFlow.Cli -- inspect AstraFlow.slnx
```

After packing and publishing, install it as a .NET tool:

```powershell
dotnet tool install --global AstraFlow.Cli --version 2.7.1
```

## Commands

```powershell
astraflow inspect [path]
astraflow inspect handlers|notifications|mappings|projections [path] --detail
astraflow validate [path] -o json|markdown|sarif|text
astraflow report [path] -o json|markdown|sarif|text
astraflow diff before.json after.json -o json|markdown|text
astraflow graph [path] --style relational|pipeline|events --group-by module|feature -f|--format mermaid|dot|canvas-json --direction TB|LR -o graph.json
astraflow scan [path] -o json|markdown|text
astraflow assertions analyze [C# file|project|solution|directory] --format text|json
```

## Migration candidate scan

`scan` is a read-only migration aid. The published 2.4.7 release parses C# namespace imports and qualified API type references, and reads explicit `PackageReference` and `PackageVersion` declarations from project, props, and targets XML. Comments, string literals, and unrelated assertion search text do not count as package usage. The scanner does not evaluate MSBuild, run restore, or execute project code. Findings are sorted by item, source path, and type so JSON and Markdown report ordering stays stable.

`assertions analyze` is a read-only migration aid in `2.4.0`. It accepts a `.cs` file, `.csproj`, `.sln`, `.slnx`, or directory and scans C# source without changing it. When a single-target `.csproj` is selected and restored `obj/project.assets.json` exists, the command may read package compile assets for Roslyn symbol binding. JSON output has a versioned schema with `schemaVersion`, `status`, `resolutionContext`, `filesAnalyzed`, and `findings`; each finding has a code, relative source path, one-based line and column, method name when known, classification, and safe suggestion. Text output presents the same findings. Neither output includes source expressions, literal values, or an absolute project path.

## Flow manifest diff

AstraFlow `2.5.0` adds support for two JSON flow manifests produced by `AstraFlow.Diagnostics` alongside the existing CLI inspection-report diff. Manifest diffs report added, removed, and changed registrations, relationships, mapping plans, and mapping members. The snapshot includes mediator request/notification handlers, behaviors, request processors, and exception stages; ordered stages compare positions within their matching service contract. Both manifests must use the same supported `schemaVersion` and `scope`, unique record IDs, and valid required fields and record collections; a manifest cannot be compared with a CLI report.

Flow manifests are explicitly partial snapshots of registrations captured by `AddAstraFlowDiagnostics`, mapper projection metadata, and mapping-plan providers. Create before/after files from the corresponding application or test setup with `CreateFlowManifestJson()`, then pass those files to `astraflow diff`. The CLI reads the saved JSON and does not build or execute consumer projects. A missing relationship means it was not present in the captured snapshot; it does not prove that runtime behavior is impossible. Factory-only handlers remain unknown edges. Manifest diff requires the same supported schema version and scope, unique record IDs, and valid record collections; output includes warning `AFCLI2408` to keep snapshot limits visible.

The analyzer uses Roslyn symbol resolution for source declarations and the CLI host's .NET framework metadata. For one selected single-target project, it can also read package compile references from an existing restore-assets file; it does not evaluate project properties, imports, conditional symbols, source inclusion rules, or referenced project files. It never invokes MSBuild, restore, project targets, source generators, scripts, or inspected project code. Bound string equality calls with a verified ordinal mapping are identified separately; other bound assertion-like calls need manual review, unrelated `Should()` methods are skipped, and calls that cannot be bound remain unknown. The command never rewrites source. Conditional branches, syntax errors, and incomplete metadata keep results partial.

The command exits with `2` when analysis is partial or contains review-required findings, and `1` for invalid usage or an operational error. Reports remain partial because project build conditions and source inclusion rules are not evaluated, even when a verified mapping is found. Compile and test the consumer after adapting reported calls.

`path` is optional. If omitted, the CLI inspects the current directory. `-o json` and `-o text` are also accepted for compatibility with the other CLI commands.

Inspection and report commands emit a stable JSON envelope by default:

```json
{"command":"inspect","timestamp":"2026-06-02T12:00:00.0000000Z","path":"D:\\repo\\AstraFlow\\AstraFlow.slnx","status":"ok"}
```

## Output Fields

| Field | Meaning |
| --- | --- |
| `command` | The command that produced the report. |
| `timestamp` | UTC timestamp for the report. |
| `path` | Absolute path being inspected. |
| `status` | Current command status, such as `ok`, `empty`, `changed`, `candidates`, or `error`. |

## Developer Checks

```powershell
dotnet build src/AstraFlow.Cli/AstraFlow.Cli.csproj
dotnet test tests/AstraFlow.Cli.Tests/AstraFlow.Cli.Tests.csproj
dotnet run --project src/AstraFlow.Cli -- inspect AstraFlow.slnx
```

## Output Formats

- `json`: structured command reports.
- `markdown`: human-readable report tables.
- `sarif`: SARIF 2.1.0 result envelope for validation findings.
- `mermaid`: flowchart output from `graph`.
- `dot`: Graphviz DOT output from `graph`.
- `canvas-json`: structured graph output with module/feature clusters, request/handler/response nodes, notification handlers, mapping and projection nodes, typed ports, available edges, source locations, and graph counts. Pass `-o ./graph.json` (or `--output-file`) to write graph output to a file.

Mermaid graph output defaults to the relational request → handler → response layout when it can read a closed `IRequestHandler<TRequest, TResponse>` declaration from an inspected source line. `Result<T>` response wrappers are unwrapped for the response node label. `--group-by feature` nests flows by module and source feature directory; `--group-by module` groups flows directly under modules. Other handler forms are omitted from the relational view. `--style pipeline` emits the five conceptual execution stages and includes behaviors, handlers, notifications, and projections found by source scanning. `--style events` shows notification handler relationships. Cluster identifiers use a separate `cluster_` namespace to avoid Mermaid subgraph/node identifier collisions.

JSON report and Canvas JSON output use relaxed JSON escaping for readable C# generic signatures. This is intended for CLI data output, not embedding JSON directly into an HTML document; HTML consumers must apply their normal output encoding.

## Editable feature starter · since 2.7.0

Use matching CLI and package versions with .NET 10. Start in a trusted empty directory outside any parent build customizations.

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
