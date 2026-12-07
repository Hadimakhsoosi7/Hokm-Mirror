# Package only the edited records into an isolated copy. Never open the reference for writing.
param([string]$Source = "$PSScriptRoot/../../ServerReference/HokmbazServer/Data/Setup.db", [switch]$RefreshDelivery)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/..").Path
$destination = Join-Path $root "Delivery/Setup.db"
if (!$RefreshDelivery -and (Test-Path -LiteralPath $destination)) { throw "Move the existing delivery before packaging again." }
Add-Type -Path "$root/../ServerReference/HokmbazServer/LiteDB.dll"
function Load-Document([string]$path) {
    return ,([LiteDB.JsonSerializer]::Deserialize([IO.File]::ReadAllText($path)).AsDocument)
}
$stream = [IO.MemoryStream]::new()
try {
    $bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Source).Path)
    $stream.Write($bytes,0,$bytes.Length)
    $stream.Position = 0
    $db = [LiteDB.LiteDatabase]::new($stream)
    $entities = $db.GetCollection("Entity")
    $matches = $db.GetCollection("MatchConfig")
    $targets = @("Manager/Economy","Manager/GachaInventory","Manager/Leaderboard","Manager/MatchSettlement","Manager/TablesConfig",
        "GachaConfig/Main","GachaRoom/Main","GachaItem/BookShelf","GachaItem/Brazier","GachaItem/Chairs","GachaItem/DecorativeChest","GachaItem/Gramophone","GachaItem/TeaCart","GachaItem/Vase")
    foreach ($name in "Wooden","Silver","Golden","Magical","ShopGiant","ShopLegendary","ShopRoyal") {
        $targets += "GachaChest/$name"
        if ($name.StartsWith("Shop")) { $targets += "GachaShop/$name" }
    }
    foreach ($target in $targets) {
        $group,$name = $target.Split("/")
        $base = "$root/Entities/$target/$name"
        $meta = Load-Document "$base.json"
        $doc = $entities.FindById($meta["_id"])
        $insert = $null -eq $doc
        if ($insert) {
            if ($name -ne "MatchSettlement") { throw "Missing entity $target" }
            $doc = $meta
        }
        if ($doc["name"].AsString -ne $name -or $doc["group"].AsString -ne $group) { throw "Identity mismatch $target" }
        if ($group -eq "Manager" -and $name -ne "TablesConfig") {
            $doc["codeScript"] = [LiteDB.BsonValue]::new([IO.File]::ReadAllText("$base.cs"))
        }
        if ($group -ne "Manager" -or $name -in "MatchSettlement","TablesConfig") {
            $doc["properties"] = [LiteDB.JsonSerializer]::Deserialize([IO.File]::ReadAllText("$base.schema.json"))
        }
        $doc["lastUpdateTime"] = [LiteDB.BsonValue]::new([DateTime]::UtcNow)
        if ($insert) { $null = $entities.Insert($doc) }
        elseif (!$entities.Update($doc)) { throw "Cannot update $target" }
    }
    foreach ($name in "main","match_table_1_v2","match_table_2_v2","match_table_3","match_table_4","match_shelem","match_tarneeb","match_thunder","match_treasure","match_upside","match_coup","match_liars") {
        $meta = Load-Document "$root/Matchmaking/$name.json"
        $doc = $matches.FindById($meta["_id"])
        if ($null -eq $doc -or $doc["Name"].AsString -ne $name) { throw "Missing match $name" }
        $doc["CodeScript"] = [LiteDB.BsonValue]::new([IO.File]::ReadAllText("$root/Matchmaking/$name.cs"))
        if (!$matches.Update($doc)) { throw "Cannot update $name" }
    }
    $db.Dispose()
    $db = $null
    $null = [IO.Directory]::CreateDirectory((Split-Path $destination))
    $temp = Join-Path (Split-Path $destination) ([IO.Path]::GetRandomFileName())
    $file = [IO.File]::Open($temp,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    try { $data = $stream.ToArray(); $file.Write($data,0,$data.Length) } finally { $file.Dispose() }
    [IO.File]::Move($temp,$destination,$RefreshDelivery.IsPresent)
    Write-Output $destination
} finally {
    if ($db) { $db.Dispose() }
    $stream.Dispose()
}

