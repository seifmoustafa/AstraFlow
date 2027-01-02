$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('af-graphs-').FullName
function Assert-Rejected([string]$Reason, [switch]$Packed) {
    try { & "$root/scripts/verify-native-dependencies.ps1" -Packed:$Packed }
    catch {
        if ($_.Exception.Message -notlike "$Reason*") { throw }
        return
    }
    throw "Expected rejection for $Reason"
}
function Write-TestArchive([string]$Id, [string]$ExtraPath, [string]$ExtraContent) {
    $dir = New-Item -ItemType Directory -Force "$root/src/$Id/bin/Release"
    $archive = [IO.Compression.ZipFile]::Open("$dir/$Id.2.7.0.nupkg", 'Create')
    try {
        $entries = @{ "$Id.nuspec" = "<package><metadata><id>$Id</id><version>2.7.0</version></metadata></package>" }
        $entries["lib/net10.0/$Id.dll"] = 'Independent'
        if ($Id -ne 'AstraFlow.Outbox.EntityFrameworkCore') {
            $entries["lib/net8.0/$Id.dll"] = 'Independent'
            $entries["lib/net9.0/$Id.dll"] = 'Independent'
        }
        if ($ExtraPath) { $entries[$ExtraPath] = $ExtraContent }
        foreach ($path in $entries.Keys) {
            $writer = [IO.StreamWriter]::new($archive.CreateEntry($path).Open())
            try { $writer.Write($entries[$path]) } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
}
function Write-Graph([string]$Project, [string]$Owner, [string]$Library, [string[]]$Files = @()) {
    $assets = Join-Path (Split-Path $Project) 'obj/project.assets.json'
    New-Item -ItemType Directory -Force (Split-Path $assets) | Out-Null
    @{ project = @{ restore = @{ projectPath = $Owner } }; libraries = @{ $Library = @{ files = $Files } } } |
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
    foreach ($name in 'Messaging','Messaging.Bus','Messaging.RabbitMQ','Messaging.Delivery','Scheduling','Workflows','Outbox','Messaging.Diagnostics','Messaging.Testing','Outbox.EntityFrameworkCore') {
        $file = New-Item -ItemType File -Force -Path "$root/src/AstraFlow.$name/AstraFlow.$name.csproj" -Value '<Project/>'
        Write-Graph $file.FullName $file.FullName 'Independent/1.0'
        Write-TestArchive "AstraFlow.$name"
    }
    $app = (New-Item -ItemType File -Path "$root/examples/Nested/Consumer/App.csproj" -Value '<Project/>').FullName
    Assert-Rejected 'Restore '
    Write-Graph $app $file.FullName 'Independent/1.0'
    Assert-Rejected 'Invalid or mismatched restore graph'
    Write-Graph $app $app 'masstransit.abstractions/8.5.13'
    Assert-Rejected 'Forbidden dependency'
    foreach ($asset in 'lib/net10.0/MassTransit.Abstractions.dll','buildTransitive/masstransit.targets',
        'analyzers/dotnet/cs/MassTransit.Analyzers.dll','buildTransitive/assets/MassTransit.props') {
        Write-Graph $app $app 'Independent/1.0' @('lib/net10.0/Independent.dll', $asset)
        Assert-Rejected 'Forbidden dependency asset'
    }
    Write-Graph $app $app 'Independent/1.0' @('docs/MassTransit.md','lib/net10.0/Independent.dll')
    & "$root/scripts/verify-native-dependencies.ps1"
    & "$root/scripts/verify-native-dependencies.ps1" -Packed
    $ef = 'AstraFlow.Outbox.EntityFrameworkCore'
    $package = "$root/src/$ef/bin/Release/$ef.2.7.0.nupkg"
    Remove-Item -LiteralPath $package
    Write-TestArchive $ef "lib/net10.0/$ef.dll" 'MassTransit.Abstractions'
    Assert-Rejected 'Forbidden assembly or type name' -Packed
    Remove-Item -LiteralPath $package
    Write-TestArchive $ef "buildTransitive/$ef.targets" '<Project><ItemGroup><Reference Include="MassTransit" /></ItemGroup></Project>'
    Assert-Rejected 'Forbidden build reference' -Packed
    '<Project><ItemGroup><PackageReference Include="MassTransit" /></ItemGroup></Project>' |
        Set-Content "$root/samples/Directory.Build.targets"
    Assert-Rejected 'Forbidden build reference'
    Write-Host 'Dependency verifier regression checks passed.'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force
}
