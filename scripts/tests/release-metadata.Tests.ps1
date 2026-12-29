$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('af-metadata-').FullName
$commit = 'a' * 40
$id = 'AstraFlow.Transport'
$notes = 'AstraFlow 9.9.9 highlights'

function Test-ReleaseMetadata([string]$Title, [string]$Notes, [string]$ExpectedError) {
    $archive = [IO.Compression.ZipFile]::Open("$output/$id.9.9.9.nupkg", 'Create')
    try {
        $entries = @{
            "$id.nuspec" = "<package><metadata><id>$id</id><version>9.9.9</version><repository commit='$commit'/><title>$Title</title><releaseNotes>$Notes</releaseNotes></metadata></package>"
            'CHANGELOG.md' = 'Changes'
        }
        foreach ($key in $entries.Keys) {
            $writer = [IO.StreamWriter]::new($archive.CreateEntry($key).Open())
            try { $writer.Write($entries[$key]) } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
    try {
        & "$root/scripts/get-release-evidence.ps1" -Commit $commit -CheckBuild
    } catch {
        if (!$ExpectedError -or $_.Exception.Message -cne $ExpectedError) { throw }
        return
    } finally {
        Remove-Item -LiteralPath "$output/$id.9.9.9.nupkg"
    }
    if ($ExpectedError) { throw "Expected rejection for $ExpectedError" }
}

try {
    $output = New-Item -ItemType Directory -Force "$root/src/$id/bin/Release"
    New-Item -ItemType Directory "$root/scripts" | Out-Null
    Copy-Item "$PSScriptRoot/../get-release-evidence.ps1" "$root/scripts"
    'Changes' | Set-Content "$root/CHANGELOG.md" -NoNewline
    "<Project><PropertyGroup><PackageId>$id</PackageId><Title>Transport</Title><IncludeSymbols>false</IncludeSymbols></PropertyGroup></Project>" |
        Set-Content "$root/src/$id/$id.csproj"
    $props = "<Project><PropertyGroup><Version>9.9.9</Version><PackageReleaseNotes>$notes</PackageReleaseNotes></PropertyGroup></Project>"
    $props | Set-Content "$root/Directory.Build.props"
    Test-ReleaseMetadata 'Transport' $notes
    Test-ReleaseMetadata '' $notes "Missing or stale package title in $id."
    Test-ReleaseMetadata 'Transport' 'Old notes' "Missing or stale release notes in $id."
    $props.Replace($notes, 'AstraFlow 9.9.90 highlights') | Set-Content "$root/Directory.Build.props"
    Test-ReleaseMetadata 'Transport' 'AstraFlow 9.9.90 highlights' 'Update the shared package release notes for 9.9.9.'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force
}
