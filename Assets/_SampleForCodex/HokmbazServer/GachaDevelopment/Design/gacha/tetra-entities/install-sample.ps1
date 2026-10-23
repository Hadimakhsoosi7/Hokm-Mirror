$ErrorActionPreference='Stop'
$root='G:\AvrinGames\Hokm'
$sample=Join-Path $root 'Assets\_SampleForCodex\HokmbazServer'
$target=Join-Path $sample 'Data\Setup.db'
$out=$PSScriptRoot
function AssertClosed {
  $running=Get-Process TetraServer -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq (Join-Path $sample 'TetraServer.exe')}
  if($running){throw 'Close HokmbazServer sample before installing.'}
}
AssertClosed
Add-Type -Path (Join-Path $sample 'LiteDB.dll')
function Snapshot([string]$file){
 $db=[LiteDB.LiteDatabase]::new("Filename=$file;ReadOnly=true")
 $result=@{}
 try {foreach($name in $db.GetCollectionNames()){$rows=@{};foreach($doc in $db.GetCollection($name).FindAll()){$rows[$doc.get_Item('_id').ToString()]=[LiteDB.JsonSerializer]::Serialize($doc)};$result[$name]=$rows}} finally {$db.Dispose()}
 return ,$result
}
$before=Snapshot $target
$incoming=Get-Content (Join-Path $out 'entities.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$existing=@($before['Entity'].Values | ForEach-Object {ConvertFrom-Json $_})
foreach($e in $incoming){if($existing | Where-Object {$_.name -ieq $e.name -and $_.group -ieq $e.group}){throw "Entity exists: $($e.group)>$($e.name). No overwrite allowed."}}
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$backup=Join-Path $out "Setup.before-gacha.$stamp.db"
$staged=Join-Path $out "Setup.staged.$stamp.db"
$originalHash=(Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
Copy-Item -LiteralPath $target -Destination $backup
Copy-Item -LiteralPath $backup -Destination $staged
if((Get-FileHash $backup).Hash -ne $originalHash){throw 'Backup hash mismatch'}
$db=[LiteDB.LiteDatabase]::new("Filename=$staged")
try {
 $col=$db.GetCollection('Entity')
 foreach($e in $incoming){
   $doc=[LiteDB.JsonSerializer]::Deserialize(($e|ConvertTo-Json -Depth 30 -Compress)).AsDocument
   $doc.set_Item('_id',[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId()))
   $null=$col.Insert($doc)
 }
} finally {$db.Dispose()}
$after=Snapshot $staged
if($after.Count -ne $before.Count){throw 'Unexpected collection change'}
foreach($name in $before.Keys){
 foreach($id in $before[$name].Keys){if($after[$name][$id] -cne $before[$name][$id]){throw "Original document changed: $name/$id"}}
 $expected=$before[$name].Count
 if($name -eq 'Entity'){$expected+=$incoming.Count}
 if($after[$name].Count -ne $expected){throw "Unexpected document count: $name"}
}
foreach($e in $incoming){
 $matches=@($after['Entity'].Values|ForEach-Object {ConvertFrom-Json $_}|Where-Object {$_.group -ceq $e.group -and $_.name -ceq $e.name})
 if($matches.Count -ne 1){throw 'Missing or duplicate inserted entity'}
 if(($matches[0].properties|ConvertTo-Json -Depth 30 -Compress) -cne ($e.properties|ConvertTo-Json -Depth 30 -Compress)){throw 'Property roundtrip mismatch'}
}
AssertClosed
if((Get-FileHash $target).Hash -ne $originalHash){throw 'Original DB changed during preparation; not replacing.'}
$stagedHash=(Get-FileHash $staged).Hash
# Replace only after complete validation; retain an additional rollback copy atomically.
$rollback=Join-Path $out "Setup.rollback.$stamp.db"
[System.IO.File]::Replace($staged,$target,$rollback)
if((Get-FileHash $target).Hash -ne $stagedHash){throw 'Installed hash mismatch'}
@{inserted=$incoming.Count;oldEntities=$before['Entity'].Count;newEntities=$after['Entity'].Count;originalDocumentsUnchanged=$true;collectionsUnchanged=$true;backup=$backup;rollback=$rollback;beforeSHA256=$originalHash;afterSHA256=$stagedHash;target=$target;runtimeImplemented=$false} | ConvertTo-Json | Set-Content (Join-Path $out 'installation-report.json') -Encoding utf8
Get-Content (Join-Path $out 'installation-report.json')
