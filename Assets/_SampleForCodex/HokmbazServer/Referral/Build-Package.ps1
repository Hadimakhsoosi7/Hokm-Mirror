param([string]$InputDatabase=(Join-Path $PSScriptRoot '../Data/Setup.db'),[string]$OutputDatabase=(Join-Path $PSScriptRoot 'Setup.referral-unified.db'))
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath $InputDatabase).Path
$target=[IO.Path]::GetFullPath($OutputDatabase)
if($source -eq $target -or (Test-Path -LiteralPath $target)){throw 'Choose a new separate output file.'}
Add-Type -Path (Join-Path $PSScriptRoot '../LiteDB.dll')
$hash=(Get-FileHash -LiteralPath $source).Hash
function Snapshot($path){
 $db=[LiteDB.LiteDatabase]::new("Filename=$path;ReadOnly=true");$result=@{}
 try{foreach($name in $db.GetCollectionNames()){foreach($doc in $db.GetCollection($name).FindAll()){$result[$name+'/'+$doc['_id'].ToString()]=[LiteDB.JsonSerializer]::Serialize($doc)}}}finally{$db.Dispose()}
 return ,$result
}
$before=Snapshot $source
Copy-Item -LiteralPath $source -Destination $target
$db=[LiteDB.LiteDatabase]::new("Filename=$target")
try {
 $col=$db.GetCollection('Entity');$all=@($col.FindAll())
 $g=@($all|Where-Object {$_['name'].AsString -eq 'GachaInventory' -and $_['group'].AsString -eq 'Manager'})
 $baseline=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Gacha.before.cs.txt'))
 $patched=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Gacha.updated.cs.txt'))
 if($g.Count -ne 1 -or ($g[0]['codeScript'].AsString -cne $baseline -and $g[0]['codeScript'].AsString -cne $patched)){throw 'Gacha baseline differs; review patch before installation.'}
 $g[0]['codeScript']=[LiteDB.BsonValue]::new($patched);$null=$col.Update($g[0])
 $rows=[LiteDB.JsonSerializer]::Deserialize([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'entities.json'))).AsArray
 if($rows.Count -ne 1){throw 'Expected exactly one referral entity.'}
 $doc=$rows[0].AsDocument
 $doc['codeScript']=[LiteDB.BsonValue]::new([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'EntityCode.cs.txt')))
 $existing=@($all|Where-Object {$_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq 'Referral'})
 $legacy=@($all|Where-Object {($_['group'].AsString -eq 'Referral' -and $_['name'].AsString -in @('Settings','Service')) -or ($_.get_Item('group').AsString -eq 'ReferralRewards' -and $_['name'].AsString -match '^(Invitee|Step[0-9]+)$')})
 if($existing.Count -gt 1 -or ($existing.Count -eq 1 -and $legacy.Count -gt 0)){throw 'Ambiguous referral configuration; review manually.'}
 if($existing.Count -eq 1){
  $doc['_id']=$existing[0]['_id']
  # Preserve all administrator properties, including extra step overrides.
  $props=$existing[0]['properties'].AsArray
  foreach($default in $doc['properties'].AsArray){if(-not @($props|Where-Object {$_['name'].AsString -eq $default['name'].AsString}).Count){$props.Add($default)}}
  $doc['properties']=$props;$null=$col.Update($doc)
 }else{
  # Consolidate the previously generated 13-entity package without resetting its rewards.
  foreach($old in $legacy){
   $name=$old['name'].AsString
   foreach($prop in $old['properties'].AsArray){
    $key=$prop['name'].AsString
    if($name -eq 'Settings' -and $key -eq 'Enabled'){$newName='Enabled'}
    elseif($old['group'].AsString -eq 'ReferralRewards' -and $key -in @('Coin','Cash','ChestType','ChestCount')){$newName=$name+$key}
    else{continue}
    $match=@($doc['properties'].AsArray|Where-Object {$_['name'].AsString -eq $newName})
    if($match.Count){$match[0]['data']=$prop['data']}else{$copy=[LiteDB.BsonDocument]::new();$copy['name']=[LiteDB.BsonValue]::new($newName);$copy['type']=$prop['type'];$copy['data']=$prop['data'];$doc['properties'].AsArray.Add($copy)}
   }
  }
  foreach($old in $legacy){$null=$col.Delete($old['_id'])}
  $doc['_id']=[LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId());$null=$col.Insert($doc)
 }
 $allowed=@(('Entity/'+$g[0]['_id'].ToString()),('Entity/'+$doc['_id'].ToString()))
 foreach($old in $legacy){$allowed+='Entity/'+$old['_id'].ToString()}
}finally{$db.Dispose()}
$after=Snapshot $target
foreach($key in $before.Keys){if($key -notin $allowed -and (!$after.ContainsKey($key) -or $before[$key] -cne $after[$key])){throw "Unexpected change: $key"}}
foreach($key in $after.Keys){if(!$before.ContainsKey($key) -and $key -notin $allowed){throw "Unexpected addition: $key"}}
if((Get-FileHash -LiteralPath $source).Hash -ne $hash){throw 'Input changed during build; rebuild from the latest input.'}
@{sourceSHA256=$hash;outputSHA256=(Get-FileHash -LiteralPath $target).Hash;referralEntity='Manager>Referral';newReferralEntityCount=1;legacyEntitiesRemoved=$legacy.Count;unrelatedRecordsUnchanged=$true}|ConvertTo-Json|Set-Content -LiteralPath ($target+'.report.json') -Encoding utf8
Write-Output "Created $target; one Manager>Referral entity; unrelated records preserved."
