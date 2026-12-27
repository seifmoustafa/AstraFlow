# Building features with AstraFlow

The 2.7.0 candidate adds optional packages. Use a matching local feed while the candidate is unpublished. Existing applications can keep their current request, validation, persistence and HTTP conventions.

## Start from an empty directory

Install the candidate AstraFlow.Cli tool, then preview and create a .NET 10 host. Run the commands in a writable directory. Use a NuGet configuration that can resolve the matching candidate packages.

```sh
astraflow feature add RegisterDevice --preset minimal
astraflow feature add RegisterDevice --preset minimal --write
dotnet test RegisterDevice/Tests
astraflow feature add RegisterDevice --preset minimal --check
dotnet run --project RegisterDevice/Api
```

The generated HTTP tests call the same `FeatureStartup.Configure` and `FeatureStartup.Map` methods as the host. Keep service and route changes there so both paths exercise them. The Minimal API and MVC presets expose a stateless POST at `/preview`. A name can have up to 100 characters on the wire and 80 in the command. Notes are limited to 500. The preview trims the name. Add host authorization, binding and response policies before exposing a real write. The worker executes one example in an async scope, then stops. The library supplies the feature without an executable host. Each of these four presets includes editable tests.

| Preset | Output |
| --- | --- |
| minimal | Minimal API, command, validator, generated mapping and tests |
| mvc | Controller and a separate command pipeline with tests |
| worker | Hosted service with scoped dispatch and tests |
| library | Class library and tests |
| slice | One operation in an existing project |
| crud | Four operations with an application-owned store interface |

AstraFlow.Templates supplies a smaller project using plain records. Install the template package with `dotnet new install path/to/AstraFlow.Templates.2.7.0.nupkg` and create a project with `dotnet new astraflow-api -n DeviceApi`. Open the generated project in Visual Studio or another editor. This template uses the .NET SDK project template format.

## Add one feature to an existing solution

Start in the solution directory. For an existing .NET 10 console app in `MyApp`, reference AstraFlow.Features and Microsoft.Extensions.DependencyInjection. Preview with `astraflow feature add Price ./MyApp --preset slice`. Check the proposed files before adding `--write`. The command leaves the project file and entry point alone.

Run `astraflow feature add Price ./MyApp --preset slice --write`. The SDK includes the new C# file automatically in projects using the standard compile glob. For a console entry point, try the following code.

```csharp
using AstraFlow.Features;
using AstraFlow.Mediator;
using Features.Price;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddAstraFlowMediator();
services.AddAstraFlowFeature<Price, Input, Output>();
using var root = services.BuildServiceProvider(validateScopes: true);
using var scope = root.CreateScope();
var price = scope.ServiceProvider.GetRequiredService<Feature<Price, Input, Output>>();
var result = await price.RunAsync(new Input(" Sample "));
Console.WriteLine(result.Accepted);
```

Register mediator services once. Inject `Feature<Price, Input, Output>` in a scoped service and call `RunAsync(input, token)`. The adapter creates a `FeatureRequest<Price, Input, Output>`. Target that type when registering closed pipeline behaviors. An operation can share its input and output with another operation without sharing a handler. Use regular IRequest handlers for contracts that already implement them.

The CRUD preset creates Find, Create, Update and Delete inputs and four implementations. Supply IStore and register only the permitted operations. It creates no database, routes or implicit access rules. The example syntax uses C# 12 or later.

## Inspect and update

```sh
astraflow doctor ./MyApp
astraflow explain RegisterDeviceCommand ./MyApp
astraflow feature inspect ./MyApp
```

Doctor and Explain also match direct `IFeature<TInput, TOutput>` declarations to explicit `AddAstraFlowFeature<TOperation, TInput, TOutput>` calls by operation name. Calls in unused code can appear as candidates. Doctor follows local interface declarations and flags missing or ambiguous handler candidates. Explain lists matching handlers, closed behaviors and validators. These are partial source checks using simple names. Runtime registration, external contracts, open behaviors and ordering require separate verification.

Use `--check` to compare expected files without writing. It reports changed or missing files, ignores extra files and never displays their contents. To regenerate, write the same feature under a fresh parent and review the diff with your usual tools. The CLI refuses an existing destination and never edits a solution, project or startup file automatically.

Use `--restore-missing` with the original name, parent and preset to recreate only absent files in existing project folders. This explicit write uses exclusive file creation and never replaces edited files. Check the preset first. Recovery does not infer renames or roll back earlier creations if a later file cannot be created.

## Send a batch

Call `await sender.SendBatchAsync<Response>(requests, token)` for a finite sequence of typed requests. Each item uses the ordinary pipeline in the same scope. Results follow input order. Cancellation and exceptions stop dispatch without rolling back earlier writes. For notifications the existing sequential and bounded parallel strategies remain available. Avoid sharing mutable scoped services across concurrent handlers.
