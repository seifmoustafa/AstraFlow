param(
    [string]$Configuration = "Release",
    [string]$PreviousVersion = "1.13.1",
    [string]$CurrentVersion,
    [string]$WorkRoot = (Join-Path ([System.IO.Path]::GetTempPath()) "AstraFlowUpgradeSmoke"),
    [switch]$AllowMissingPreviousPackages,
    [string]$PreviousPackageRoot
)

$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")

if ([string]::IsNullOrWhiteSpace($CurrentVersion)) {
    [xml]$props = Get-Content -LiteralPath (Join-Path $repoRoot "Directory.Build.props")
    $CurrentVersion = $props.Project.PropertyGroup.Version
}

if ([string]::IsNullOrWhiteSpace($CurrentVersion)) {
    throw "Could not determine current package version from Directory.Build.props."
}

$packages = @(
    "AstraFlow.Contracts",
    "AstraFlow.Mediator",
    "AstraFlow.Mapper",
    "AstraFlow.Mapper.Conventions",
    "AstraFlow.Mapper.EntityFrameworkCore",
    "AstraFlow.Diagnostics",
    "AstraFlow.AspNetCore",
    "AstraFlow.Security",
    "AstraFlow.FluentValidation",
    "AstraFlow.OpenTelemetry",
    "AstraFlow.Testing",
    "AstraFlow.Analyzers",
    "AstraFlow.Generators",
    "AstraFlow"
)

# Assertions first shipped in 2.4.0. Exercise existing consumer calls on both sides
# of an upgrade when the baseline already provided the package.
$hasAssertions = [version]($PreviousVersion -split '[-+]')[0] -ge [version]'2.4.0'
$newInCurrentVersionPackages = @()
if ($hasAssertions) {
    $packages += "AstraFlow.Assertions"
} else {
    $newInCurrentVersionPackages += "AstraFlow.Assertions"
}

# Keep restored assembly paths below the Windows MSBuild path limit even for prereleases.
$runRoot = Join-Path $WorkRoot ([guid]::NewGuid().ToString("N"))
$localSource = Join-Path $runRoot "local-packages"
$restorePackages = Join-Path $runRoot "packages"
$sample = Join-Path $runRoot "consumer"
$config = Join-Path $runRoot "nuget.config"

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
}

function Copy-CurrentPackage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageId
    )

    $packagePath = Join-Path $repoRoot "src\$PackageId\bin\$Configuration\$PackageId.$CurrentVersion.nupkg"
    if (-not (Test-Path -LiteralPath $packagePath)) {
        throw "Current package is missing. Pack first: $packagePath"
    }

    Copy-Item -LiteralPath $packagePath -Destination $localSource -Force
}

function Add-AstraFlowPackageVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageId,

        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    $exactVersion = "[$Version]"
    Invoke-DotNetStep "Add $PackageId $Version" @(
        "add",
        $project.FullName,
        "package",
        $PackageId,
        "--version",
        $exactVersion,
        "--no-restore"
    )
}

if (Test-Path -LiteralPath $runRoot) {
    Remove-Item -LiteralPath $runRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $localSource | Out-Null
New-Item -ItemType Directory -Force -Path $restorePackages | Out-Null

foreach ($packageId in $packages) {
    Copy-CurrentPackage -PackageId $packageId
}

foreach ($packageId in $newInCurrentVersionPackages) {
    Copy-CurrentPackage -PackageId $packageId
}

$globalPackagesRoot = Join-Path $env:USERPROFILE ".nuget\packages"
foreach ($packageId in $packages) {
    $normalizedPackageId = $packageId.ToLowerInvariant()
    if ($PreviousPackageRoot) {
        $previous = @(Get-ChildItem -LiteralPath $PreviousPackageRoot -Recurse -File -Filter "$packageId.$PreviousVersion.nupkg")
        if ($previous.Count -ne 1) { throw "Expected exactly one $packageId.$PreviousVersion.nupkg under $PreviousPackageRoot." }
        Copy-Item -LiteralPath $previous[0].FullName -Destination $localSource
        continue
    }
    $cachedPreviousPackage = Join-Path $globalPackagesRoot "$normalizedPackageId\$PreviousVersion\$normalizedPackageId.$PreviousVersion.nupkg"
    if (Test-Path -LiteralPath $cachedPreviousPackage) {
        Copy-Item -LiteralPath $cachedPreviousPackage -Destination $localSource -Force
    }
}

$nugetConfig = @(
    '<?xml version="1.0" encoding="utf-8"?>',
    '<configuration>',
    '  <packageSources>',
    '    <clear />',
    "    <add key=""local"" value=""$localSource"" />",
    "    <add key=""global-cache"" value=""$globalPackagesRoot"" />",
    '    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />',
    '  </packageSources>',
    '</configuration>'
)
Set-Content -LiteralPath $config -Value $nugetConfig -Encoding UTF8

Invoke-DotNetStep "Create upgrade smoke consumer" @("new", "console", "--framework", "net10.0", "--output", $sample, "--no-restore")
$project = Get-ChildItem -LiteralPath $sample -Filter "*.csproj" | Select-Object -First 1
if ($null -eq $project) {
    throw "Could not find generated project in $sample."
}

$programPath = Join-Path $sample "Program.cs"
$program = @'
#if HAS_ASSERTIONS
using AstraFlow.Assertions;
#endif
using AstraFlow.Mediator;
using AstraFlow.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;

#if HAS_ASSERTIONS
int? status = 201;
status.Should().BeOneOf(200, 201);
#endif

var services = new ServiceCollection();
services.AddAstraFlowMediator(typeof(Program));
services.AddAstraFlowOpenTelemetry(options => options.Enabled = false);
using var provider = services.BuildServiceProvider();

var mediator = provider.GetRequiredService<IMediator>();
var response = await mediator.Send(new UpgradeQuery("ok"));
if (response != "handled:ok")
{
    throw new InvalidOperationException("Response request failed.");
}

await mediator.Send(new UpgradeCommand());

var values = new List<int>();
await foreach (var value in mediator.CreateStream(new UpgradeStream(2)))
{
    values.Add(value);
}

if (!values.SequenceEqual(new[] { 0, 1 }))
{
    throw new InvalidOperationException("Stream request failed.");
}

await mediator.Publish(new UpgradeNotification());
Console.WriteLine("AstraFlow upgrade smoke passed.");

/// <summary>Request used to verify upgraded mediator dispatch.</summary>
/// <param name="Value">The request value.</param>
public sealed record UpgradeQuery(string Value) : IRequest<string>;

/// <summary>Handles the upgrade smoke query.</summary>
public sealed class UpgradeQueryHandler : IRequestHandler<UpgradeQuery, string>
{
    /// <summary>Returns the query value with the smoke handler marker.</summary>
    /// <param name="request">The incoming query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public Task<string> Handle(UpgradeQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult($"handled:{request.Value}");
    }
}

