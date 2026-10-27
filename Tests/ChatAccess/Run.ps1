$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = Join-Path $root 'Temp/ChatAccessTests'
New-Item -ItemType Directory -Force $output | Out-Null
$dotnetRoot = Split-Path (Get-Command dotnet).Source
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$tfm = 'net' + ([version]$pack.Name).Major + '.0'
$argsList = @('-target:exe', '-langversion:latest', ('-out:"' + (Join-Path $output 'Tests.dll') + '"'))
$argsList += Get-ChildItem (Join-Path $pack.FullName "ref/$tfm") -Filter '*.dll' | ForEach-Object { '-r:"' + $_.FullName + '"' }
$json = Join-Path $root 'Assets/_SampleForCodex/HokmbazServer/Newtonsoft.Json.dll'
$argsList += '-r:"' + $json + '"'
$argsList += @('Assets/_Scripts/Chat/ChatPhoneAccess.cs', 'Tests/ChatAccess/Program.cs') | ForEach-Object { '"' + (Join-Path $root $_) + '"' }
$response = Join-Path $output 'tests.rsp'
$argsList | Set-Content -LiteralPath $response -Encoding utf8
& dotnet (Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll') ('@' + $response)
if ($LASTEXITCODE -ne 0) { throw 'Chat access tests did not compile.' }
Copy-Item -LiteralPath $json -Destination $output -Force
@{ runtimeOptions = @{ tfm = $tfm; framework = @{ name = 'Microsoft.NETCore.App'; version = $pack.Name } } } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $output 'Tests.runtimeconfig.json')
& dotnet (Join-Path $output 'Tests.dll')
if ($LASTEXITCODE -ne 0) { throw 'Chat access tests failed.' }
