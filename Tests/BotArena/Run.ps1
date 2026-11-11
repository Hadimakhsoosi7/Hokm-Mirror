# Compiles the bot arena with the .NET SDK compiler and runs it.
# Usage: .\Run.ps1                                  all modes: hard vs hard, hard vs random
#        .\Run.ps1 --pairs 5000 --mode Shelem       more games, one mode
#        .\Run.ps1 --a search20 --b generic         a chosen match-up
# No param block: it would reject the --name arguments under powershell -File.
$arenaArgs = $args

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
$output = Join-Path $bin 'BotArena.dll'
$references = Get-ChildItem (Join-Path $pack.FullName 'ref\net9.0\*.dll') |
    ForEach-Object { '-r:' + $_.FullName }

# Real game code only. A new mode's *Rules.cs and *BotPolicy.cs are picked up automatically.
$sources = @(Get-ChildItem $root -Filter '*.cs' | ForEach-Object { $_.FullName })
$sources += Get-ChildItem $core -Filter '*Rules.cs' | ForEach-Object { $_.FullName }
$sources += Get-ChildItem $core -Filter '*BotPolicy.cs' | ForEach-Object { $_.FullName }
$sources += @('Card.cs', 'Deck.cs', 'Player.cs', 'TrickManager.cs', 'GameModes.cs', 'RoundSimulator.cs', 'WorldSampler.cs', 'LiarsGame.cs') |
    ForEach-Object { Join-Path $core $_ }

& dotnet $csc -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -target:exe "-out:$output" @references @sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$config = '{"runtimeOptions":{"tfm":"net9.0","framework":{"name":"Microsoft.NETCore.App","version":"' + $runtime.Name + '"}}}'
Set-Content -Path (Join-Path $bin 'BotArena.runtimeconfig.json') -Value $config -Encoding ascii

& dotnet $output @arenaArgs
exit $LASTEXITCODE
