param(
    [string]$Configuration = "Release",
    [string]$Version,
    [string]$WorkRoot = (Join-Path ([System.IO.Path]::GetTempPath()) "AstraFlowInstallCheck"),
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$props = Get-Content -LiteralPath (Join-Path $repoRoot "Directory.Build.props")
    $Version = $props.Project.PropertyGroup.Version
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    throw "Could not determine package version from Directory.Build.props."
}

Write-Host "==> Verify packaged documentation version pins"
& (Join-Path $PSScriptRoot "verify-packaged-doc-version-pins.ps1") -Configuration $Configuration -Version $Version

$localSource = Join-Path $repoRoot ".dotnet-cli-home\local-packages\$Version"
$checkRootName = if ($NoRestore) { $Version } else { "$Version-$([guid]::NewGuid().ToString("N").Substring(0, 8))" }
$checkRoot = Join-Path $WorkRoot $checkRootName
$restorePackages = Join-Path $checkRoot "packages"
$config = Join-Path $checkRoot "nuget.config"

function Invoke-DotNetStep {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    Write-Host "==> $Name"
    & dotnet @Arguments | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE."
    }
    if ($Arguments[0] -eq 'restore') {
        & "$PSScriptRoot/verify-restored-graph.ps1" -Project $Arguments[1]
    }
}

function Copy-Package {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageId
    )

    $packagePath = Join-Path $repoRoot "src\$PackageId\bin\$Configuration\$PackageId.$Version.nupkg"
    if (-not (Test-Path -LiteralPath $packagePath)) {
        throw "Expected package does not exist: $packagePath"
    }

    Copy-Item -LiteralPath $packagePath -Destination $localSource -Force
}

