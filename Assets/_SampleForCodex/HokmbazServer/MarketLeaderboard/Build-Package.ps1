param(
    [string]$InputDatabase = (Join-Path $PSScriptRoot '../Data/Setup.db'),
    [string]$OutputDatabase = (Join-Path $PSScriptRoot 'Setup.market-leaderboard.db')
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $InputDatabase).Path
$destination = [IO.Path]::GetFullPath($OutputDatabase)
if ($source -eq $destination -or (Test-Path -LiteralPath $destination)) { throw 'Choose a new, separate output database.' }
Add-Type -Path (Join-Path $PSScriptRoot '../LiteDB.dll')
function V([string]$value) { return [LiteDB.BsonValue]::new($value) }
function Snapshot([string]$path) {
    $db = [LiteDB.LiteDatabase]::new("Filename=$path;ReadOnly=true")
    $result = @{}
    try { foreach ($name in $db.GetCollectionNames()) { foreach ($doc in $db.GetCollection($name).FindAll()) {
        $result[$name + '/' + $doc['_id'].ToString()] = [LiteDB.JsonSerializer]::Serialize($doc)
    } } } finally { $db.Dispose() }
    return ,$result
}
$sourceHash = (Get-FileHash -LiteralPath $source).Hash
$before = Snapshot $source
$db = [LiteDB.LiteDatabase]::new("Filename=$source;ReadOnly=true")
try {
    $entities = @($db.GetCollection('Entity').FindAll())
    if (@($entities | Where-Object { $_['group'].AsString -eq 'MarketLeaderboard' }).Count) { throw 'MarketLeaderboard already exists; review instead of reinstalling.' }
    $board = @($entities | Where-Object { $_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq 'Leaderboard' })
    $payment = @($db.GetCollection('GlobalConfig').FindAll() | Where-Object { $_['Key'].AsString -eq 'StoreManager.PaymentCode' })
    if ($board.Count -ne 1 -or $payment.Count -ne 1) { throw 'Expected one leaderboard entity and one payment script.' }
    $boardId = $board[0]['_id']; $paymentId = $payment[0]['_id']
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'Leaderboard.before.cs.txt'), $board[0]['codeScript'].AsString)
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'Payment.before.cs.txt'), $payment[0]['Value'].AsString)
} finally { $db.Dispose() }
& node (Join-Path $PSScriptRoot 'build-scripts.cjs')
if ($LASTEXITCODE -ne 0) { throw 'Safe script generation failed; no database installed.' }
Copy-Item -LiteralPath $source -Destination $destination
$db = [LiteDB.LiteDatabase]::new("Filename=$destination")
try {
    $entities = $db.GetCollection('Entity'); $globals = $db.GetCollection('GlobalConfig')
    $doc = $entities.FindById($boardId)
    $doc['codeScript'] = V ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Leaderboard.updated.cs.txt')))
    $null = $entities.Update($doc)
    $doc = $globals.FindById($paymentId)
    $doc['Value'] = V ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Payment.updated.cs.txt')))
    $null = $globals.Update($doc)
    foreach ($name in @('BazaarLeadersConfig', 'BazaarLeadersService')) {
        $doc = [LiteDB.BsonDocument]::new()
        $doc['_id'] = [LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId())
        $doc['name'] = V $name; $doc['group'] = V 'MarketLeaderboard'
        $doc['Private'] = [LiteDB.BsonValue]::new($false)
        $doc['SubEntity'] = [LiteDB.BsonValue]::new($false)
        $properties = [LiteDB.BsonArray]::new()
        if ($name -eq 'BazaarLeadersConfig') {
            $prop = [LiteDB.BsonDocument]::new()
            $prop['name'] = V 'Enabled'; $prop['type'] = V 'Bool'; $prop['data'] = V 'false'
            $properties.Add($prop)
        } else {
            $doc['codeScript'] = V ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'MarketLeaderboard.cs.txt')))
        }
        $doc['properties'] = $properties
        $null = $entities.Insert($doc)
    }
} finally { $db.Dispose() }
$after = Snapshot $destination
$allowed = @{ ('Entity/' + $boardId.ToString()) = 'codeScript'; ('GlobalConfig/' + $paymentId.ToString()) = 'Value' }
$changes = @()
foreach ($key in $before.Keys) {
    if (!$after.ContainsKey($key)) { throw "Original record removed: $key" }
    if ($before[$key] -cne $after[$key]) {
        if (!$allowed.ContainsKey($key)) { throw "Unexpected change: $key" }
        $old = [LiteDB.JsonSerializer]::Deserialize($before[$key]).AsDocument
        $new = [LiteDB.JsonSerializer]::Deserialize($after[$key]).AsDocument
        foreach ($field in $old.Keys) {
            if ($field -ne $allowed[$key] -and [LiteDB.JsonSerializer]::Serialize($old[$field]) -cne [LiteDB.JsonSerializer]::Serialize($new[$field])) {
                throw "Unexpected field changed: $key/$field"
            }
        }
        $changes += $key
    }
}
if ($changes.Count -ne 2 -or $after.Count -ne $before.Count + 2) { throw 'Unexpected change counts.' }
if ((Get-FileHash -LiteralPath $source).Hash -ne $sourceHash) { throw 'Input database changed.' }
@{ sourceSHA256 = $sourceHash; outputSHA256 = (Get-FileHash -LiteralPath $destination).Hash;
    addedEntities = @('MarketLeaderboard>BazaarLeadersConfig', 'MarketLeaderboard>BazaarLeadersService'); changedFields = $changes;
    allOtherRecordsUnchanged = $true; liveServerTested = $false; enabledByDefault = $false } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $PSScriptRoot 'database-validation.json') -Encoding utf8
Write-Output "Built $destination. Two new entities; only leaderboard routing and payment hooks changed. Original unchanged."
