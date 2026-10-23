$ErrorActionPreference='Stop'
$baseline=Join-Path $PSScriptRoot 'Setup.baseline.db'
$targetOutput=Join-Path $PSScriptRoot 'Setup.db'
$output=Join-Path $PSScriptRoot 'Setup.build-staged.db'
Add-Type -Path (Join-Path $PSScriptRoot '..\..\..\LiteDB.dll')
function Snapshot($path) {
 $db=[LiteDB.LiteDatabase]::new("Filename=$path;ReadOnly=true");$result=@{}
 try {foreach($name in $db.GetCollectionNames()){$rows=@{};foreach($d in $db.GetCollection($name).FindAll()){$rows[$d['_id'].ToString()]=[LiteDB.JsonSerializer]::Serialize($d)};$result[$name]=$rows}}
 finally {$db.Dispose()};return ,$result
}
function Value([string]$text){return [LiteDB.BsonValue]::new($text)}
$hash=(Get-FileHash -LiteralPath $baseline).Hash
$before=Snapshot $baseline
Copy-Item -LiteralPath $baseline -Destination $output -Force
$definitions=Get-Content (Join-Path $PSScriptRoot 'entities.json') -Raw -Encoding UTF8|ConvertFrom-Json
$source=Get-Content (Join-Path $PSScriptRoot 'baseline.json') -Raw -Encoding UTF8|ConvertFrom-Json
$economy=Get-Content (Join-Path $PSScriptRoot 'Economy.cs.txt') -Raw -Encoding UTF8
$db=[LiteDB.LiteDatabase]::new("Filename=$output")
try {
 $col=$db.GetCollection('Entity');$existing=@($col.FindAll())
 foreach($e in $definitions){
  if(@($existing|Where-Object {$_['group'].AsString -eq $e.group -and $_['name'].AsString -eq $e.name}).Count){throw 'Unexpected duplicate in baseline'}
  $d=[LiteDB.BsonDocument]::new();$d['_id']=[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId());$d['name']=(Value $e.name);$d['group']=(Value $e.group);$d['Private']=[LiteDB.BsonValue]::new([bool]$e.Private);$d['SubEntity']=[LiteDB.BsonValue]::new([bool]$e.SubEntity)
  $props=[LiteDB.BsonArray]::new();foreach($p in $e.properties){$prop=[LiteDB.BsonDocument]::new();$prop['name']=(Value $p.name);$prop['type']=(Value $p.type);$prop['data']=(Value $p.data);$props.Add($prop)};$d['properties']=$props
  if($e.codeScript){$d['codeScript']=(Value $e.codeScript)};$null=$col.Insert($d)
 }
 $doc=@($existing|Where-Object {$_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq 'Economy'})[0]
 $expected=@($source.Entity|Where-Object {$_.group -eq 'Manager' -and $_.name -eq 'Economy'})[0].codeScript
 if($doc['codeScript'].AsString -cne $expected){throw 'Backup Economy code differs from captured baseline'}
 $economyId=$doc['_id'].ToString();$doc['codeScript']=(Value $economy);$null=$col.Update($doc)
}finally{$db.Dispose()}
$after=Snapshot $output
$changed=@();$added=0
foreach($name in $before.Keys){
 foreach($id in $before[$name].Keys){
  if(!$after[$name].ContainsKey($id)){throw 'Original record removed'}
  if($before[$name][$id] -cne $after[$name][$id]){
   if($name -ne 'Entity' -or $id -ne $economyId){throw "Unexpected existing record change: $name/$id"}
   $a=[LiteDB.JsonSerializer]::Deserialize($before[$name][$id]).AsDocument;$b=[LiteDB.JsonSerializer]::Deserialize($after[$name][$id]).AsDocument
   foreach($field in $a.Keys){if($field -ne 'codeScript' -and [LiteDB.JsonSerializer]::Serialize($a[$field]) -cne [LiteDB.JsonSerializer]::Serialize($b[$field])){throw 'Economy metadata or property changed'}}
   $changed+='Manager>Economy: codeScript only'
  }
 }
 $added+=$after[$name].Count-$before[$name].Count
}
if($added -ne 39 -or $changed.Count -ne 1){throw 'Unexpected change count'}
if((Get-FileHash -LiteralPath $baseline).Hash -ne $hash){throw 'Baseline changed'}
$archive=Join-Path $PSScriptRoot '..\..\Archive'
$rollback=Join-Path $archive ('Setup.before-rebuild.'+(Get-Date -Format yyyyMMdd-HHmmss)+'.db')
if(Test-Path -LiteralPath $targetOutput){[IO.File]::Replace($output,$targetOutput,$rollback)}else{[IO.File]::Move($output,$targetOutput)}
$output=$targetOutput
@{baselineSHA256=$hash;outputSHA256=(Get-FileHash -LiteralPath $output).Hash;newEntities=$added;changedExisting=$changed;allMatchConfigsUnchanged=$true;goldenPathUnchanged=$true;allOtherCollectionsUnchanged=$true;baselineUnchanged=$true}|ConvertTo-Json -Depth 6|Set-Content (Join-Path $PSScriptRoot 'database-validation.json') -Encoding UTF8
Get-Content (Join-Path $PSScriptRoot 'database-validation.json')
