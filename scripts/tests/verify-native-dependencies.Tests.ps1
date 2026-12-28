$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('af-graphs-').FullName
function Assert-Rejected([string]$Reason) {
    try { & "$root/scripts/verify-native-dependencies.ps1" }
    catch {
        if ($_.Exception.Message -notlike "$Reason*") { throw }
        return
    }
    throw "Expected rejection for $Reason"
}
function Write-Graph([string]$Project, [string]$Owner, [string]$Library) {
    $assets = Join-Path (Split-Path $Project) 'obj/project.assets.json'
    New-Item -ItemType Directory -Force (Split-Path $assets) | Out-Null
    @{ project = @{ restore = @{ projectPath = $Owner } }; libraries = @{ $Library = @{} } } |
        ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $assets
}
try {
    foreach ($name in 'scripts','tests','samples','benchmarks','examples/Nested/Consumer') {
        New-Item -ItemType Directory -Path "$root/$name" | Out-Null
    }
    foreach ($name in 'verify-native-dependencies','verify-restored-graph') {
        Copy-Item "$PSScriptRoot/../$name.ps1" "$root/scripts"
    }
    '<Project><PropertyGroup><Version>2.7.0</Version></PropertyGroup></Project>' |
        Set-Content "$root/Directory.Build.props"
    foreach ($name in 'Messaging','Bus','Transport','Delivery','Scheduling','Workflows','Outbox','Messaging.Diagnostics','Messaging.Testing') {
        $file = New-Item -ItemType File -Force -Path "$root/src/AstraFlow.$name/AstraFlow.$name.csproj" -Value '<Project/>'
        Write-Graph $file.FullName $file.FullName 'Independent/1.0'
    }
    $app = (New-Item -ItemType File -Path "$root/examples/Nested/Consumer/App.csproj" -Value '<Project/>').FullName
    Assert-Rejected 'Restore '
    Write-Graph $app $file.FullName 'Independent/1.0'
    Assert-Rejected 'Invalid or mismatched restore graph'
    Write-Graph $app $app 'masstransit.abstractions/8.5.13'
    Assert-Rejected 'Forbidden dependency'
    Write-Graph $app $app 'Independent/1.0'
    & "$root/scripts/verify-native-dependencies.ps1"
    '<Project><ItemGroup><PackageReference Include="MassTransit" /></ItemGroup></Project>' |
        Set-Content "$root/samples/Directory.Build.targets"
    Assert-Rejected 'Forbidden build reference'
    Write-Host 'Dependency verifier regression checks passed.'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force
}
