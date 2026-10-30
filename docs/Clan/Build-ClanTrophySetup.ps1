param(
    [Parameter(Mandatory=$true)][string]$InputDatabase,
    [string]$OutputDatabase = (Join-Path $PSScriptRoot 'Setup.clan-trophy.db')
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $InputDatabase).Path
$destination = [IO.Path]::GetFullPath($OutputDatabase)
if ($source -eq $destination -or (Test-Path -LiteralPath $destination)) { throw 'Choose a new output database; source and existing outputs are never overwritten.' }
Copy-Item -LiteralPath $source -Destination $destination
Add-Type -Path (Join-Path $PSScriptRoot '../../Assets/_SampleForCodex/HokmbazServer/LiteDB.dll')
$db = [LiteDB.LiteDatabase]::new("Filename=$destination")
try {
    $entities = $db.GetCollection('Entity')
    $targets = @($entities.FindAll() | Where-Object { $_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq 'GachaInventory' })
    if ($targets.Count -ne 1) { throw 'Expected exactly one Manager>GachaInventory.' }
    $code = $targets[0]['codeScript'].AsString
    $reviewed = Get-Content (Join-Path $PSScriptRoot 'Deployment/GachaInventory.EntityCode.cs.txt') -Raw -Encoding UTF8
    $pattern = '    private void SetWallet\(User u,JObject w\) \{u\.ClientFlexData\["Resource"\]\["Coin"\]\.asInt=I\(w,"Coin"\);u\.ClientFlexData\["Resource"\]\["Cash"\]\.asInt=I\(w,"Cash"\);u\.ProfileFlexData\["Progress"\]\["XP"\]\.asInt=I\(w,"XP"\);u\.ProfileFlexData\["Progress"\]\["Trophy"\]\.asInt=I\(w,"Trophy"\);\}'
    $load = 'ValidateState(u,s);ProjectProgress(u,s);Save(u,s);return s;'
    if ([regex]::Matches($code,$pattern).Count -ne 1 -or -not $code.Contains($load) -or $code.Contains('SyncClanTrophy')) { throw 'Expected SetWallet/Load code not found. Merge manually; do not deploy this output.' }
    $start = $reviewed.IndexOf('    private void SyncClanTrophy')
    $end = $reviewed.IndexOf('    private void Delta', $start)
    if ($start -lt 0 -or $end -lt 0) { throw 'Reviewed patch missing.' }
    $methods = $reviewed.Substring($start,$end-$start).TrimEnd()
    $code = [regex]::Replace($code,$pattern,[Text.RegularExpressions.MatchEvaluator]{param($match) $methods})
    $code = $code.Replace($load,'ValidateState(u,s);ProjectProgress(u,s);Save(u,s);SyncClanTrophy(u);return s;')
    $targets[0]['codeScript'] = [LiteDB.BsonValue]::new($code)
    $null = $entities.Update($targets[0])
    Write-Output "Prepared $destination; patched Manager>GachaInventory only. Login hooks and source database unchanged."
} finally { $db.Dispose() }
