$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$source = Join-Path $root 'ServerReference/HokmbazServer/Data/Setup.db'
$output = Join-Path $PSScriptRoot 'setup.db'
if ([IO.Path]::GetFullPath($source) -eq [IO.Path]::GetFullPath($output)) { throw 'Unsafe output path.' }
$pending = Join-Path $PSScriptRoot ('setup-' + [Guid]::NewGuid().ToString('N') + '.db')
$designFile = Join-Path $root 'Design/gacha/GameDesign-gacha.html'
$html = Get-Content -LiteralPath $designFile -Raw -Encoding utf8
$embedded = [regex]::Match($html, '<script id="seed" type="application/json">([\s\S]*?)</script>')
if (!$embedded.Success) { throw 'Missing embedded workshop data.' }
$design = $embedded.Groups[1].Value | ConvertFrom-Json
$rewardTables = [ordered]@{}
$profileModes = [ordered]@{main='Table_2';match_table_1_v2='Table_1_v2';match_table_2_v2='Table_2_v2';match_table_3='Table_3';match_table_4='Table_4'}
$tableProfiles = [ordered]@{}
foreach ($profile in $profileModes.GetEnumerator()) { $tableProfiles[$profile.Value] = $profile.Key }
foreach ($table in $design.economy.tables) { $rewardTables[$table.id] = $table.hands }
if ($design.progression.thresholds.Count -ne 20 -or $rewardTables.Count -ne $tableProfiles.Count) { throw 'Invalid account or table design.' }
foreach ($mode in $tableProfiles.Keys) {
    if (!$rewardTables.Contains($mode) -or $rewardTables[$mode] -notin @(1,3,5,7)) { throw "Invalid rewards for $mode" }
}
$maxAccountLevel = $design.progression.thresholds.Count
Add-Type -Path (Join-Path $root 'ServerReference/HokmbazServer/LiteDB.dll')
Copy-Item -LiteralPath $source -Destination $pending
$changes = [Collections.Generic.List[object]]::new()
function Set-Property($entity, [string]$name, [string]$type, $value) {
    $props = $entity['properties'].AsArray
    $record = $props | Where-Object { $_.AsDocument['name'].AsString -ceq $name } | Select-Object -First 1
    if ($null -eq $record) {
        $record = [LiteDB.BsonDocument]::new()
        $record['name'] = [LiteDB.BsonValue]::new($name)
        [void]$props.Add($record)
    } else { $record = $record.AsDocument }
    $record['type'] = [LiteDB.BsonValue]::new($type)
    $record['data'] = [LiteDB.BsonValue]::new(([string]$value))
}
function Remove-Properties($entity, [string[]]$names) {
    $props = $entity['properties'].AsArray
    for ($i = $props.Count - 1; $i -ge 0; $i--) {
        if ($props[$i].AsDocument['name'].AsString -cin $names) { $props.RemoveAt($i) }
    }
}
function Get-Property($entity, [string]$name) {
    $record = $entity['properties'].AsArray | Where-Object { $_.AsDocument['name'].AsString -ceq $name } | Select-Object -First 1
    if ($null -eq $record) { throw "Missing property $name" }
    return $record.AsDocument['data'].AsString
}
function Get-Entity([string]$address) {
    if (!$entities.ContainsKey($address)) { throw "Missing entity $address" }
    return ,$entities[$address]
}
function Save-Entity([string]$address, [string]$details) {
    $entity = Get-Entity $address
    $action = 'Verified'
    if ($entity.ToString() -cne $baselineEntities[$address]) {
        if (!$collection.Update($entity)) { throw "Could not save $address" }
        $action = 'Updated'
    }
    $changes.Add([pscustomobject]@{Entity=$address;Action=$action;Details=$details})
}
function Format-Curve($rows, [string]$xKey, [string]$yKey) {
    return (($rows | ForEach-Object { "$($_.$xKey),$($_.$yKey)," }) -join '')
}
function Set-LocalizedFa($entity, [string]$key, [string]$text) {
    $translations = Get-Property $entity $key | ConvertFrom-Json -AsHashtable
    $translations['Fa'] = $text
    Set-Property $entity $key LString (ConvertTo-Json -Compress -InputObject $translations)
}
$db = $null
try {
    $db = [LiteDB.LiteDatabase]::new("Filename=$pending")
    $collection = $db.GetCollection('Entity')
    $entities = @{}
    $baselineEntities = @{}
    foreach ($e in $collection.FindAll()) {
        $address = "$($e['group'].AsString)/$($e['name'].AsString)"
        $entities[$address] = $e
        $baselineEntities[$address] = $e.ToString()
    }

    $address = 'GachaConfig/Main'
    $config = Get-Entity $address
    Remove-Properties $config @('TrophyMin','TrophyMax','TrophyStep','RewardTrophySource','PoolTrophySource','RoadPolicy','MonthlyBonus','MonthlyPolicy','MonthlySeasonPolicy')
    Set-Property $config SchemaVersion Int 7
    Set-Property $config MaxLevel Int $design.meta.maxLevel
    Set-Property $config ChestSlots Int $design.meta.chestSlots
    Set-Property $config CoinsPerCash Int $design.rarityDesign.coinsPerCash
    Set-Property $config SpeedupMinutesPerCash Int $design.rules.cashPerMinutes
    Set-Property $config FirstChestTableCards Int $design.rules.firstChestTableCards
    Set-Property $config FirstChestInstant Bool ([string]$design.rules.firstChestInstant).ToLowerInvariant()
    Set-Property $config DonationEnabled Bool 'false'
    Set-Property $config AccountXpThresholds String ($design.progression.thresholds -join ',')
    Set-Property $config RewardTableHands String (ConvertTo-Json -Compress -InputObject $rewardTables)
    Set-Property $config RewardTableProfiles String (ConvertTo-Json -Compress -InputObject $tableProfiles)
    Set-Property $config RewardLookup String 'Exact account-level row; levels above the last row reuse its rewards.'
    Set-Property $config SnapshotPolicy String 'Capture account level, room stage, reward row and item pool when earned or purchased.'
    Set-Property $config MatchRewardSource String 'Tetra MatchConfig.OnFinishedGame provides session identity and completed team scores.'
    Set-Property $config SourceSHA256 String (Get-FileHash -LiteralPath $designFile).Hash.ToLowerInvariant()
    Save-Entity $address 'Account XP, four slots, account-level reward snapshot, first-chest settings; retired monthly and trophy rules removed.'

    $itemNames = @{}
    foreach ($itemAddress in @($entities.Keys | Where-Object { $_ -like 'GachaItem/*' -and $_ -ne 'GachaItem/Room' })) {
        $id = if ($itemAddress -eq 'GachaItem/Throne') { 6 } else { [int](Get-Property (Get-Entity $itemAddress) 'ItemId') }
        if ($itemNames.ContainsKey($id)) { throw "Duplicate palace item ID $id" }
        $itemNames[$id] = $itemAddress
    }
    foreach ($item in $design.items) {
        $address = $itemNames[[int]$item.id]
        if (!$address) { throw "Missing palace entity for item $($item.id)" }
        $e = Get-Entity $address
        Remove-Properties $e @('UnlockTrophies')
        Set-Property $e ItemId Int $item.id
        Set-Property $e MaxLevel Int $item.maxLevel
        Set-Property $e UnlockRoomLevel Int $item.unlockRoomLevel
        Set-Property $e InitialOwned Bool 'false'
        Set-Property $e Type Entity ("GachaRarity>" + (Get-Culture).TextInfo.ToTitleCase($item.rarity))
        Set-LocalizedFa $e Title $item.name
        Save-Entity $address "Item ID $($item.id), $($item.rarity), room gate $($item.unlockRoomLevel), cap $($item.maxLevel), base copy granted at unlock."
    }
    $oldRoom = Get-Entity 'GachaItem/Room'
    if (!$collection.Delete($oldRoom['_id'])) { throw 'Could not delete the old room item.' }
    $changes.Add([pscustomobject]@{Entity='GachaItem/Room';Action='Deleted';Details='The room is no longer an item or part of inventory.'})

    $address = 'GachaRoom/Main'
    if ($entities.ContainsKey($address)) { throw "Entity already exists: $address" }
    $roomEntity = [LiteDB.BsonDocument]::new()
    $roomEntity['_id'] = [LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId())
    $roomEntity['group'] = [LiteDB.BsonValue]::new('GachaRoom')
    $roomEntity['name'] = [LiteDB.BsonValue]::new('Main')
    $roomEntity['Private'] = $oldRoom['Private']
    $roomEntity['SubEntity'] = $oldRoom['SubEntity']
    $roomEntity['lastUpdateTime'] = [LiteDB.BsonValue]::new([DateTime]::UtcNow)
    $roomEntity['properties'] = [LiteDB.BsonArray]::new()
    Set-Property $roomEntity AccountLevelRequirements String ($design.progression.roomLevels -join ',')
    Set-Property $roomEntity ItemProgressRequirements String ($design.progression.roomItemThresholds -join ',')
    [void]$collection.Insert($roomEntity)
    $changes.Add([pscustomobject]@{Entity=$address;Action='Added';Details='Six free room stages, gated by account level and weighted item progress.'})

    $chestNames = @{silver='Wooden';gold='Silver';giant='Golden';magical='Magical';shop_giant='ShopGiant';shop_legendary='ShopLegendary';shop_royal='ShopRoyal'}
    $fields = [ordered]@{totalCards='totalCards';minCoin='minCoin';maxCoin='maxCoin';GuaranteedRareCards='rareCards';GuaranteedEpicCards='epicCards';GuaranteedLegendaryCards='legendaryCards';newCharacters='newCharacters';minDiffCards='minDiffCards';maxDiffCards='maxDiffCards'}
    foreach ($chest in @($design.chests)+@($design.shopChests)) {
        $name = $chestNames[$chest.id]
        $address = "GachaChest/$name"; $e = Get-Entity $address
        Remove-Properties $e @('UnlockTrophies')
        Set-Property $e UnlockAccountLevel Int $chest.unlockAccountLevel
        Set-Property $e UnlockMinutes Int ([int]($chest.hours*60))
        Set-Property $e PureLegendary Bool 'false'
        Set-Property $e UsesSlot Bool ([string]($null -eq $chest.cashCost)).ToLowerInvariant()
        Set-LocalizedFa $e Title $chest.name
        foreach ($field in $fields.GetEnumerator()) {
            $filledRows = for ($level=$chest.unlockAccountLevel; $level -le $maxAccountLevel; $level++) {
                $active = $chest.rewardRows | Where-Object accountLevel -LE $level | Select-Object -Last 1
                [pscustomobject]@{level=$level;value=$active.($field.Value)}
            }
            Set-Property $e $field.Key Curve (Format-Curve $filledRows level value)
        }
        foreach ($factor in @('rareFactor','epicFactor','legendaryFactor')) {
            Set-Property $e $factor Float ([Convert]::ToString([double]$chest.$factor,[Globalization.CultureInfo]::InvariantCulture))
        }
        Save-Entity $address "Account-level curves, minutes=$([int]($chest.hours*60)), legendary floor $($chest.rewardRows[0].legendaryCards)."
        if ($null -ne $chest.cashCost) {
            $address = "GachaShop/$name"; $e = Get-Entity $address
            Remove-Properties $e @('UnlockTrophies')
            Set-Property $e UnlockAccountLevel Int $chest.unlockAccountLevel
            Set-Property $e GemCost Int $chest.cashCost
            Set-Property $e Chest Entity "GachaChest>$name"
            Set-LocalizedFa $e Title $chest.name
            Save-Entity $address "Available from account level $($chest.unlockAccountLevel); costs $($chest.cashCost) Cash."
        }
    }
    $address = 'GachaCycle/Main'; $e = Get-Entity $address
    Set-Property $e CycleCount Int $design.cycle.Count
    Set-Property $e Sequence ArrayEntity (($design.cycle | ForEach-Object {"GachaChest>$($chestNames[$_])"}) -join ',')
    foreach ($chest in $design.chests) {
        Set-Property $e "Count_$($chestNames[$chest.id])" Int @($design.cycle | Where-Object {$_ -eq $chest.id}).Count
    }
    Save-Entity $address 'Canonical 240-position sequence and chest counts.'

    foreach ($address in @($entities.Keys | Where-Object { $_ -match '^Gacha(Road|Monthly)/' } | Sort-Object)) {
        if (!$collection.Delete((Get-Entity $address)['_id'])) { throw "Could not delete $address" }
        $changes.Add([pscustomobject]@{Entity=$address;Action='Deleted';Details='Retired trophy road or monthly legendary reward.'})
    }

    foreach ($name in @('GachaInventory','Economy','ClanAccess','Donation')) {
        $address = "Manager/$name"; $e = Get-Entity $address
        $e['codeScript'] = [LiteDB.BsonValue]::new([IO.File]::ReadAllText((Join-Path $PSScriptRoot "Entities/$name.cs.txt")))
        if ($name -eq 'GachaInventory') { Set-Property $e GachaOpenToAll Bool 'true' }
        $details = switch ($name) {
            'GachaInventory' { 'Client 1.81+ only: account-level gate, item grants, weighted room gates, reward snapshots and level-4 shop.' }
            'Economy' { 'ClaimMatchReward keeps original XP for pre-1.81 clients. For 1.81+, only the five configured matches settle competitive rewards.' }
            'ClanAccess' { 'From 1.81: join at account level 3, create at 5. Legacy remains unchanged.' }
            'Donation' { 'Coin donation unlocks at account level 7 from 1.81. Legacy XP requirement remains.' }
        }
        Save-Entity $address $details
    }
    $matchCollection = $db.GetCollection('MatchConfig')
    $hook = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'OnFinishedGame.cs.txt'))
    $emptyHook = [regex]::new('(?m)^    public void OnFinishedGame\(GameSession session\)\s*\{\s*\}')
    foreach ($profile in $matchCollection.FindAll()) {
        $name = $profile['Name'].AsString
        if (!$profileModes.Contains($name)) { continue }
        $script = $profile['CodeScript'].AsString
        if ($emptyHook.Matches($script).Count -ne 1) { throw "Unexpected finish hook in $name" }
        $script = $emptyHook.Replace($script, $hook.Replace('__MODE__',$profileModes[$name]), 1)
        $profile['CodeScript'] = [LiteDB.BsonValue]::new($script)
        if (!$matchCollection.Update($profile)) { throw "Could not update match profile $name" }
        $changes.Add([pscustomobject]@{Entity="MatchConfig/$name";Action='Updated';Details='Completed-session XP and eligible chest settlement only for clients 1.81+, using per-player version checks.'})
    }
    $db.Dispose(); $db = $null
    [IO.File]::Move($pending,$output,$true)
    $changes | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'entity-changes.json') -Encoding utf8
    "Created $output with $($changes.Count) entity and match profile changes."
} finally {
    if ($null -ne $db) { $db.Dispose() }
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
}
