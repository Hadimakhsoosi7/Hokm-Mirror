$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputDirectory = Join-Path $repositoryRoot 'Temp/ClanTests'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$dotnetRoot = Split-Path (Get-Command dotnet).Source
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Where-Object Name -Match '^9\.' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory | Where-Object Name -Match '^9\.' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
if ($null -eq $sdk -or $null -eq $pack) { throw '.NET SDK 9 is required for the standalone clan tests.' }
$compiler = Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll'
$assembly = Join-Path $outputDirectory 'ClanTests.dll'
$responsePath = Join-Path $outputDirectory 'tests.rsp'
$arguments = @('-target:exe', '-langversion:9', '-utf8output', ('-out:"' + $assembly + '"'))
$arguments += Get-ChildItem (Join-Path $pack.FullName 'ref/net9.0') -Filter '*.dll' | ForEach-Object { '-r:"' + $_.FullName + '"' }
$arguments += @('Assets/_Scripts/Clan/ClanModels.cs', 'Assets/_Scripts/Clan/ClanService.cs', 'Tests/Clan/Program.cs') | ForEach-Object { '"' + (Join-Path $repositoryRoot $_) + '"' }
$arguments | Set-Content -LiteralPath $responsePath -Encoding utf8
dotnet $compiler ('@' + $responsePath)
if ($LASTEXITCODE -ne 0) { throw 'Clan test compilation failed.' }
'{"runtimeOptions":{"tfm":"net9.0","framework":{"name":"Microsoft.NETCore.App","version":"9.0.0"}}}' | Set-Content -LiteralPath (Join-Path $outputDirectory 'ClanTests.runtimeconfig.json') -Encoding utf8
dotnet $assembly
if ($LASTEXITCODE -ne 0) { throw 'Clan tests failed.' }
