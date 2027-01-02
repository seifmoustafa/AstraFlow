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
    "AstraFlow.Bus"
    "AstraFlow.Transport"
    "AstraFlow.Delivery"
    "AstraFlow.Workflows"
    "AstraFlow.Scheduling"
    "AstraFlow.Outbox"
    "AstraFlow.Messaging.Testing"
    "AstraFlow.Messaging.Diagnostics"
    "AstraFlow.Outbox.EntityFrameworkCore"
)
foreach ($name in $projects) {
    $project = Join-Path $PSScriptRoot "../src/$name/$name.csproj"
    dotnet pack $project -c $Configuration --no-build --no-restore /m:1 /p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw "Could not pack $name." }
}
& "$PSScriptRoot/verify-native-dependencies.ps1" -Configuration $Configuration -Packed
