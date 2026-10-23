param([string]$DatabasePath='G:\AvrinGames\Hokm\Assets\_SampleForCodex\HokmbazServer\Data\Setup.db',[string]$ReportPath='')
$ErrorActionPreference='Stop'
if(!$ReportPath){$ReportPath=Join-Path $PSScriptRoot 'installation-report.json'}
$target=(Resolve-Path -LiteralPath $DatabasePath).Path
if([IO.Path]::GetFileName($target) -ne 'Setup.db'){throw 'Expected an explicitly selected Setup.db'}
$serverFolder=Split-Path (Split-Path $target -Parent) -Parent
function AssertClosed {
 foreach($p in Get-Process TetraServer -ErrorAction SilentlyContinue){if(!$p.Path -or $p.Path -eq (Join-Path $serverFolder 'TetraServer.exe')){throw 'Close the selected TetraServer before installing'}}
}
AssertClosed
$dll=Join-Path $serverFolder 'LiteDB.dll'
if(!(Test-Path -LiteralPath $dll)){$dll='G:\AvrinGames\Hokm\Assets\_SampleForCodex\HokmbazServer\LiteDB.dll'}
Add-Type -Path $dll
function Snapshot($file){$db=[LiteDB.LiteDatabase]::new("Filename=$file;ReadOnly=true");$s=@{};try{foreach($n in $db.GetCollectionNames()){$rows=@{};foreach($v in $db.GetCollection($n).FindAll()){$rows[$v.get_Item('_id').ToString()]=[LiteDB.JsonSerializer]::Serialize($v)};$s[$n]=$rows}}finally{$db.Dispose()};return ,$s}
function Value([string]$s){return [LiteDB.BsonValue]::new($s)}
function Properties($properties){$a=[LiteDB.BsonArray]::new();foreach($p in $properties){$doc=[LiteDB.BsonDocument]::new();$doc.set_Item('name',(Value $p.name));$doc.set_Item('type',(Value $p.type));$doc.set_Item('data',(Value $p.data));$a.Add($doc)};return ,$a}
$before=Snapshot $target
$stamp=Get-Date -Format yyyyMMdd-HHmmss
$backup=Join-Path $PSScriptRoot "Setup.before-runtime.$stamp.db"
$staged=Join-Path $PSScriptRoot "Setup.staged.$stamp.db"
$hash=(Get-FileHash -LiteralPath $target).Hash
Copy-Item -LiteralPath $target -Destination $backup
Copy-Item -LiteralPath $backup -Destination $staged
if((Get-FileHash $backup).Hash -ne $hash){throw 'Backup mismatch'}
$entities=Get-Content (Join-Path $PSScriptRoot 'entities.json') -Raw -Encoding UTF8|ConvertFrom-Json
$patches=Get-Content (Join-Path $PSScriptRoot 'patches.json') -Raw -Encoding UTF8|ConvertFrom-Json
$managerBefore=Get-Content (Join-Path $PSScriptRoot 'managers.before.json') -Raw -Encoding UTF8|ConvertFrom-Json
$changes=[Collections.Generic.List[object]]::new()
$allowed=@{}
$db=[LiteDB.LiteDatabase]::new("Filename=$staged")
try {
 $col=$db.GetCollection('Entity');$all=@($col.FindAll())
 foreach($e in $entities){
  $found=@($all|Where-Object {$_.get_Item('group').AsString -eq $e.group -and $_.get_Item('name').AsString -eq $e.name})
  if($found.Count -gt 1){throw 'Duplicate entity identity'}
  if($found.Count -eq 0){
   $doc=[LiteDB.BsonDocument]::new();$doc.set_Item('_id',[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId()));$doc.set_Item('name',(Value $e.name));$doc.set_Item('group',(Value $e.group));$doc.set_Item('Private',[LiteDB.BsonValue]::new($false));$doc.set_Item('SubEntity',[LiteDB.BsonValue]::new($false));$doc.set_Item('properties',(Properties $e.properties));if($e.codeScript){$doc.set_Item('codeScript',(Value $e.codeScript))};$null=$col.Insert($doc);$changes.Add(@{kind='Added';collection='Entity';name="$($e.group)>$($e.name)"});continue
  }
  $doc=$found[0];$id=$doc.get_Item('_id').ToString()
  if($e.group -eq 'Manager' -and $e.name -eq 'GachaInventory'){
   $old=$doc.get_Item('codeScript').AsString;$expected=@($managerBefore|Where-Object {$_.group -eq 'Manager' -and $_.name -eq 'GachaInventory'})
   if($old -cne $e.codeScript){$oldHash=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($old))).Replace('-','');if(($expected.Count -ne 1 -or $old -cne $expected[0].codeScript) -and @('ECEC9136205B06FB6FD8438B73D066E40B7A2CF270CA1984DE8874C157E02348','69EF13BF20A964C1F7A83A8892F3EC7963408F5C15D3B924398274A3469385AD','20CDB7762AB2E2AE439D3C1DC83F82D4848369ADCA02BC4E64697A446E33236B') -cnotcontains $oldHash){throw 'Unexpected existing GachaInventory code; review before merging'};$doc.set_Item('codeScript',(Value $e.codeScript));$null=$col.Update($doc);$allowed["Entity/$id"]=$true;$changes.Add(@{kind='UpdatedCode';collection='Entity';name='Manager>GachaInventory'})}
  }elseif($e.group -eq 'GachaConfig' -and $e.name -eq 'Main'){
   # Preserve all designer edits except these explicit runtime contract fields.
   $replace=@('RuntimeImplemented','FirstChestAllocation','MatchRewardSource','MonthlySeasonPolicy','PremiumQueueEnabled','DirectCardCashPurchaseEnabled')
   $props=$doc.get_Item('properties').AsArray;$final=[LiteDB.BsonArray]::new()
   foreach($p in $props){if($p.AsDocument.get_Item('name').AsString -notin $replace){$final.Add($p)}}
   foreach($p in $e.properties|Where-Object {$_.name -in $replace}){$one=Properties @($p);$final.Add($one[0])}
   $doc.set_Item('properties',$final);$null=$col.Update($doc);$allowed["Entity/$id"]=$true;$changes.Add(@{kind='UpdatedProperties';collection='Entity';name='GachaConfig>Main';properties=$replace})
  }
  if($e.group.StartsWith('Gacha')){
   $repaired=@()
   foreach($property in $doc.get_Item('properties').AsArray){$property=$property.AsDocument;$name=$property.get_Item('name').AsString;$desired=@($e.properties|Where-Object {$_.name -eq $name});if($desired.Count -ne 1){continue};$data=[string]$desired[0].data;$oldData=$property.get_Item('data').AsString;$misdecoded=[Text.Encoding]::GetEncoding(1252).GetString([Text.Encoding]::UTF8.GetBytes($data));if($oldData -cne $data -and $oldData -ceq $misdecoded){$property.set_Item('data',(Value $data));$repaired+=$name}}
   if($repaired.Count){$null=$col.Update($doc);$allowed["Entity/$id"]=$true;$changes.Add(@{kind='RepairedUTF8';collection='Entity';name="$($e.group)>$($e.name)";properties=$repaired})}
  }
 }
 foreach($p in $patches){
  $c=$db.GetCollection($p.collection)
  if($p.collection -eq 'Entity'){$found=@($c.FindAll()|Where-Object {$_.get_Item('group').AsString -eq $p.group -and $_.get_Item('name').AsString -eq $p.name});$field='codeScript';$desired=$p.codeScript;$label="$($p.group)>$($p.name)"}
  elseif($p.collection -eq 'MatchConfig'){$found=@($c.FindAll()|Where-Object {$_.get_Item('Name').AsString -eq $p.name});$field='CodeScript';$desired=$p.CodeScript;$label=$p.name}
  elseif($p.collection -eq 'GlobalConfig'){$found=@($c.FindAll()|Where-Object {$_.get_Item('Key').AsString -eq $p.key});$field='Value';$desired=$p.Value;$label=$p.key}
  else{throw 'Unsupported patch collection'}
  if($found.Count -ne 1){throw "Missing unique patch target: $label"}
  $doc=$found[0];$old=$doc.get_Item($field).AsString
  if($old -ceq $desired){continue}
  if($old -cne $p.before -and (!$p.acceptedPreviousCode -or $old -cne $p.acceptedPreviousCode) -and @($p.acceptedPreviousCodes) -cnotcontains $old){throw "Source drift at $label ($($old.Length) vs $($p.before.Length) characters). Review changes; automatic overwrite refused."}
  $doc.set_Item($field,(Value $desired));$null=$c.Update($doc);$allowed["$($p.collection)/$($doc.get_Item('_id').ToString())"]=$true;$changes.Add(@{kind='UpdatedCode';collection=$p.collection;name=$label})
 }
}finally{$db.Dispose()}
$after=Snapshot $staged
if($before.Count -ne $after.Count){throw 'Unexpected collection addition'}
foreach($n in $before.Keys){foreach($id in $before[$n].Keys){if(!$after[$n].ContainsKey($id)){throw 'Unexpected removed record'};if(!$allowed.ContainsKey("$n/$id") -and $before[$n][$id] -cne $after[$n][$id]){throw "Unexpected change $n/$id"}}}
foreach($e in $entities){$found=@($after['Entity'].Values|ForEach-Object {ConvertFrom-Json $_}|Where-Object {$_.group -eq $e.group -and $_.name -eq $e.name});if($found.Count -ne 1){throw 'Final entity identity mismatch'}}
AssertClosed
if((Get-FileHash $target).Hash -ne $hash){throw 'Original DB changed during preparation'}
$newHash=(Get-FileHash $staged).Hash
[IO.File]::Replace($staged,$target,(Join-Path $PSScriptRoot "Setup.rollback.$stamp.db"))
if((Get-FileHash $target).Hash -ne $newHash){throw 'Install verification failed'}
@{target=$target;backup=$backup;beforeSHA256=$hash;afterSHA256=$newHash;oldEntityCount=$before['Entity'].Count;newEntityCount=$after['Entity'].Count;otherRecordsUnchanged=$true;changes=$changes.ToArray()}|ConvertTo-Json -Depth 30|Set-Content $ReportPath -Encoding utf8
Write-Output "Installed: $($before['Entity'].Count) -> $($after['Entity'].Count) entities. Report: $ReportPath"