/// <summary>Command used to verify upgraded command dispatch.</summary>
public sealed record UpgradeCommand : IRequest;

/// <summary>Handles the upgrade smoke command.</summary>
public sealed class UpgradeCommandHandler : IRequestHandler<UpgradeCommand>
{
    /// <summary>Completes the command without side effects.</summary>
    /// <param name="request">The incoming command.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public Task Handle(UpgradeCommand request, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

/// <summary>Stream request used to verify upgraded streaming dispatch.</summary>
/// <param name="Count">The number of values to produce.</param>
public sealed record UpgradeStream(int Count) : IStreamRequest<int>;

/// <summary>Handles the upgrade smoke stream request.</summary>
public sealed class UpgradeStreamHandler : IStreamRequestHandler<UpgradeStream, int>
{
    /// <summary>Produces the requested sequence of values.</summary>
    /// <param name="request">The incoming stream request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async IAsyncEnumerable<int> Handle(
        UpgradeStream request,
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

/// <summary>Notification used to verify upgraded publish dispatch.</summary>
public sealed record UpgradeNotification : INotification;

/// <summary>Handles the upgrade smoke notification.</summary>
public sealed class UpgradeNotificationHandler : INotificationHandler<UpgradeNotification>
{
    /// <summary>Completes notification handling without side effects.</summary>
    /// <param name="notification">The published notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public Task Handle(UpgradeNotification notification, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
'@
if ($hasAssertions) {
    $program = "#define HAS_ASSERTIONS`n" + $program
}
Set-Content -LiteralPath $programPath -Value $program -Encoding UTF8

foreach ($packageId in $packages) {
    Add-AstraFlowPackageVersion -PackageId $packageId -Version $PreviousVersion
}

try {
    Invoke-DotNetStep "Restore previous-version consumer" @("restore", $project.FullName, "--configfile", $config, "--disable-parallel", "-v:minimal", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Build previous-version consumer" @("build", $project.FullName, "--no-restore", "-v:minimal", "/m:1", "/p:UseSharedCompilation=false", "/p:RestorePackagesPath=$restorePackages")
    Invoke-DotNetStep "Run previous-version consumer" @("run", "--project", $project.FullName, "--no-build")
}
catch {
    if ($AllowMissingPreviousPackages) {
        Write-Warning "Skipping previous-version upgrade smoke because the $PreviousVersion package set could not be restored. $($_.Exception.Message)"
        return
    }

    throw
}

foreach ($packageId in $packages) {
    Add-AstraFlowPackageVersion -PackageId $packageId -Version $CurrentVersion
}

foreach ($packageId in $newInCurrentVersionPackages) {
    Add-AstraFlowPackageVersion -PackageId $packageId -Version $CurrentVersion
}

Invoke-DotNetStep "Restore upgraded consumer" @("restore", $project.FullName, "--configfile", $config, "--disable-parallel", "-v:minimal", "/p:RestorePackagesPath=$restorePackages")
Invoke-DotNetStep "Build upgraded consumer" @("build", $project.FullName, "--no-restore", "-v:minimal", "/m:1", "/p:UseSharedCompilation=false", "/p:RestorePackagesPath=$restorePackages")
Invoke-DotNetStep "Run upgraded consumer" @("run", "--project", $project.FullName, "--no-build")

Write-Host "AstraFlow upgrade smoke passed from $PreviousVersion to $CurrentVersion."
