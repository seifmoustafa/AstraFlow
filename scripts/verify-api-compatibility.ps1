param(
    [string]$Configuration = "Release",
    [string]$PreviousVersion = "1.13.1",
    [string]$CurrentVersion,
    [string]$WorkRoot = (Join-Path ([System.IO.Path]::GetTempPath()) "AstraFlowApiCompatibility"),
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
    "AstraFlow.Security",
    "AstraFlow.Mapper.Conventions",
    "AstraFlow.Mapper.EntityFrameworkCore",
    "AstraFlow.Diagnostics",
    "AstraFlow.AspNetCore",
    "AstraFlow.FluentValidation",
    "AstraFlow.OpenTelemetry",
    "AstraFlow.Testing",
    "AstraFlow.Assertions",
    "AstraFlow.Analyzers",
    "AstraFlow.Generators",
    "AstraFlow"
)

if ([version]($PreviousVersion -split '[-+]')[0] -lt [version]'2.4.0') {
    $packages = $packages -ne "AstraFlow.Assertions"
}

function Expand-NuGetPackage {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackagePath,

        [Parameter(Mandatory = $true)]
        [string]$Destination,

        [Parameter(Mandatory = $true)]
        [string]$ExpectedId,

        [Parameter(Mandatory = $true)]
        [string]$ExpectedVersion
    )

    if (Test-Path -LiteralPath $Destination) {
        Remove-Item -LiteralPath $Destination -Recurse -Force
    }

    $destinationRoot = [System.IO.Path]::GetFullPath($Destination)
    New-Item -ItemType Directory -Force -Path $destinationRoot | Out-Null
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $manifests = @($archive.Entries | Where-Object { $_.FullName -match '^[^/\\]+\.nuspec$' })
        if ($manifests.Count -ne 1) { throw "Expected one root nuspec in $PackagePath." }
        $reader = [IO.StreamReader]::new($manifests[0].Open())
        try { [xml]$manifest = $reader.ReadToEnd() }
        finally { $reader.Dispose() }
        $metadata = $manifest.package.metadata
        if ($metadata.id -cne $ExpectedId -or $metadata.version -cne $ExpectedVersion) {
            throw "Expected package $ExpectedId $ExpectedVersion in $PackagePath. Found $($metadata.id) $($metadata.version)."
        }

        foreach ($entry in $archive.Entries | Where-Object {
            $_.FullName -match '^(lib|analyzers|tools)/.+\.xml$' -and
            $_.FullName -notmatch '\.deps\.json$'
        }) {
            $relativePath = $entry.FullName.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
            $targetPath = [System.IO.Path]::GetFullPath((Join-Path $destinationRoot $relativePath))
            if (-not $targetPath.StartsWith($destinationRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Package entry resolves outside the extraction directory: $($entry.FullName)"
            }

            $targetDirectory = [System.IO.Path]::GetDirectoryName($targetPath)
            New-Item -ItemType Directory -Force -Path $targetDirectory | Out-Null
            $entryStream = $entry.Open()
            $fileStream = [System.IO.File]::Open($targetPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
            try {
                $entryStream.CopyTo($fileStream)
            }
            finally {
                $fileStream.Dispose()
                $entryStream.Dispose()
            }
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Get-PackageXmlDocs {
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageDirectory
    )

    # Expand-NuGetPackage already limits extraction to library, analyzer and tool XML.
    Get-ChildItem -LiteralPath $PackageDirectory -Recurse -File -Filter "*.xml" |
        Sort-Object FullName
}

function Get-PublicMemberIds {
    param(
        [Parameter(Mandatory = $true)]
        [System.IO.FileInfo[]]$XmlDocs
    )

    $members = New-Object "System.Collections.Generic.HashSet[string]"

    foreach ($xmlDoc in $XmlDocs) {
        [xml]$xml = Get-Content -LiteralPath $xmlDoc.FullName -Raw
        foreach ($member in $xml.doc.members.member) {
            if ($null -ne $member.name -and -not [string]::IsNullOrWhiteSpace($member.name)) {
                [void]$members.Add($member.name.Trim())
            }
        }
    }

    return ,$members
}

$runRoot = Join-Path $WorkRoot "$PreviousVersion-to-$CurrentVersion"
if (Test-Path -LiteralPath $runRoot) {
    Remove-Item -LiteralPath $runRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $runRoot | Out-Null

$failures = New-Object "System.Collections.Generic.List[string]"
$verifiedPackages = New-Object "System.Collections.Generic.List[string]"

foreach ($packageId in $packages) {
    $currentPackage = Join-Path $repoRoot "src\$packageId\bin\$Configuration\$packageId.$CurrentVersion.nupkg"
    if (-not (Test-Path -LiteralPath $currentPackage)) {
        throw "Current package is missing. Pack first: $currentPackage"
    }

    $previousPackage = Join-Path $runRoot "$packageId.$PreviousVersion.nupkg"

    if ($PreviousPackageRoot) {
        $previous = @(Get-ChildItem -LiteralPath $PreviousPackageRoot -Recurse -File -Filter "$packageId.$PreviousVersion.nupkg")
        if ($previous.Count -ne 1) { throw "Expected exactly one $packageId.$PreviousVersion.nupkg under $PreviousPackageRoot." }
        Copy-Item -LiteralPath $previous[0].FullName -Destination $previousPackage
    } else {
        $id = $packageId.ToLowerInvariant()
        $version = $PreviousVersion.ToLowerInvariant()
        $downloadUri = "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg"

        try {
            Invoke-WebRequest -Uri $downloadUri -OutFile $previousPackage -UseBasicParsing
        }
        catch {
            if ($AllowMissingPreviousPackages) {
                Write-Warning "Skipping $packageId because previous package $PreviousVersion could not be downloaded."
                continue
            }

            throw "Could not download $packageId $PreviousVersion from NuGet. $($_.Exception.Message)"
        }
    }

    $previousExtract = Join-Path $runRoot "$packageId.previous"
    $currentExtract = Join-Path $runRoot "$packageId.current"
    Expand-NuGetPackage -PackagePath $previousPackage -Destination $previousExtract -ExpectedId $packageId -ExpectedVersion $PreviousVersion
    Expand-NuGetPackage -PackagePath $currentPackage -Destination $currentExtract -ExpectedId $packageId -ExpectedVersion $CurrentVersion

    $previousDocs = @(Get-PackageXmlDocs -PackageDirectory $previousExtract)
    $currentDocs = @(Get-PackageXmlDocs -PackageDirectory $currentExtract)

    if ($previousDocs.Count -eq 0) {
        $failures.Add("$packageId has no XML docs in $PreviousVersion.")
        continue
    }

    if ($currentDocs.Count -eq 0) {
        $failures.Add("$packageId has no XML docs in $CurrentVersion.")
        continue
    }

    $previousMembers = Get-PublicMemberIds -XmlDocs $previousDocs
    $currentMembers = Get-PublicMemberIds -XmlDocs $currentDocs
    $missingMembers = @($previousMembers | Where-Object { -not $currentMembers.Contains($_) } | Sort-Object)

    if ($missingMembers.Count -gt 0) {
        $preview = ($missingMembers | Select-Object -First 25) -join "`n  "
        $failures.Add("$packageId removed public XML member IDs from $PreviousVersion to ${CurrentVersion}:`n  $preview")
    }

    $verifiedPackages.Add($packageId)
}

if ($failures.Count -gt 0) {
    throw "Public API compatibility check failed:`n$($failures -join "`n`n")"
}

Write-Host "AstraFlow public API compatibility check passed for $($verifiedPackages.Count) package APIs from $PreviousVersion to ${CurrentVersion}: $($verifiedPackages -join ', ')."
