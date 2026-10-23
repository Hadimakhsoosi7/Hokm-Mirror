$ErrorActionPreference='Stop'
$workspace=(Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..\..\..')).Path
[xml]$project=Get-Content (Join-Path $workspace 'Assembly-CSharp.csproj') -Raw
$argsList=[Collections.Generic.List[string]]::new()
foreach($arg in '/nologo','/nostdlib','/target:library','/langversion:latest','/warn:0'){$argsList.Add($arg)}
$argsList.Add('/out:"'+(Join-Path $PSScriptRoot 'UnityCompileCheck.dll')+'"')
$defines=@($project.Project.PropertyGroup|Where-Object {$_.DefineConstants}|Select-Object -First 1).DefineConstants
if($defines){$argsList.Add('/define:'+$defines)}
$refs=@($project.Project.ItemGroup.Reference|Where-Object {$_.HintPath}|ForEach-Object {$_.HintPath})
foreach($ref in $refs){if($ref -match '_SampleForCodex'){continue};$resolved=if([IO.Path]::IsPathRooted($ref)){$ref}else{Join-Path $workspace $ref};if(!(Test-Path -LiteralPath $resolved)){throw "Missing reference: $resolved"};$argsList.Add('/r:"'+$resolved+'"')}
foreach($projectRef in @($project.Project.ItemGroup.ProjectReference|Where-Object {$_.Include})){$name=[IO.Path]::GetFileNameWithoutExtension($projectRef.Include);$binary=Join-Path $workspace "Library\ScriptAssemblies\$name.dll";if(!(Test-Path $binary)){throw "Missing compiled project reference: $name"};$argsList.Add('/r:"'+$binary+'"')}
$sources=@($project.Project.ItemGroup.Compile|Where-Object {$_.Include}|ForEach-Object {$_.Include})
foreach($source in @('Assets\_Scripts\Gacha\PalaceInventoryView.cs','Assets\_Scripts\Gacha\ChestPaymentConfirmationView.cs','Assets\_Scripts\Gacha\MenuChestSlots.cs','Assets\_Scripts\Gacha\MenuChestFlow.cs','Assets\_Scripts\Gacha\GachaRewardView.cs','Assets\_Scripts\Gacha\GachaService.cs','Assets\_Scripts\Gacha\GachaTransportRunner.cs','Assets\_Scripts\Gacha\GachaInventoryClient.cs','Assets\_Scripts\HokmGameSession\HokmGameSession.Gacha.cs')){if($source -notin $sources){$sources+=$source}}
foreach($source in $sources){$argsList.Add('"'+(Join-Path $workspace $source)+'"')}
$response=Join-Path $PSScriptRoot 'unity-compile.rsp'
[IO.File]::WriteAllLines($response,$argsList)
& dotnet 'C:\Program Files\dotnet\sdk\9.0.308\Roslyn\bincore\csc.dll' /noconfig "@$response"
if($LASTEXITCODE -ne 0){throw 'Unity source compilation failed'}
Write-Output "PASS: compiled $($sources.Count) Unity source files against project references."
@{sourceFiles=$sources.Count;projectReferenceCompilation=$true;referenceServerPluginsExcluded=$true}|ConvertTo-Json|Set-Content (Join-Path $PSScriptRoot 'client-validation.json') -Encoding UTF8
