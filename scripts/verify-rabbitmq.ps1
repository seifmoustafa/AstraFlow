# Requires PowerShell 7 on Windows, a local RabbitMQ distribution and Erlang.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RabbitMqHome,
    [Parameter(Mandatory)][string]$ErlangHome,
    [scriptblock]$AdditionalChecks,
    [string]$WorkRoot = [IO.Path]::GetTempPath(),
    [string]$ProbeRoot = (Join-Path $PSScriptRoot '../examples/Messaging'),
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$server = (Resolve-Path "$RabbitMqHome/sbin/rabbitmq-server.bat").Path
$control = (Resolve-Path "$RabbitMqHome/sbin/rabbitmqctl.bat").Path
$envNames = @('ERLANG_HOME','RABBITMQ_BASE','RABBITMQ_CONFIG_FILE','RABBITMQ_NODENAME',
    'RABBITMQ_USER','RABBITMQ_PASSWORD','RABBITMQ_PORT','RABBITMQ_DIST_PORT','RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS',
    'RABBITMQ_CTL_ERL_ARGS','RABBITMQ_PID_FILE','RABBITMQ_MNESIA_BASE','RABBITMQ_LOG_BASE')
$original = @{}
foreach ($name in $envNames) { $original[$name] = [Environment]::GetEnvironmentVariable($name) }
if (-not $IsWindows) { throw 'This launcher requires Windows.' }
$checkoutRoot = Join-Path $PSScriptRoot "../examples/NativeCheckout"
if (!$NoBuild) {
    foreach ($project in $ProbeRoot,"$ProbeRoot/Recovery",$checkoutRoot) {
        dotnet build $project -c Release
        if ($LASTEXITCODE) { throw 'Probe build failed.' }
    }
}
$checkout = (Resolve-Path "$checkoutRoot/bin/Release/net10.0/NativeCheckout.dll").Path
$app = (Resolve-Path "$ProbeRoot/bin/Release/net10.0/Messaging.dll").Path
$recovery = (Resolve-Path "$ProbeRoot/Recovery/bin/Release/net10.0/Recovery.dll").Path
$work = (New-Item -ItemType Directory (Join-Path $WorkRoot ('afmq' + [Guid]::NewGuid().ToString('N').Substring(0,12)))).FullName
$config = "$work/rabbitmq.conf"
$state = @{ Server = $null; Restart = 0 }
function Get-ProbePort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    try { $listener.Start(); $listener.LocalEndpoint.Port } finally { $listener.Stop() }
}
function Start-ProbeBroker {
    $state.Restart++
    $log = "$work/start-$($state.Restart).log"
    $state.Server = Start-Process -FilePath $server -PassThru -WindowStyle Hidden -WorkingDirectory $work -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $deadline = [DateTime]::UtcNow.AddSeconds(120)
    do {
        Start-Sleep -Milliseconds 500
        if ($state.Server.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "Broker failed to start. Inspect $log." }
    } until (Select-String -Path $log -SimpleMatch 'completed with' -Quiet)
    Write-Host "Disposable broker started ($($state.Restart))."
}
function Stop-ProbeBroker {
    if (!$state.Server -or $state.Server.HasExited) { return }
    & $control -n $env:RABBITMQ_NODENAME -t 45 shutdown *> "$work/stop-$($state.Restart).log"
    if (!$state.Server.WaitForExit(60000)) { throw "Disposable broker did not stop. Inspect $work." }
    Write-Host 'Broker process exited.'
}
try {
    $env:ERLANG_HOME = (Resolve-Path $ErlangHome).Path
    $env:RABBITMQ_BASE = $work
    $env:RABBITMQ_MNESIA_BASE = "$work/db"
    $env:RABBITMQ_LOG_BASE = "$work/log"
    $env:RABBITMQ_PID_FILE = "$work/node.pid"
    $env:RABBITMQ_CONFIG_FILE = $config
    $env:RABBITMQ_NODENAME = (Split-Path $work -Leaf) + '@localhost'
    $env:RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS = '+S 2:2 +A 4 -kernel inet_dist_use_interface {127,0,0,1}'
    $env:RABBITMQ_CTL_ERL_ARGS = '+S 2:2 +A 2'
    $env:RABBITMQ_PORT = Get-ProbePort
    do { $env:RABBITMQ_DIST_PORT = Get-ProbePort } while ($env:RABBITMQ_DIST_PORT -eq $env:RABBITMQ_PORT)
    $env:RABBITMQ_USER = 'afdemo'
    $env:RABBITMQ_PASSWORD = [guid]::NewGuid().ToString('N')
    @(
        "listeners.tcp.1 = 127.0.0.1:$env:RABBITMQ_PORT"
        "default_user = $env:RABBITMQ_USER"
        "default_pass = $env:RABBITMQ_PASSWORD"
        'default_vhost = astraflow-demo'
    ) | Set-Content -Encoding ascii -LiteralPath $config
    Start-ProbeBroker
    dotnet $app --rabbitmq
    if ($LASTEXITCODE) { throw 'Mediator verification failed.' }
    dotnet $app --verify
    if ($LASTEXITCODE) { throw 'Transport checks failed.' }
    if ($AdditionalChecks) { & $AdditionalChecks }
    $scenarios = 'cancel', 'before-delete', 'after-delete'
    foreach ($scenario in $scenarios) {
        dotnet $recovery crash "$work/$scenario.db" $scenario
        if ($LASTEXITCODE -ne 73) { throw "Unexpected $scenario worker exit $LASTEXITCODE." }
    }
    $checkoutReady = "$work/checkout-ready"
    $purchase = Start-Process dotnet -ArgumentList @("`"$checkout`"", "--restart", "`"$checkoutReady`"") -WindowStyle Hidden -PassThru -RedirectStandardOutput "$work/checkout.log" -RedirectStandardError "$work/checkout.err"
    $ready = "$work/ready"
    $client = Start-Process dotnet -ArgumentList @("`"$app`"", '--reconnect', "`"$ready`"") -WindowStyle Hidden -PassThru -RedirectStandardOutput "$work/reconnect.log" -RedirectStandardError "$work/reconnect.err"
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (!(Test-Path -LiteralPath $ready) -or !(Test-Path -LiteralPath $checkoutReady)) {
        if ($purchase.HasExited -or $client.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "Reconnect probe failed to start. Inspect $work." }
        Start-Sleep -Milliseconds 250
    }
    Stop-ProbeBroker
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (!(Test-Path -LiteralPath "$checkoutReady.offline")) {
        if ($purchase.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "Offline checkout dispatch failed. Inspect $work." }
        Start-Sleep -Milliseconds 250
    }
    Start-ProbeBroker
    if (!$client.WaitForExit(120000) -or $client.ExitCode -ne 0) { throw "Reconnect failed. Inspect $work." }
    Get-Content "$work/reconnect.log"
    if (!$purchase.WaitForExit(120000) -or $purchase.ExitCode -ne 0) { throw "Checkout recovery failed. Inspect $work." }
    Get-Content "$work/checkout.log"
    foreach ($scenario in $scenarios) {
        dotnet $recovery recover "$work/$scenario.db" $scenario
        if ($LASTEXITCODE) { throw "Delivery recovery failed for $scenario." }
    }
}
finally {
    try { Stop-ProbeBroker }
    finally {
        Remove-Item -LiteralPath $config -ErrorAction SilentlyContinue
        foreach ($name in $envNames) { [Environment]::SetEnvironmentVariable($name,$original[$name]) }
    }
}
