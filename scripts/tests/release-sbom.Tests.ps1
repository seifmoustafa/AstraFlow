param([string]$PackageRoot = "$PSScriptRoot/../../src")

$ErrorActionPreference = 'Stop'
$generator = "$PSScriptRoot/../release-sbom.ps1"
$files = @(Get-ChildItem "$PackageRoot/*/bin/Release/*.nupkg" -File)
$path = [IO.Path]::GetTempFileName()
try {
    & $generator -Archives $files -Path $path
    & $generator -Archives $files -Path $path -Verify
    $report = Get-Content $path -Raw | ConvertFrom-Json
    $shipped = @($report.packages | Where-Object packageFileName)
    if ($shipped.Count -ne $files.Count -or $shipped.Count -eq 0) { throw 'Incomplete package inventory.' }
    foreach ($file in $files) {
        $component = @($shipped | Where-Object packageFileName -CEQ $file.Name)
        if ($component.Count -ne 1 -or $component[0].checksums[0].checksumValue -ne (Get-FileHash $file.FullName).Hash) {
            throw "Missing archive or invalid checksum for $file."
        }
    }
    $transport = @($report.relationships | Where-Object {
        $_.spdxElementId -eq 'SPDXRef-AstraFlow.Messaging.RabbitMQ' -and $_.relationshipType -eq 'DEPENDS_ON' -and
        $_.relatedSpdxElement -eq 'SPDXRef-RabbitMQ.Client'
    })
    foreach ($framework in 'net8.0','net9.0','net10.0') {
        if (!($transport.comment -like "NuGet targetFramework=$framework version=?*")) {
            throw "Missing RabbitMQ.Client constraint for $framework."
        }
    }
    foreach ($case in 'relationships','packages','checksum') {
        $bad = Get-Content $path -Raw | ConvertFrom-Json
        $field = $case
        if ($case -eq 'checksum') {
            $field = 'packages'
            $bad.packages[0].checksums[0].checksumValue = '0' * 64
        } else {
            $bad.$field = @()
        }
        $bad | ConvertTo-Json -Depth 12 | Set-Content $path
        try {
            & $generator -Archives $files -Path $path -Verify
            throw "Accepted invalid SBOM data for $case."
        } catch {
            if ($_.Exception.Message -ne "Release SBOM mismatch in $field.") { throw }
        }
        $report | ConvertTo-Json -Depth 12 | Set-Content $path
    }
    Write-Host "Verified SPDX coverage of $($files.Count) packages and rejection of incomplete reports."
} finally {
    Remove-Item -LiteralPath $path -Force
}