function Initialize-LocalSource {
    if (Test-Path -LiteralPath $checkRoot) {
        Remove-Item -LiteralPath $checkRoot -Recurse -Force
    }

    if (Test-Path -LiteralPath $localSource) {
        Remove-Item -LiteralPath $localSource -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $localSource | Out-Null
    New-Item -ItemType Directory -Force -Path $checkRoot | Out-Null
    New-Item -ItemType Directory -Force -Path $restorePackages | Out-Null

    Copy-Package "AstraFlow.Contracts"
    Copy-Package "AstraFlow.Mediator"
    Copy-Package "AstraFlow.Mapper"
    Copy-Package "AstraFlow.Security"
    Copy-Package "AstraFlow.Mapper.Conventions"
    Copy-Package "AstraFlow.Mapper.EntityFrameworkCore"
    Copy-Package "AstraFlow.Diagnostics"
    Copy-Package "AstraFlow.AspNetCore"
    Copy-Package "AstraFlow.FluentValidation"
    Copy-Package "AstraFlow.OpenTelemetry"
    Copy-Package "AstraFlow.Testing"
    Copy-Package "AstraFlow.Features"
    Copy-Package "AstraFlow.Templates"
    Copy-Package "AstraFlow.Assertions.Http"
    Copy-Package "AstraFlow.Testing.AspNetCore"
    Copy-Package "AstraFlow.Authorization"
    Copy-Package "AstraFlow.Caching"
    Copy-Package "AstraFlow.Resilience"
    Copy-Package "AstraFlow.Messaging"
    Copy-Package "AstraFlow.Messaging.Bus"
    Copy-Package "AstraFlow.Bus"
    Copy-Package "AstraFlow.Messaging.RabbitMQ"
    Copy-Package "AstraFlow.Transport"
    Copy-Package "AstraFlow.Messaging.Delivery"
    Copy-Package "AstraFlow.Delivery"
    Copy-Package "AstraFlow.Workflows"
    Copy-Package "AstraFlow.Scheduling"
    Copy-Package "AstraFlow.Outbox"
    Copy-Package "AstraFlow.Messaging.Testing"
    Copy-Package "AstraFlow.Messaging.Diagnostics"
    Copy-Package "AstraFlow.Outbox.EntityFrameworkCore"
    Copy-Package "AstraFlow.Assertions"
    Copy-Package "AstraFlow.Analyzers"
    Copy-Package "AstraFlow.Generators"
    Copy-Package "AstraFlow.Cli"
    Copy-Package "AstraFlow"

    $lines = @(
        '<?xml version="1.0" encoding="utf-8"?>',
        '<configuration>',
        '  <packageSources>',
        '    <clear />',
        "    <add key=""local"" value=""$([Security.SecurityElement]::Escape($localSource))"" />",
        '    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />',
        '  </packageSources>',
        '  <packageSourceMapping>',
        '    <packageSource key="local">',
        '      <package pattern="AstraFlow" />',
        '      <package pattern="AstraFlow.*" />',
        '    </packageSource>',
        '    <packageSource key="nuget.org"><package pattern="*" /></packageSource>',
        '  </packageSourceMapping>',
        '</configuration>'
    )

    Set-Content -LiteralPath $config -Value $lines -Encoding UTF8
}

function New-ConsumerProject {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Framework,

        [Parameter(Mandatory = $true)]
        [string]$Template
    )

    $frameworkName = $Framework.Replace(".", "")
    $sample = Join-Path $checkRoot ("af-$frameworkName-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
    Invoke-DotNetStep "Create $Framework $Template sample" @("new", $Template, "--output", $sample, "--no-restore")

    $project = Get-ChildItem -LiteralPath $sample -Filter "*.csproj" | Select-Object -First 1
    if ($null -eq $project) {
        throw "Could not find generated project in $sample."
    }

    # The classlib template creates a public Class1 without XML documentation. Remove
    # that placeholder so the strict documentation build checks the package consumer,
    # not an unused template type.
    Get-ChildItem -LiteralPath $sample -Filter "Class1.cs" -File | Remove-Item -Force

    [xml]$projectXml = Get-Content -LiteralPath $project.FullName
    $propertyGroup = $projectXml.SelectSingleNode("/Project/PropertyGroup")
    if ($null -eq $propertyGroup) {
        $propertyGroup = $projectXml.CreateElement("PropertyGroup")
        [void]$projectXml.Project.AppendChild($propertyGroup)
    }

    $targetFrameworkNode = $projectXml.SelectSingleNode("/Project/PropertyGroup/TargetFramework")
    if ($null -eq $targetFrameworkNode) {
        $targetFrameworkNode = $projectXml.CreateElement("TargetFramework")
        [void]$propertyGroup.AppendChild($targetFrameworkNode)
    }

    $targetFrameworkNode.InnerText = $Framework

    $langVersionNode = $projectXml.SelectSingleNode("/Project/PropertyGroup/LangVersion")
    if ($null -eq $langVersionNode) {
        $langVersionNode = $projectXml.CreateElement("LangVersion")
        [void]$propertyGroup.AppendChild($langVersionNode)
    }

    $langVersionNode.InnerText = "latest"

    # Consumer smoke fixtures intentionally contain public sample handlers and DTOs;
    # XML API documentation is enforced for AstraFlow packages, not these fixtures.
    $noWarnNode = $projectXml.SelectSingleNode("/Project/PropertyGroup/NoWarn")
    if ($null -eq $noWarnNode) {
        $noWarnNode = $projectXml.CreateElement("NoWarn")
        [void]$propertyGroup.AppendChild($noWarnNode)
    }
    $noWarnNode.InnerText = "`$(NoWarn);1591"

    $projectXml.Save($project.FullName)

    return $project.FullName
}

function Add-AstraFlowPackage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Project,

        [Parameter(Mandatory = $true)]
        [string]$PackageId
    )

    Invoke-DotNetStep "Add $PackageId to $(Split-Path -Leaf $Project)" @("add", $Project, "package", $PackageId, "--version", $Version, "--no-restore")
}

function Set-MediatorSmokeProgram {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Project
    )

    $projectDirectory = Split-Path -Parent $Project
    $programPath = Join-Path $projectDirectory "Program.cs"
    $program = @'
using AstraFlow.Assertions;
using AstraFlow.Diagnostics;
using AstraFlow.Mediator;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;

var services = new ServiceCollection();
services.AddAstraFlowMapper(Array.Empty<Type>());
services.AddAstraFlowConventionMapping(catalog =>
    catalog.CreateMap<SmokeSource, SmokeDestination>().AllowUnmappedSource(s => s.LegacyCode));
services.AddAstraFlowMediator(typeof(Program));
services.AddAstraFlowDiagnostics(options =>
{
    options.ValidateRequestCoverage = false;
    options.ValidateMappingCatalog = false;
});
using var provider = services.BuildServiceProvider();

