param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$AllowUnreleased
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path -LiteralPath $RepositoryRoot).Path
[xml]$props = Get-Content -LiteralPath (Join-Path $repositoryRoot "Directory.Build.props")
$version = [string]$props.Project.PropertyGroup.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "Could not determine the package version from Directory.Build.props."
}

$changelogPath = Join-Path $repositoryRoot "CHANGELOG.md"
$changelog = Get-Content -LiteralPath $changelogPath -Raw
$escapedVersion = [regex]::Escape($version)
$sectionPattern = "(?ms)^##\s+(?:\[$escapedVersion\]|$escapedVersion)"
$sectionPattern += "(?:\s+-\s+\d{4}-\d{2}-\d{2})?(?:\s+\([^)]*\))?[ \t]*\r?\n"
$sectionPattern += ".*?(?=^##\s|\z)"
$match = [regex]::Match($changelog, $sectionPattern)
if (-not $match.Success -and $AllowUnreleased) {
    $unreleasedPattern = "(?ms)^##\s+\[Unreleased\][ \t]*\r?\n.*?(?=^##\s|\z)"
    $match = [regex]::Match($changelog, $unreleasedPattern)
}
if (-not $match.Success) {
    if ($AllowUnreleased) {
        throw "CHANGELOG.md must have a top-level section for package version $version or a populated [Unreleased] section."
    }
    throw "CHANGELOG.md must have a top-level section for package version $version."
}

$entry = $match.Value -replace "(?m)^##\s+[^\r\n]+", ""
if ([string]::IsNullOrWhiteSpace($entry.Trim())) {
    throw "CHANGELOG.md section for package version $version is empty."
}

$requiredCategories = @("Breaking Changes", "Added", "Changed", "Fixed", "Deprecated", "Removed", "Security")
foreach ($category in $requiredCategories) {
    $escapedCategory = [regex]::Escape($category)
    if (-not [regex]::IsMatch($entry, "(?m)^###\s+$escapedCategory\s*$")) {
        throw "CHANGELOG.md section for $version must include a '### $category' category. Use 'None.' when there are no entries."
    }

    $categoryMatch = [regex]::Match($entry, "(?ms)^###\s+$escapedCategory\s*\r?\n(?<content>.*?)(?=^###\s|\z)")
    if (-not $categoryMatch.Success -or [string]::IsNullOrWhiteSpace($categoryMatch.Groups["content"].Value.Trim())) {
        throw "CHANGELOG.md category '$category' for $version must contain an entry or 'None.'."
    }
}

Write-Host "CHANGELOG.md contains all required release categories for version $version."
