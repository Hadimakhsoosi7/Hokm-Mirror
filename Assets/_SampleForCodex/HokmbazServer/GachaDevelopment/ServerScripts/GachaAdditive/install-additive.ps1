param([Parameter(Mandatory=$true)][string]$DatabasePath)
$ErrorActionPreference='Stop'
$target=(Resolve-Path -LiteralPath $DatabasePath).Path
if([IO.Path]::GetFileName($target) -ine 'Setup.db'){throw 'Select Setup.db explicitly'}
$dll=Join-Path $PSScriptRoot 'LiteDB.dll';if(!(Test-Path -LiteralPath $dll)){$dll=Join-Path $PSScriptRoot '..\..\..\LiteDB.dll'}
Add-Type -Path $dll
$serverExe=Join-Path (Split-Path (Split-Path $target -Parent) -Parent) 'TetraServer.exe'
function AssertClosed {foreach($process in Get-Process TetraServer -ErrorAction SilentlyContinue){if(!$process.Path -or $process.Path -ieq $serverExe){throw 'Close the selected TetraServer first'}}}
function Snap($path){$db=[LiteDB.LiteDatabase]::new("Filename=$path;ReadOnly=true");$result=@{};try{foreach($name in $db.GetCollectionNames()){$rows=@{};foreach($d in $db.GetCollection($name).FindAll()){$rows[$d['_id'].ToString()]=[LiteDB.JsonSerializer]::Serialize($d)};$result[$name]=$rows}}finally{$db.Dispose()};return ,$result}
function V([string]$text){return [LiteDB.BsonValue]::new($text)}
AssertClosed
$stamp=Get-Date -Format yyyyMMdd-HHmmssfff
$backup=$target+".before-gacha-$stamp.bak"
$stage=$target+".gacha-staged-$stamp"
$hash=(Get-FileHash -LiteralPath $target).Hash
Copy-Item -LiteralPath $target -Destination $backup
Copy-Item -LiteralPath $backup -Destination $stage
$before=Snap $backup
$db=[LiteDB.LiteDatabase]::new("Filename=$stage")
try {
 $col=$db.GetCollection('Entity');$all=@($col.FindAll())
 $economy=@($all|Where-Object {$_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq 'Economy'})
 if($economy.Count -ne 1){throw 'Missing unique Manager>Economy'}
 $original=Get-Content (Join-Path $PSScriptRoot 'Economy.original.cs.txt') -Raw -Encoding UTF8
 $desired=Get-Content (Join-Path $PSScriptRoot 'Economy.cs.txt') -Raw -Encoding UTF8
 if($economy[0]['codeScript'].AsString -cne $original -and $economy[0]['codeScript'].AsString -cne $desired){throw 'Economy differs from the supplied clean backup. Automatic overwrite refused.'}
 $economyId=$economy[0]['_id'].ToString()
 $economy[0]['codeScript']=(V $desired);$null=$col.Update($economy[0])
 foreach($e in (Get-Content (Join-Path $PSScriptRoot 'entities.json') -Raw -Encoding UTF8|ConvertFrom-Json)){
  $found=@($all|Where-Object {$_['group'].AsString -eq $e.group -and $_['name'].AsString -eq $e.name})
  if($found.Count){throw "Existing gacha entity requires review: $($e.group)>$($e.name). No original changes applied."}
  $d=[LiteDB.BsonDocument]::new();$d['_id']=[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId());$d['name']=(V $e.name);$d['group']=(V $e.group);$d['Private']=[LiteDB.BsonValue]::new([bool]$e.Private);$d['SubEntity']=[LiteDB.BsonValue]::new([bool]$e.SubEntity)
  $props=[LiteDB.BsonArray]::new();foreach($p in $e.properties){$v=[LiteDB.BsonDocument]::new();$v['name']=(V $p.name);$v['type']=(V $p.type);$v['data']=(V $p.data);$props.Add($v)};$d['properties']=$props;if($e.codeScript){$d['codeScript']=(V $e.codeScript)};$null=$col.Insert($d)
 }
}finally{$db.Dispose()}
$after=Snap $stage
foreach($name in $before.Keys){foreach($id in $before[$name].Keys){if(!$after[$name].ContainsKey($id)){throw 'Original record removed'};if($before[$name][$id] -cne $after[$name][$id]){if($name -ne 'Entity' -or $id -ne $economyId){throw "Unexpected change: $name/$id"};$a=[LiteDB.JsonSerializer]::Deserialize($before[$name][$id]).AsDocument;$b=[LiteDB.JsonSerializer]::Deserialize($after[$name][$id]).AsDocument;foreach($field in $a.Keys){if($field -ne 'codeScript' -and [LiteDB.JsonSerializer]::Serialize($a[$field]) -cne [LiteDB.JsonSerializer]::Serialize($b[$field])){throw 'Unexpected Economy metadata change'}}}}}
AssertClosed
if((Get-FileHash -LiteralPath $target).Hash -ne $hash){throw 'Target changed during staging. Not installed.'}
[IO.File]::Replace($stage,$target,$target+".rollback-$stamp.bak")
Write-Output "Installed additive gacha. Original backup: $backup"