var mediator = provider.GetRequiredService<IMediator>();
var plan = provider.GetRequiredService<IMappingPlanProvider>().GetMappingPlans().Single();
var omission = plan.Findings.Single();
if (omission.Code != "AFC020" || omission.Member != nameof(SmokeSource.LegacyCode) ||
    omission.Severity != MappingPlanFindingSeverity.Info)
{
    throw new InvalidOperationException("Convention mapping omission was not recorded.");
}
Console.WriteLine("AstraFlow convention mapping omission package smoke passed.");

var response = await mediator.Send(new SmokeQuery("response"));
if (response != "handled:response")
{
    throw new InvalidOperationException("Response request failed.");
}
response.Should().Be("handled:response");

await mediator.Send(new SmokeCommand("void"));

var streamValues = new List<int>();
await foreach (var value in mediator.CreateStream(new SmokeStream(3)))
{
    streamValues.Add(value);
}

if (!streamValues.SequenceEqual(new[] { 0, 1, 2 }))
{
    throw new InvalidOperationException("Stream request failed.");
}

await mediator.Publish(new SmokeNotification("notification"));

var mapped = SmokeMaps.Map(new SmokeMappingSource { Name = "Ada", Count = 3 });
if (mapped.Name != "Ada" || mapped.Count != 3)
{
    throw new InvalidOperationException("Generated mapping failed.");
}

var itemId = Guid.NewGuid();
var createdAt = DateTime.UtcNow;
var responseModel = SmokeWorkItemMaps.ToResponse(new SmokeWorkItem
{
    Id = itemId,
    CreatedAt = createdAt,
    Title = "Package consumer",
    DueAt = null
});
if (responseModel.Id != itemId || responseModel.CreatedAt != createdAt || responseModel.Title != "Package consumer" || responseModel.DueAt is not null)
{
    throw new InvalidOperationException("Inherited entity to positional record mapping failed.");
}

Console.WriteLine("AstraFlow mediator package smoke passed.");
Console.WriteLine("AstraFlow generated mapping package smoke passed.");
Console.WriteLine("AstraFlow inherited entity to positional record smoke passed.");

var reporter = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>();
File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "flow-before.json"), reporter.CreateFlowManifestJson());
services.AddScoped<IRequestHandler<SmokeQuery, string>>(_ => new SmokeQueryHandler());
services.AddAstraFlowDiagnostics(options =>
{
    options.ValidateRequestCoverage = false;
    options.ValidateMappingCatalog = false;
});
using var afterProvider = services.BuildServiceProvider();
File.WriteAllText(
    Path.Combine(AppContext.BaseDirectory, "flow-after.json"),
    afterProvider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateFlowManifestJson());
Console.WriteLine("AstraFlow Diagnostics package produced before/after flow snapshots.");

public sealed record SmokeQuery(string Value) : IRequest<string>;

public sealed class SmokeSource
{
    public int Id { get; set; }
    public int LegacyCode { get; set; }
}

public sealed class SmokeDestination
{
    public int Id { get; set; }
}

public sealed class SmokeQueryHandler : IRequestHandler<SmokeQuery, string>
{
    public Task<string> Handle(SmokeQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult($"handled:{request.Value}");
    }
}

public sealed record SmokeCommand(string Value) : IRequest;

