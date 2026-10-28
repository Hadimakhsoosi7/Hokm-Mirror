$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputDirectory = Join-Path $repositoryRoot 'Temp/ChatTests'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$dotnetRoot = Split-Path (Get-Command dotnet).Source
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Where-Object Name -Match '^9\.' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory | Where-Object Name -Match '^9\.' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
if ($null -eq $sdk -or $null -eq $pack) { throw '.NET SDK 9 is required for the standalone chat tests.' }
$compiler = Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll'
$assembly = Join-Path $outputDirectory 'ChatTests.dll'
$responsePath = Join-Path $outputDirectory 'tests.rsp'
$arguments = @('-target:exe', '-langversion:9', '-define:UNITY_6000_0_OR_NEWER', '-utf8output', ('-out:"' + $assembly + '"'))
$arguments += Get-ChildItem (Join-Path $pack.FullName 'ref/net9.0') -Filter '*.dll' | ForEach-Object { '-r:"' + $_.FullName + '"' }
$arguments += @('Assets/_Scripts/Chat/ChatEmojiEditing.cs', 'Assets/_Scripts/Chat/ChatEmojiTextRenderer.cs', 'Assets/_Scripts/Chat/ChatStickerMessage.cs', 'Assets/_Scripts/Chat/ChatKeyboardScrollMath.cs', 'Assets/_Scripts/QuickChat/QuickChatAccessPolicy.cs', 'Tests/Chat/EmojiEditingTests.cs', 'Tests/Chat/RtlAndInputTests.cs', 'Tests/Chat/TextRuntimeStubs.cs', 'Assets/_Scripts/Chat/ChatEmojiInputGlyphs.cs') | ForEach-Object { '"' + (Join-Path $repositoryRoot $_) + '"' }
$arguments += Get-ChildItem (Join-Path $repositoryRoot 'Assets/RTLTMPro/Scripts/Runtime') -Recurse -Filter '*.cs' | Where-Object Name -NE 'RTLTextMeshPro3D.cs' | ForEach-Object { '"' + $_.FullName + '"' }
$arguments | Set-Content -LiteralPath $responsePath -Encoding utf8
dotnet $compiler ('@' + $responsePath)
if ($LASTEXITCODE -ne 0) { throw 'Chat test compilation failed.' }
'{"runtimeOptions":{"tfm":"net9.0","framework":{"name":"Microsoft.NETCore.App","version":"9.0.0"}}}' | Set-Content -LiteralPath (Join-Path $outputDirectory 'ChatTests.runtimeconfig.json') -Encoding utf8
dotnet $assembly
if ($LASTEXITCODE -ne 0) { throw 'Chat tests failed.' }
