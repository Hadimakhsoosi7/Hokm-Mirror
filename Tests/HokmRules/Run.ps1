# Compiles the Hokm reference test with the .NET SDK compiler and runs it.
# Usage: .\Run.ps1          compare with golden.txt
#        .\Run.ps1 -Update  rewrite golden.txt (only for an intended rule change)
param([switch]$Update)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$core = Join-Path $root '..\..\Assets\_Scripts\Core'
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

$dotnetRoot = Split-Path -Parent (Get-Command dotnet).Source
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory |
    Where-Object { $_.Name -like '9.*' } | Sort-Object Name | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref') -Directory |
    Where-Object { $_.Name -like '9.*' } | Sort-Object Name | Select-Object -Last 1
$runtime = Get-ChildItem (Join-Path $dotnetRoot 'shared\Microsoft.NETCore.App') -Directory |
    Where-Object { $_.Name -like '9.*' } | Sort-Object Name | Select-Object -Last 1

$csc = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$output = Join-Path $bin 'HokmRules.dll'
$references = Get-ChildItem (Join-Path $pack.FullName 'ref\net9.0\*.dll') |
    ForEach-Object { '-r:' + $_.FullName }
$sources = @(
    (Join-Path $root 'Program.cs'),
    (Join-Path $root 'TarneebTests.cs'),
    (Join-Path $root 'ShelemTests.cs'),
    (Join-Path $root 'CoupTests.cs'),
    (Join-Path $core 'CoupRules.cs'),
    (Join-Path $root 'UpsideTests.cs'),
    (Join-Path $root 'ThunderTests.cs'),
    (Join-Path $core 'ThunderRules.cs'),
    (Join-Path $core 'ThunderBotPolicy.cs'),
    (Join-Path $root 'LiarsTests.cs'),
    (Join-Path $core 'LiarsGame.cs'),
    (Join-Path $core 'LiarsBotPolicy.cs'),
    (Join-Path $root 'TreasureTests.cs'),
    (Join-Path $core 'TreasureRules.cs'),
    (Join-Path $core 'TreasureBotPolicy.cs'),
    (Join-Path $core 'UpsideRules.cs'),
    (Join-Path $core 'UpsideBotPolicy.cs'),
    (Join-Path $core 'StandardTrickRules.cs'),
    (Join-Path $core 'GameModes.cs'),
    (Join-Path $core 'TarneebRules.cs'),
    (Join-Path $core 'TarneebBotPolicy.cs'),
    (Join-Path $core 'ShelemRules.cs'),
    (Join-Path $core 'ShelemBotPolicy.cs'),
    (Join-Path $core 'Card.cs'),
    (Join-Path $core 'Deck.cs'),
    (Join-Path $core 'Player.cs'),
    (Join-Path $core 'TrickManager.cs'),
    (Join-Path $core 'IGameRules.cs'),
    (Join-Path $core 'HokmRules.cs'),
    (Join-Path $core 'IBotPolicy.cs'),
    (Join-Path $core 'HokmBotPolicy.cs')
)

& dotnet $csc -nologo -noconfig -nostdlib -langversion:9.0 -target:exe "-out:$output" @references @sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$config = '{"runtimeOptions":{"tfm":"net9.0","framework":{"name":"Microsoft.NETCore.App","version":"' + $runtime.Name + '"}}}'
Set-Content -Path (Join-Path $bin 'HokmRules.runtimeconfig.json') -Value $config -Encoding ascii

if ($Update) { & dotnet $output --update } else { & dotnet $output }
exit $LASTEXITCODE
