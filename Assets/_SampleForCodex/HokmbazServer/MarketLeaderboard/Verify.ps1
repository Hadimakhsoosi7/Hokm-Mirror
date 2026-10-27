$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$server = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $root 'Temp/MarketLeaderboard/Compile'
New-Item -ItemType Directory -Force $output | Out-Null
$header = "using System;`nusing System.Linq;`nusing System.Collections.Generic;`nusing TetraEngine.Runtime;`nusing TetraEngine.Data;`nusing Newtonsoft.Json.Linq;`n"
foreach ($name in @('MarketLeaderboard', 'Payment.updated', 'Leaderboard.updated')) {
    $code = Join-Path $output ($name + '.cs')
    [IO.File]::WriteAllText($code, $header + [IO.File]::ReadAllText((Join-Path $PSScriptRoot ($name + '.cs.txt'))))
    $argsList = @('/nologo', '/target:library', ('/out:"' + [IO.Path]::ChangeExtension($code, '.dll') + '"'))
    $argsList += @('TetraGameServerEngine.dll', 'Newtonsoft.Json.dll', 'FastLeaderboard_lib.dll') | ForEach-Object { '/r:"' + (Join-Path $server $_) + '"' }
    $argsList += '"' + $code + '"'
    $response = [IO.Path]::ChangeExtension($code, '.rsp')
    $argsList | Set-Content -LiteralPath $response -Encoding utf8
    & 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' ('@' + $response)
    if ($LASTEXITCODE -ne 0) { throw "Real-engine compile failed: $name" }
    Write-Output "Real-engine compile passed: $name"
}
& (Join-Path $root 'Tests/MarketLeaderboard/Run.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Behavioral tests failed.' }
@{ realEngineCompilation = @('MarketLeaderboard', 'Payment.updated', 'Leaderboard.updated');
    behavioralTestsPassed = $true; timezoneOffsetMinutes = 270; weekStartsOn = 'Saturday';
    purchaseHistoryBackfilled = $false; liveServerTested = $false } |
    ConvertTo-Json -Depth 4 | Set-Content (Join-Path $PSScriptRoot 'validation.json') -Encoding utf8
