$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = Join-Path $root 'Temp/MarketLeaderboard/Tests'
$server = Join-Path $root 'Assets/_SampleForCodex/HokmbazServer/MarketLeaderboard'
New-Item -ItemType Directory -Force $output | Out-Null
$head = "using System;`nusing System.Linq;`nusing System.Collections.Generic;`nusing TetraEngine.Runtime;`nusing TetraEngine.Data;`nusing Newtonsoft.Json.Linq;`n"
foreach ($entry in @(@('MarketLeaderboard.cs.txt', 'MarketEntityCode'), @('Payment.updated.cs.txt', 'PaymentActivity'), @('Payment.before.cs.txt', 'OriginalPaymentActivity'))) {
    $code = [IO.File]::ReadAllText((Join-Path $server $entry[0]))
    if ($entry[0] -eq 'MarketLeaderboard.cs.txt') { $code = $code.Replace('class EntityCode', 'class MarketEntityCode') }
    if ($entry[0] -eq 'Payment.before.cs.txt') { $code = $code.Replace('class PaymentActivity', 'class OriginalPaymentActivity') }
    $code = $code.Replace('System.DateTime.UtcNow', 'MarketClock.UtcNow').Replace('DateTime.UtcNow', 'MarketClock.UtcNow')
    [IO.File]::WriteAllText((Join-Path $output ($entry[1] + '.cs')), $head + $code)
}
$dotnetRoot = Split-Path (Get-Command dotnet).Source
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$tfm = 'net' + ([version]$pack.Name).Major + '.0'
$argsList = @('-target:exe', '-langversion:latest', ('-out:"' + (Join-Path $output 'Tests.dll') + '"'))
$argsList += Get-ChildItem (Join-Path $pack.FullName "ref/$tfm") -Filter '*.dll' | ForEach-Object { '-r:"' + $_.FullName + '"' }
$json = Join-Path $root 'Assets/_SampleForCodex/HokmbazServer/Newtonsoft.Json.dll'
$argsList += '-r:"' + $json + '"'
$argsList += Get-ChildItem -LiteralPath $output -Filter '*.cs' | ForEach-Object { '"' + $_.FullName + '"' }
$argsList += @('Support.cs', 'Program.cs') | ForEach-Object { '"' + (Join-Path $PSScriptRoot $_) + '"' }
$response = Join-Path $output 'tests.rsp'
$argsList | Set-Content -LiteralPath $response -Encoding utf8
& dotnet (Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll') ('@' + $response)
if ($LASTEXITCODE -ne 0) { throw 'Market leaderboard tests did not compile.' }
Copy-Item -LiteralPath $json -Destination $output -Force
@{ runtimeOptions = @{ tfm = $tfm; framework = @{ name = 'Microsoft.NETCore.App'; version = $pack.Name } } } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $output 'Tests.runtimeconfig.json')
& dotnet (Join-Path $output 'Tests.dll')
if ($LASTEXITCODE -ne 0) { throw 'Market leaderboard tests failed.' }