public sealed class SmokeCommandHandler : IRequestHandler<SmokeCommand>
{
    public Task Handle(SmokeCommand request, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

public sealed record SmokeStream(int Count) : IStreamRequest<int>;

public sealed class SmokeStreamHandler : IStreamRequestHandler<SmokeStream, int>
{
    public async IAsyncEnumerable<int> Handle(
        SmokeStream request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var i = 0; i < request.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return i;
        }
    }
}

public sealed record SmokeNotification(string Value) : INotification;

public sealed class SmokeNotificationHandler : INotificationHandler<SmokeNotification>
{
    public Task Handle(SmokeNotification notification, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

public sealed class SmokeMappingSource
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public sealed class SmokeMappingDestination
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public static partial class SmokeMaps
{
    [AstraGenerateMapping]
    public static partial SmokeMappingDestination Map(SmokeMappingSource source);
}

public abstract class SmokeAuditBase<TKey>
{
    public TKey Id { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
}

public sealed class SmokeWorkItem : SmokeAuditBase<Guid>
{
    public string Title { get; set; } = "";
    public DateTime? DueAt { get; set; }
}

public sealed record SmokeWorkItemResponse(Guid Id, string Title, DateTime CreatedAt, DateTime? DueAt);

public static partial class SmokeWorkItemMaps
{
    [AstraGenerateMapping]
    public static partial SmokeWorkItemResponse ToResponse(SmokeWorkItem source);
}
'@

    Set-Content -LiteralPath $programPath -Value $program -Encoding UTF8
}

function Test-CoreConsumer {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Framework,

        [Parameter(Mandatory = $true)]
        [string]$Template
    )

    $project = New-ConsumerProject -Framework $Framework -Template $Template

    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Contracts"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mediator"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mapper"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Security"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mapper.Conventions"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Diagnostics"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Testing"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Assertions"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Analyzers"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Generators"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow"

    Invoke-DotNetStep "Restore $Framework core consumer" @("restore", $project, "--configfile", $config, "--disable-parallel", "-v:minimal", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build $Framework core consumer" @("build", $project, "--no-restore", "-v:minimal", "/m:1", "/p:UseSharedCompilation=false", "/p:RestorePackagesPath=$restorePackages")
}

function Test-NativeCheckoutConsumer {
    $example = Join-Path $repoRoot "examples/NativeCheckout"
    $folder = New-Item -ItemType Directory -Path (Join-Path $checkRoot "NativeCheckout") -Force
    $project = Join-Path $folder.FullName "NativeCheckout.csproj"
    [xml]$checkout = Get-Content (Join-Path $example "NativeCheckout.csproj") -Raw
    [xml]$messaging = Get-Content (Join-Path $repoRoot "examples/Messaging/Messaging.csproj") -Raw
    $di = 'Microsoft.Extensions.DependencyInjection'
    $hostVersion = $checkout.SelectSingleNode("//PackageReference[@Include='$di']").Version
    if (!$hostVersion -or $messaging.SelectSingleNode("//PackageReference[@Include='$di']").Version -ne $hostVersion) {
        throw "Messaging examples must exercise the same explicit host DI version."
    }

    # Keep the example's direct host dependencies. A transitive-only restore can hide NU1605.
    $references = @($checkout.SelectNodes("//ProjectReference"))
    if ($references.Count -ne 9) { throw "Expected nine native messaging projects." }
    foreach ($reference in $references) {
        $package = $checkout.CreateElement('PackageReference')
        $package.SetAttribute('Include', [IO.Path]::GetFileNameWithoutExtension($reference.Include))
        $package.SetAttribute('Version', "[$Version]")
        [void]$reference.ParentNode.ReplaceChild($package, $reference)
    }
    $ef = $checkout.CreateElement('PackageReference')
    $ef.SetAttribute('Include', 'AstraFlow.Outbox.EntityFrameworkCore')
    $ef.SetAttribute('Version', "[$Version]")
    [void]$checkout.SelectSingleNode("//ItemGroup").AppendChild($ef)
    $checkout.Save($project)
    Copy-Item (Join-Path $example "Program.cs") $folder.FullName -Force
    Invoke-DotNetStep "Restore native checkout with EF outbox" @("restore", $project, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
    foreach ($dependency in $checkout.SelectNodes("//PackageReference[starts-with(@Include, 'AstraFlow.')]")) {
        $id = $dependency.Include
        $archive = "$id.$Version.nupkg"
        $restored = Join-Path $restorePackages "$id/$Version/$archive".ToLowerInvariant()
        if ((Get-FileHash -LiteralPath $restored).Hash -ne (Get-FileHash -LiteralPath (Join-Path $localSource $archive)).Hash) {
            throw "Restored archive differs from the candidate for $id."
        }
    }
    Invoke-DotNetStep "Build native checkout with EF outbox" @("build", $project, "--no-restore", "/p:RestorePackagesPath=$restorePackages", "/p:ImplicitUsings=enable", "/p:Nullable=enable")
}

function Test-AllConsumer {
    $project = New-ConsumerProject -Framework "net10.0" -Template "console"

    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Contracts"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mediator"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mapper"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Security"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mapper.Conventions"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Diagnostics"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.AspNetCore"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.FluentValidation"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.OpenTelemetry"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Testing"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Assertions"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Analyzers"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Generators"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Mapper.EntityFrameworkCore"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Features"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Assertions.Http"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Testing.AspNetCore"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Authorization"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Caching"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Resilience"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging.Bus"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging.RabbitMQ"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging.Delivery"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Workflows"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Scheduling"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Outbox"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging.Testing"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Messaging.Diagnostics"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Outbox.EntityFrameworkCore"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow"

    # Exercise the DependencyInjection version supplied by the packed Mediator dependency graph.
    Set-MediatorSmokeProgram -Project $project

    Invoke-DotNetStep "Restore net10.0 all-package consumer" @("restore", $project, "--configfile", $config, "--disable-parallel", "-v:minimal", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build net10.0 all-package consumer" @("build", $project, "--no-restore", "-v:minimal", "/m:1", "/p:UseSharedCompilation=false", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Run net10.0 all-package consumer" @("run", "--project", $project, "--no-build")
    $script:FlowManifestOutputDirectory = Join-Path (Split-Path -Parent $project) "bin\Debug\net10.0"
}

function Test-AssertionsOnlyConsumer {
    $project = New-ConsumerProject -Framework "net8.0" -Template "console"
    Add-AstraFlowPackage -Project $project -PackageId "AstraFlow.Assertions"

    $programPath = Join-Path (Split-Path -Parent $project) "Program.cs"
    $program = @'
using AstraFlow.Assertions;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

201.Should().Be(201);
int? status = 201;
status.Should().BeOneOf(200, 201);
status.Should().NotBeOneOf(400, 500).NotBeOneOf(new[] { 400, 500 }, "operation {0} failed", 1);
status.Should().BeOneOf(new[] { 200, 201 }, "operation {0} succeeded", 1);
new[] { 1, 2, 3 }.Should().Contain(1, 3);
((Action)(() => throw new InvalidOperationException("sample failure")))
    .Should()
    .Throw<InvalidOperationException>()
    .WithMessage("*sample failure*");

Console.WriteLine("AstraFlow.Assertions standalone package smoke passed.");

await ValuesAsync().Should().CompleteWithinAsync(TimeSpan.FromSeconds(1));
await ValuesAsync().Should().NotThrowWithinAsync(TimeSpan.FromSeconds(1));
await PendingAsync().Should().NotCompleteWithinAsync(TimeSpan.FromMilliseconds(10));
await ThrowsAsync().Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1));
Console.WriteLine("AstraFlow.Assertions timed async-enumerable package smoke passed.");

static async IAsyncEnumerable<int> ValuesAsync()
{
    yield return 1;
    await Task.Yield();
}

static async IAsyncEnumerable<int> PendingAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    yield return 1;
    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
}

static async IAsyncEnumerable<int> ThrowsAsync()
{
    yield return 1;
    await Task.Yield();
    throw new InvalidOperationException("consumer smoke failure");
}
'@
    Set-Content -LiteralPath $programPath -Value $program -Encoding UTF8

    Invoke-DotNetStep "Restore standalone AstraFlow.Assertions consumer" @("restore", $project, "--configfile", $config, "--disable-parallel", "-v:minimal", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build standalone AstraFlow.Assertions consumer" @("build", $project, "--no-restore", "-v:minimal", "/m:1", "/p:UseSharedCompilation=false", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Run standalone AstraFlow.Assertions consumer" @("run", "--project", $project, "--no-build")
}

function Test-CliTool {
    $toolPath = Join-Path $checkRoot "tools"
    New-Item -ItemType Directory -Force -Path $toolPath | Out-Null

    Invoke-DotNetStep "Install AstraFlow.Cli tool" @(
        "tool",
        "install",
        "AstraFlow.Cli",
        "--version",
        $Version,
        "--tool-path",
        $toolPath,
        "--configfile",
        $config
    )

    $command = Join-Path $toolPath "astraflow.exe"
    if (-not (Test-Path -LiteralPath $command)) {
        $command = Join-Path $toolPath "astraflow"
    }

    if (-not (Test-Path -LiteralPath $command)) {
        throw "Could not find installed astraflow tool in $toolPath."
    }

    foreach ($preset in 'minimal', 'mvc', 'worker', 'library') {
        $firstTest = [Diagnostics.Stopwatch]::StartNew()
        $name = "CreateProduct$preset"
        & $command feature add $name $checkRoot --preset $preset --write
        if ($LASTEXITCODE -ne 0) { throw "Unable to create $preset starter." }
        & $command feature add $name $checkRoot --preset $preset --check
        if ($LASTEXITCODE -ne 0) { throw "Unexpected $preset starter content." }
        $starter = Join-Path $checkRoot "$name/Tests/Tests.csproj"
        Invoke-DotNetStep "Restore $preset starter" @("restore", $starter, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
        Invoke-DotNetStep "Test $preset starter" @("test", $starter, "--no-restore", "-c", $Configuration, "/p:RestorePackagesPath=$restorePackages")
        Write-Host "$preset generation through first passing test (including restore): $($firstTest.ElapsedMilliseconds) ms"
    }

    # Start with a working application, then prove the slice can be customized and removed.
    $app = Join-Path $checkRoot "ExistingConsole"
    Invoke-DotNetStep "Create independent console host" @("new", "console", "-f", "net10.0", "-o", $app, "--no-restore")
    $project = Join-Path $app "ExistingConsole.csproj"
    $program = Join-Path $app "Program.cs"
    $originalProject = [IO.File]::ReadAllBytes($project)
    $originalProgram = [IO.File]::ReadAllBytes($program)
    $slice = Join-Path $app "Quote/Quote.cs"
    & $command feature add Quote $app --preset slice
    if ($LASTEXITCODE -ne 0 -or (Test-Path (Join-Path $app "Quote"))) { throw "Preview modified the console host." }
    & $command feature add Quote $app --preset slice --write
    if ($LASTEXITCODE -ne 0) { throw "Could not add a console operation." }
    if ([Convert]::ToBase64String([IO.File]::ReadAllBytes($project)) -ne [Convert]::ToBase64String($originalProject) -or
        [Convert]::ToBase64String([IO.File]::ReadAllBytes($program)) -ne [Convert]::ToBase64String($originalProgram)) {
        throw "Scaffolding changed the existing project or its entry point."
    }
    Invoke-DotNetStep "Reference only the feature package" @("add", $project, "package", "AstraFlow.Features", "--version", $Version, "--no-restore")
    Invoke-DotNetStep "Add the host service provider" @("add", $project, "package", "Microsoft.Extensions.DependencyInjection", "--version", "10.0.2", "--no-restore")
    @'
using AstraFlow.Features;
using AstraFlow.Mediator;
using Features.Quote;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddAstraFlowMediator();
services.AddAstraFlowFeature<Quote, Input, Output>();
using var root = services.BuildServiceProvider(validateScopes: true);
using var scope = root.CreateScope();
var quote = scope.ServiceProvider.GetRequiredService<Feature<Quote, Input, Output>>();
if (await quote.RunAsync(new Input(" Ada ")) != new Output(true, "Ada") ||
    await quote.RunAsync(new Input("  ")) != new Output(false, ""))
    throw new InvalidOperationException("Unexpected operation result.");
'@ | Set-Content -LiteralPath $program
    Add-Content -LiteralPath $slice -Value "// Local customization"
    $edited = (Get-FileHash $slice).Hash
    & $command feature add Quote $app --preset slice --restore-missing
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash $slice).Hash -ne $edited) { throw "Recovery changed local edits." }
    Invoke-DotNetStep "Restore existing console with slice" @("restore", $project, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Exercise scoped console operation" @("run", "--project", $project, "-c", $Configuration, "--no-restore", "/p:RestorePackagesPath=$restorePackages")
    [IO.File]::WriteAllBytes($program, $originalProgram)
    [IO.File]::WriteAllBytes($project, $originalProject)
    Remove-Item -LiteralPath $slice
    Invoke-DotNetStep "Restore original host without AstraFlow" @("restore", $project, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build after removing slice" @("build", $project, "-c", $Configuration, "--no-restore", "/p:RestorePackagesPath=$restorePackages")

    $hive = Join-Path $checkRoot "template-hive"
    $template = Join-Path $localSource "AstraFlow.Templates.$Version.nupkg"
    $api = Join-Path $checkRoot "TemplateApi"
    Invoke-DotNetStep "Install project template" @("new", "install", $template, "--debug:custom-hive", $hive)
    Invoke-DotNetStep "Create project from template" @("new", "astraflow-api", "-n", "TemplateApi", "-o", $api, "--debug:custom-hive", $hive)
    foreach ($preset in 'slice', 'crud') {
        & $command feature add "Product$preset" $api --preset $preset --write
        if ($LASTEXITCODE -ne 0) { throw "Unable to add $preset to existing project." }
    }
    $previewReport = & $command explain Preview $api
    if ($LASTEXITCODE -ne 0 -or ($previewReport -join "`n") -notmatch 'Preview \| feature registration candidates: 1') {
        throw "The installed CLI could not link the template feature to its registration."
    }
    Invoke-DotNetStep "Restore template" @("restore", $api, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build template with additional operations" @("build", $api, "--no-restore", "-c", $Configuration, "/p:RestorePackagesPath=$restorePackages")

    Write-Host "==> Run AstraFlow.Cli inspect smoke"
    & $command inspect $repoRoot
    if ($LASTEXITCODE -ne 0) {
        throw "AstraFlow.Cli inspect smoke failed with exit code $LASTEXITCODE."
    }

    $beforeManifest = Join-Path $script:FlowManifestOutputDirectory "flow-before.json"
    $afterManifest = Join-Path $script:FlowManifestOutputDirectory "flow-after.json"
    if (-not (Test-Path -LiteralPath $beforeManifest) -or -not (Test-Path -LiteralPath $afterManifest)) {
        throw "The package consumer did not create both flow manifest snapshots."
    }

    Write-Host "==> Run AstraFlow.Cli before/after flow manifest smoke"
    $diffOutput = & $command diff $beforeManifest $afterManifest
    if ($LASTEXITCODE -ne 0) {
        throw "AstraFlow.Cli flow manifest diff smoke failed with exit code $LASTEXITCODE."
    }

    $diffReport = $diffOutput | ConvertFrom-Json
    if ($diffReport.status -ne "changed" -or -not ($diffReport.findings | Where-Object { $_.code -eq "AFCLI2408" })) {
        throw "AstraFlow.Cli flow manifest diff did not report the expected changed partial snapshot."
    }
}

function Test-MessagingPackageIds {
    $ids = [ordered]@{
        'AstraFlow.Bus' = 'AstraFlow.Messaging.Bus'
        'AstraFlow.Transport' = 'AstraFlow.Messaging.RabbitMQ'
        'AstraFlow.Delivery' = 'AstraFlow.Messaging.Delivery'
    }
    foreach ($mode in 'Legacy', 'Current', 'Mixed') {
        $folder = New-Item -ItemType Directory -Force (Join-Path $checkRoot "Messaging$mode")
        $project = Join-Path $folder.FullName 'Consumer.csproj'
        $packages = switch ($mode) {
            Legacy { $ids.Keys }
            Current { $ids.Values }
            Mixed { $ids.Keys; $ids.Values }
        }
        $references = foreach ($id in $packages) {
            "<PackageReference Include=""$id"" Version=""[$Version]"" />"
        }
        @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    $($references -join [Environment]::NewLine)
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $project
        @"
using AstraFlow.Bus;
using AstraFlow.Delivery;
using AstraFlow.Transport;

if (typeof(BusOptions).Assembly.GetName().Name != "AstraFlow.Bus" ||
    typeof(DeliveryFailure<string>).Assembly.GetName().Name != "AstraFlow.Delivery" ||
    typeof(RabbitMqTransport<string>).Assembly.GetName().Name != "AstraFlow.Transport")
    return 1;
return 0;
"@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'Program.cs')
        Invoke-DotNetStep "Restore $mode messaging IDs" @("restore", $project, "--configfile", $config, "/p:RestorePackagesPath=$restorePackages")
        foreach ($tfm in 'net8.0','net9.0','net10.0') {
            Invoke-DotNetStep "Run $mode messaging IDs on $tfm" @("run", "--project", $project, "--no-restore", "-f", $tfm, "-c", $Configuration, "/p:RestorePackagesPath=$restorePackages")
        }
    }
}

if (-not $NoRestore) {
    Initialize-LocalSource
}

Test-CoreConsumer -Framework "netstandard2.0" -Template "classlib"
Test-CoreConsumer -Framework "net8.0" -Template "console"
Test-CoreConsumer -Framework "net9.0" -Template "console"
Test-AllConsumer
Test-MessagingPackageIds
Test-NativeCheckoutConsumer
Test-AssertionsOnlyConsumer
Test-CliTool

Write-Host "AstraFlow package install verification passed for version $Version."
