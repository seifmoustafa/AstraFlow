param([string]$Configuration = "Release")
$ErrorActionPreference = "Stop"
$projects = @(
    "AstraFlow.Features"
    "AstraFlow.Templates"
    "AstraFlow.Assertions.Http"
    "AstraFlow.Testing.AspNetCore"
    "AstraFlow.Authorization"
    "AstraFlow.Caching"
    "AstraFlow.Resilience"
    "AstraFlow.Messaging"
    "AstraFlow.Messaging.MassTransit"
    "AstraFlow.Outbox.EntityFrameworkCore"
)
foreach ($name in $projects) {
    $project = Join-Path $PSScriptRoot "../src/$name/$name.csproj"
    dotnet pack $project -c $Configuration --no-build --no-restore /m:1 /p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw "Could not pack $name." }
}
