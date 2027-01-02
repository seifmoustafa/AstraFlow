param([string]$Configuration = 'Release', [switch]$Packed)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$forbidden = '(?i)MassTransit'
$native = 'Messaging','Messaging.Bus','Messaging.RabbitMQ','Messaging.Delivery','Scheduling','Workflows','Outbox','Messaging.Diagnostics','Messaging.Testing'
[xml]$props = Get-Content "$root/Directory.Build.props" -Raw
$version = $props.Project.PropertyGroup.Version
# Include project and build inputs that are outside the solution restore.
$inputs = Get-ChildItem "$root/src","$root/tests","$root/examples","$root/benchmarks","$root/samples" -Recurse -File -Include *.csproj,*.props,*.targets |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|node_modules)[\\/]' }
$inputs += Get-ChildItem "$root/*.props","$root/*.targets" -File
foreach ($inputFile in $inputs) {
    if ((Get-Content $inputFile.FullName -Raw) -match $forbidden) { throw "Forbidden build reference in $inputFile" }
}
# The template is restored from the actual package by verify-package-install.ps1.
$template = [IO.Path]::GetFullPath("$root/src/AstraFlow.Templates/content/FeatureKit/FeatureKit.csproj")
$projects = @($inputs | Where-Object { $_.Extension -eq '.csproj' -and $_.FullName -ne $template })
foreach ($project in $projects) {
    & "$PSScriptRoot/verify-restored-graph.ps1" -Project $project.FullName
}
$integration = 'Outbox.EntityFrameworkCore'
foreach ($name in ($native + $integration)) {
    $id = "AstraFlow.$name"
    $folder = "$root/src/$id"
    if (!(Test-Path "$folder/$id.csproj")) { throw "Missing $id" }
    if (!$Packed) { continue }
    $archive = [IO.Compression.ZipFile]::OpenRead("$folder/bin/$Configuration/$id.$version.nupkg")
    try {
        $reader = [IO.StreamReader]::new($archive.GetEntry("$id.nuspec").Open())
        try { $spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($spec -match $forbidden -or $archive.Entries.FullName -match $forbidden) {
            throw "Forbidden dependency in $id archive"
        }
        [xml]$metadata = $spec
        if ($metadata.package.metadata.id -cne $id -or $metadata.package.metadata.version -ne $version) {
            throw "Unexpected package identity in $id"
        }
        [xml]$projectXml = Get-Content "$folder/$id.csproj" -Raw
        $assembly = $projectXml.Project.PropertyGroup.AssemblyName
        if (!$assembly) { $assembly = $id }
        $frameworks = if ($name -eq $integration) { 'net10.0' } else { 'net8.0','net9.0','net10.0' }
        foreach ($tfm in $frameworks) {
            if (!$archive.GetEntry("lib/$tfm/$assembly.dll")) { throw "Missing $id for $tfm" }
        }
        # Generated MSBuild assets need not exist in the source project or its restore graph.
        foreach ($entry in $archive.Entries | Where-Object { $_.Name -match '\.(props|targets)$' }) {
            $reader = [IO.StreamReader]::new($entry.Open())
            try {
                if ($reader.ReadToEnd() -match $forbidden) {
                    throw "Forbidden build reference in $id $($entry.FullName)"
                }
            } finally { $reader.Dispose() }
        }
        foreach ($entry in $archive.Entries | Where-Object { $_.Name -like '*.dll' }) {
            $stream = $entry.Open()
            $buffer = [IO.MemoryStream]::new()
            try {
                $stream.CopyTo($buffer)
                # CLR type, namespace and assembly reference names are UTF-8 in the metadata heap.
                if ([Text.Encoding]::UTF8.GetString($buffer.ToArray()) -match $forbidden) {
                    throw "Forbidden assembly or type name in $id $($entry.FullName)"
                }
            } finally { $stream.Dispose(); $buffer.Dispose() }
        }
    } finally { $archive.Dispose() }
}
Write-Host "Verified $($projects.Count) dependency graphs, $($native.Count) native identities and the EF outbox integration. Packed checks: $Packed."
