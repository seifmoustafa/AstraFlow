[CmdletBinding(DefaultParameterSetName = 'Download')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Download')][string]$Repository,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory, ParameterSetName = 'Download')][string]$Destination,
    [Parameter(Mandatory, ParameterSetName = 'Local')][switch]$CheckBuild,
    [Parameter(ParameterSetName = 'Local')][switch]$RequireDatedEntry
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
[xml]$props = Get-Content (Join-Path $root "Directory.Build.props") -Raw
$version = $props.Project.PropertyGroup.Version
$notes = [string]$props.Project.PropertyGroup.PackageReleaseNotes
if ($notes -notmatch "^AstraFlow $([regex]::Escape($version))(?=[\s:])") {
    throw "Update the shared package release notes for $version."
}
$titles = @{}
$tag = if ($version -eq "2.7.0") { "v2.7.0-final" } else { "v$version" }
if ($Commit -notmatch '^[0-9a-f]{40}$' -or $version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Expected a full commit SHA and a stable version."
}
$changelog = (Get-Content (Join-Path $root 'CHANGELOG.md') -Raw).ReplaceLineEndings()
if ((!$CheckBuild -or $RequireDatedEntry) -and $changelog -notmatch "(?m)^## \[$([regex]::Escape($version))\] - \d{4}-\d{2}-\d{2}[ \t]*\r?$") {
    throw "Date the approved release entry before creating final evidence."
}
$expected = @()
$projects = @(Get-ChildItem "$root/src/*/*.csproj")
if (!$projects.Count -or ($version -eq '2.7.0' -and $projects.Count -ne 33) -or ($version -eq '2.7.1' -and $projects.Count -ne 36)) {
    throw "Unexpected package project count for $version."
}
foreach ($project in $projects) {
    [xml]$metadata = Get-Content $project.FullName -Raw
    $id = $metadata.Project.PropertyGroup.PackageId
    if (!$id -or $id -cne $project.BaseName -or $id -cne $project.Directory.Name) {
        throw "Package identity does not match the project under src: $project"
    }
    $titles[$id] = [string]$metadata.Project.PropertyGroup.Title
    if ([string]::IsNullOrWhiteSpace($titles[$id])) { throw "Missing package title for $id." }
    $expected += "$id.$version.nupkg"
    if ($metadata.Project.PropertyGroup.IncludeSymbols -ne 'false') {
        $expected += "$id.$version.snupkg"
    }
}
if ($CheckBuild) {
    $actual = @(Get-ChildItem "$root/src/*/bin/Release/*.*nupkg" -File)
} else {
    $resolved = git -C $root rev-parse --verify "refs/tags/$tag^{commit}"
    if ($LASTEXITCODE -or $resolved -ne $Commit) { throw "Release tag must point to the reviewed workflow commit." }
    New-Item -ItemType Directory -Path $Destination | Out-Null
    gh release download $tag --repo $Repository --dir $Destination
    if ($LASTEXITCODE) { throw "Release asset download failed." }
    $expected += "astraflow-$version.spdx.json"
    $actual = @(Get-ChildItem -LiteralPath $Destination -File -Force)
}
if (!$actual.Count -or (Compare-Object $expected $actual.Name -CaseSensitive)) {
    throw "Unexpected, missing or mixed release assets."
}
foreach ($file in $actual) {
    if (!$CheckBuild) {
        gh attestation verify $file.FullName --repo $Repository --signer-workflow "$Repository/.github/workflows/ci.yml" --source-digest $Commit --source-ref refs/heads/main --deny-self-hosted-runners
        if ($LASTEXITCODE) { throw "Unverified release artifact $($file.Name)." }
    }
    if ($file.Extension -eq '.json') { continue }
    $id = $file.BaseName.Substring(0, $file.BaseName.Length - ".$version".Length)
    $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $specs = @($archive.Entries | Where-Object FullName -like '*.nuspec')
        if ($specs.Count -ne 1 -or $specs[0].FullName -cne "$id.nuspec") { throw "Invalid nuspec for $id." }
        $reader = [IO.StreamReader]::new($specs[0].Open())
        try { [xml]$spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $meta = $spec.package.metadata
        if ($meta.id -cne $id -or $meta.version -cne $version -or $meta.repository.commit -ne $Commit) {
            throw "Package identity, version or source commit mismatch in $($file.Name)."
        }
        if ($file.Extension -eq '.nupkg') {
            if ($meta.title -cne $titles[$id]) { throw "Missing or stale package title in $id." }
            if (([string]$meta.releaseNotes).ReplaceLineEndings() -cne $notes.ReplaceLineEndings()) {
                throw "Missing or stale release notes in $id."
            }
            $reader = [IO.StreamReader]::new($archive.GetEntry('CHANGELOG.md').Open())
            try {
                if ($reader.ReadToEnd().ReplaceLineEndings() -cne $changelog) {
                    throw "Stale embedded changelog in $id."
                }
            } finally { $reader.Dispose() }
        }
    } finally { $archive.Dispose() }
}
if (!$CheckBuild) {
    & "$PSScriptRoot/release-sbom.ps1" -Archives $actual -Path "$Destination/astraflow-$version.spdx.json" -Verify
}
Write-Host "Validated $($actual.Count) assets for $version from $Commit."
