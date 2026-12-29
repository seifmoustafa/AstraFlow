param([Parameter(Mandatory)][string]$Project)
$ErrorActionPreference = 'Stop'
$file = Get-Item -LiteralPath $Project
if ($file.PSIsContainer) {
    $projects = @(Get-ChildItem -LiteralPath $file.FullName -Filter *.csproj -File)
    if ($projects.Count -ne 1) { throw "Expected one project in $Project" }
    $file = $projects[0]
}
$assets = Join-Path $file.DirectoryName 'obj/project.assets.json'
if (!(Test-Path -LiteralPath $assets)) { throw "Restore $file before auditing." }
$graph = Get-Content -LiteralPath $assets -Raw | ConvertFrom-Json -AsHashtable -Depth 100
if ($graph.project.restore.projectPath -ne $file.FullName -or $graph.libraries -isnot [Collections.IDictionary]) {
    throw "Invalid or mismatched restore graph for $file"
}
foreach ($library in $graph.libraries.psbase.Keys) {
    if ($library -match 'MassTransit') { throw "Forbidden dependency $library in $file" }
    # An unrelated package ID can bundle assemblies or import nested MSBuild files.
    foreach ($asset in $graph.libraries[$library].files) {
        if ($asset -match 'MassTransit.*\.(dll|exe|winmd|props|targets)$') {
            throw "Forbidden dependency asset $asset in $library for $file"
        }
    }
}
