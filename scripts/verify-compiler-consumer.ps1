param(
    [Parameter(Mandatory)][version]$Sdk,
    [Parameter(Mandatory)][string]$Framework,
    [string]$PackageRoot = (Join-Path $PSScriptRoot '../src')
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
[xml]$props = Get-Content "$repo/Directory.Build.props" -Raw
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
$work = Join-Path ([IO.Path]::GetTempPath()) ("af-host-" + [guid]::NewGuid().ToString('N'))
$feed = New-Item -ItemType Directory -Path "$work/feed" -Force
foreach ($id in 'Contracts','Mapper','Generators','Analyzers') {
    $packages = @(Get-ChildItem $PackageRoot -Recurse -File -Filter "AstraFlow.$id.$version.nupkg")
    if ($packages.Count -ne 1) { throw "Expected one AstraFlow.$id $version package." }
    Copy-Item $packages[0].FullName -Destination $feed.FullName
}

Push-Location $work
try {
    @{sdk=@{version="$Sdk";rollForward='disable'}} | ConvertTo-Json | Set-Content global.json
    if ((dotnet --version) -ne "$Sdk") { throw "Expected SDK $Sdk." }
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>$Framework</TargetFramework>
    <WarningsAsErrors>CS9057;CS8032;CS8784;CS8785;AD0001</WarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AstraFlow.Contracts" Version="[$version]" />
    <PackageReference Include="AstraFlow.Mapper" Version="[$version]" />
    <PackageReference Include="AstraFlow.Generators" Version="[$version]" PrivateAssets="all" />
    <PackageReference Include="AstraFlow.Analyzers" Version="[$version]" PrivateAssets="all" />
  </ItemGroup>
</Project>
"@ | Set-Content Probe.csproj
    Copy-Item "$repo/samples/GeneratedMappingSample/Program.cs" .
    @"
<configuration><packageSources>
  <clear />
  <add key="local" value="feed" />
  <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
</packageSources></configuration>
"@ | Set-Content NuGet.Config
    dotnet restore --packages "$work/packages" --configfile NuGet.Config
    if ($LASTEXITCODE) { throw 'Consumer restore failed.' }
    foreach ($negative in $false,$true) {
        if ($negative) {
            Set-Content Missing.cs 'internal sealed class Missing : AstraFlow.Mediator.IRequest<int> {}'
        }
        $log = dotnet build -c Release --no-restore -p:UseSharedCompilation=false 2>&1 | Out-String
        if ($LASTEXITCODE -or (($log -match '\bAFAN0101\b') -ne $negative)) { throw "Unexpected analyzer result. $log" }
        $result = dotnet "bin/Release/$Framework/Probe.dll"
        if ($LASTEXITCODE -or "$result" -ne 'Ada: 3') { throw "Unexpected generator result. $result" }
    }
    Write-Host "SDK $Sdk / $Framework passed positive and negative compiler checks for $version."
}
finally {
    Pop-Location
    Remove-Item -LiteralPath $work -Recurse -Force
}
