$ErrorActionPreference='Stop'
$sample='G:\AvrinGames\Hokm\Assets\_SampleForCodex\HokmbazServer'
$target=Join-Path $sample 'Data\Setup.db'
function Closed {if(Get-Process TetraServer -ErrorAction SilentlyContinue|Where-Object {$_.Path -eq (Join-Path $sample 'TetraServer.exe')}){throw 'Sample server must be closed'}}
Closed
Add-Type -Path (Join-Path $sample 'LiteDB.dll')
function Snapshot($file){$d=[LiteDB.LiteDatabase]::new("Filename=$file;ReadOnly=true");$s=@{};try {foreach($n in $d.GetCollectionNames()){$rows=@{};foreach($v in $d.GetCollection($n).FindAll()){$rows[$v.get_Item('_id').ToString()]=[LiteDB.JsonSerializer]::Serialize($v)};$s[$n]=$rows}}finally{$d.Dispose()};return ,$s}
$before=Snapshot $target
$stamp=Get-Date -Format yyyyMMdd-HHmmss
$backup=Join-Path $PSScriptRoot "Setup.before-inventory.$stamp.db"
$staged=Join-Path $PSScriptRoot "Setup.staged.$stamp.db"
$originalHash=(Get-FileHash $target).Hash
Copy-Item -LiteralPath $target -Destination $backup
Copy-Item -LiteralPath $backup -Destination $staged
$db=[LiteDB.LiteDatabase]::new("Filename=$staged")
Write-Output 'Opened staging database'
try {
 $col=$db.GetCollection('Entity');$all=@($col.FindAll())
 Write-Output 'Read entities'
 if($all|Where-Object {$_.get_Item('group').AsString -eq 'Manager' -and $_.get_Item('name').AsString -eq 'GachaInventory'}){throw 'GachaInventory already exists; no overwrite.'}
 $manager=[ordered]@{name='GachaInventory';group='Manager';Private=$false;SubEntity=$false;properties=@();codeScript=(Get-Content (Join-Path $PSScriptRoot 'EntityCode.cs.txt') -Raw -Encoding UTF8)}
 Write-Output 'Prepared manager'
 $doc=[LiteDB.BsonDocument]::new()
 $doc.set_Item('name',[LiteDB.BsonValue]::new('GachaInventory'))
 $doc.set_Item('group',[LiteDB.BsonValue]::new('Manager'))
 $doc.set_Item('Private',[LiteDB.BsonValue]::new($false))
 $doc.set_Item('SubEntity',[LiteDB.BsonValue]::new($false))
 $doc.set_Item('properties',[LiteDB.BsonArray]::new())
 $doc.set_Item('codeScript',[LiteDB.BsonValue]::new($manager.codeScript))
 $doc.set_Item('_id',[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId()))
 Write-Output 'Inserting manager'
 $null=$col.Insert($doc)
 Write-Output 'Inserted manager'
 $config=@($all|Where-Object {$_.get_Item('group').AsString -eq 'GachaConfig' -and $_.get_Item('name').AsString -eq 'Main'})
 if($config.Count -ne 1){throw 'Missing unique GachaConfig>Main'}
 $configId=$config[0].get_Item('_id').ToString()
 $changed=$false
 foreach($prop in $config[0].get_Item('properties').AsArray){if($prop.AsDocument.get_Item('name').AsString -eq 'FirstChestAllocation'){$prop.AsDocument.set_Item('data',[LiteDB.BsonValue]::new('ReplaceWithinTotal: guarantee 2 Table copies within totalCards'));$changed=$true}}
 if(!$changed){throw 'Missing FirstChestAllocation property'}
 $null=$col.Update($config[0])
 Write-Output 'Updated configuration'
}finally{$db.Dispose()}
$after=Snapshot $staged
if($before.Count -ne $after.Count){throw 'Collection mismatch'}
foreach($n in $before.Keys){foreach($id in $before[$n].Keys){if(!($n -eq 'Entity' -and $id -eq $configId) -and $before[$n][$id] -cne $after[$n][$id]){throw "Unexpected existing change $n/$id"}}; $expected=$before[$n].Count;if($n -eq 'Entity'){$expected++};if($after[$n].Count -ne $expected){throw 'Count mismatch'}}
Closed
if((Get-FileHash $target).Hash -ne $originalHash){throw 'DB changed while preparing'}
$hash=(Get-FileHash $staged).Hash
[IO.File]::Replace($staged,$target,(Join-Path $PSScriptRoot "Setup.rollback.$stamp.db"))
if((Get-FileHash $target).Hash -ne $hash){throw 'Install hash mismatch'}
@{added='Manager>GachaInventory';updated='GachaConfig>Main.FirstChestAllocation';oldEntityCount=$before['Entity'].Count;newEntityCount=$after['Entity'].Count;otherExistingDocumentsUnchanged=$true;backup=$backup;beforeSHA256=$originalHash;afterSHA256=$hash} | ConvertTo-Json | Set-Content (Join-Path $PSScriptRoot 'installation-report.json') -Encoding utf8
Get-Content (Join-Path $PSScriptRoot 'installation-report.json')
