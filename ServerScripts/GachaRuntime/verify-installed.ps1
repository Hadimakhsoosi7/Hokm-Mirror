$ErrorActionPreference='Stop'
$target='G:\AvrinGames\Hokm\Assets\_SampleForCodex\HokmbazServer\Data\Setup.db'
Add-Type -Path 'G:\AvrinGames\Hokm\Assets\_SampleForCodex\HokmbazServer\LiteDB.dll'
$databaseHash=(Get-FileHash $target).Hash
$db=[LiteDB.LiteDatabase]::new("Filename=$target;ReadOnly=true")
$entities=Get-Content (Join-Path $PSScriptRoot 'entities.json') -Encoding UTF8 -Raw|ConvertFrom-Json
$patches=Get-Content (Join-Path $PSScriptRoot 'patches.json') -Encoding UTF8 -Raw|ConvertFrom-Json
try {
 $all=@($db.GetCollection('Entity').FindAll())
 foreach($e in $entities){$found=@($all|Where-Object {$_.get_Item('group').AsString -ceq $e.group -and $_.get_Item('name').AsString -ceq $e.name});if($found.Count -ne 1){throw "Missing entity $($e.name)"};$doc=$found[0];if($e.codeScript -and $doc.get_Item('codeScript').AsString -cne $e.codeScript){throw 'Runtime code mismatch'};foreach($p in $e.properties){$prop=@($doc.get_Item('properties').AsArray|Where-Object {$_.AsDocument.get_Item('name').AsString -ceq $p.name});if($prop.Count -ne 1 -or $prop[0].AsDocument.get_Item('type').AsString -cne $p.type -or $prop[0].AsDocument.get_Item('data').AsString -cne $p.data){throw "Property mismatch $($e.group)>$($e.name).$($p.name)"}}}
 foreach($p in $patches){$docs=@($db.GetCollection($p.collection).FindAll());if($p.collection -eq 'Entity'){$doc=@($docs|Where-Object {$_.get_Item('group').AsString -eq $p.group -and $_.get_Item('name').AsString -eq $p.name})[0];$field='codeScript';$expected=$p.codeScript}elseif($p.collection -eq 'MatchConfig'){$doc=@($docs|Where-Object {$_.get_Item('Name').AsString -eq $p.name})[0];$field='CodeScript';$expected=$p.CodeScript}else{$doc=@($docs|Where-Object {$_.get_Item('Key').AsString -eq $p.key})[0];$field='Value';$expected=$p.Value};if(!$doc -or $doc.get_Item($field).AsString -cne $expected){throw 'Installed script differs from tested source'}}
 @{entityCount=$all.Count;gachaDefinitionCount=$entities.Count;patchedScripts=$patches.Count;propertiesMatch=$true;scriptsMatch=$true;databaseSHA256=$databaseHash}|ConvertTo-Json|Set-Content (Join-Path $PSScriptRoot 'installed-validation.json') -Encoding UTF8
 Get-Content (Join-Path $PSScriptRoot 'installed-validation.json')
}finally{$db.Dispose()}
