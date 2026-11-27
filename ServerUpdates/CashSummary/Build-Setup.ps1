param(
    [string]$Source = (Join-Path $PSScriptRoot '../../ServerReference/HokmbazServer/Data/Setup.db'),
    [string]$Output = (Join-Path $PSScriptRoot 'setup.db')
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$outputRoot = (Resolve-Path -LiteralPath $PSScriptRoot).Path
$outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if ([IO.Path]::GetDirectoryName($outputPath) -ne $outputRoot -or
    [IO.Path]::GetExtension($outputPath) -ne '.db' -or $outputPath -eq $sourcePath) {
    throw 'The output must be a separate .db file inside ServerUpdates/CashSummary.'
}
$pending = Join-Path $outputRoot ('setup-' + [Guid]::NewGuid().ToString('N') + '.db')
Add-Type -Path (Join-Path $root 'ServerReference/HokmbazServer/LiteDB.dll')
$helper = (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'RecordCashChange.cs.txt')).Trim()

function Replace-Checked([string]$code, [string]$pattern, [scriptblock]$replacement, [int]$count = 1) {
    $regex = [regex]::new($pattern)
    $matches = $regex.Matches($code)
    if ($matches.Count -ne $count) {
        throw "${target}: expected $count matches, found $($matches.Count) for $pattern"
    }
    return $regex.Replace($code, [System.Text.RegularExpressions.MatchEvaluator]$replacement)
}

function Replace-Literal([string]$code, [string]$old, [string]$new, [int]$count = 1) {
    return Replace-Checked $code ([regex]::Escape($old)) { param($match) $new } $count
}

function Get-Record($collection, [scriptblock]$predicate) {
    $records = @($collection.FindAll() | Where-Object $predicate)
    if ($records.Count -ne 1) { throw "${target}: expected one record" }
    return ,$records[0]
}

function Save-Code($collection, $record, [string]$key, [string]$code) {
    $record[$key] = [LiteDB.BsonValue]::new($code)
    if (!$collection.Update($record)) { throw "${target}: update failed" }
    "Updated $target"
}

function Add-CashHelper([string]$code, [string]$extra = '') {
    $end = $code.LastIndexOf('}')
    if ($end -lt 0 -or $code.Contains('CashHistoryGate(')) { throw "${target}: unexpected class shape" }
    return $code.Insert($end, "`n$extra`n$helper`n")
}

Copy-Item -LiteralPath $sourcePath -Destination $pending
$db = $null
try {
    $db = [LiteDB.LiteDatabase]::new("Filename=$pending")
    $entities = $db.GetCollection('Entity')
    $names = @('Economy','DailyReward','Avatar','GoldenPath','Promo','SkinShop','MatchEconomy',
        'ThrowableManager','Booster','Leaderboard','GachaInventory','QuickChat')
    foreach ($name in $names) {
        $target = "Manager/$name"
        $record = Get-Record $entities { $_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq $name }
        $code = $record['codeScript'].AsString.Replace("`r`n", "`n")
        $code = Replace-Checked $code '(?ms)^ *private void RecordCashChange\(User user, int before, int after, string reason\)\s*\{.*?^ *\}(?=\s*\}\s*$)' { '' }
        $code = Add-CashHelper $code

        if ($name -eq 'GachaInventory') {
            $code = Replace-Checked $code '(?m)(private object Gate\(User u\) \{ return )string\.Intern\([^\n]+?\);' {
                param($match) $match.Groups[1].Value + 'CashHistoryGate(u);'
            }
            $code = Replace-Literal $code 'else { if(k=="Cash") RecordCashChange(u,I(current,k),I(after,k),(string)j["CashReason"]??"Gacha recovery"); u.ClientFlexData["Resource"][k].asInt=I(after,k); }' 'else if(k=="Cash") RecordCashChange(u,I(current,k),I(after,k),(string)j["CashReason"]??"Gacha recovery"); else u.ClientFlexData["Resource"][k].asInt=I(after,k);'
        }
        elseif ($name -eq 'QuickChat') {
            $code = Replace-Checked $code '(?m)^ *cash\.asInt = (?:balance - price|balance);\n' { '' } 3
            $code = Replace-Literal $code '"Purchase rollback_" + packId);' '"Purchase rollback_" + packId, refundCategory: CashCategory(cashReason));'
            $code = Replace-Checked $code '(?ms)^( +)(var cash = user\.ClientFlexData\["Resource"\]\["Cash"\];\n.*?return PurchaseResult\(packId, expiry\);)' {
                param($match)
                $indent = $match.Groups[1].Value
                $body = $indent + $match.Groups[2].Value
                return "$($indent)lock (CashHistoryGate(user))`n$indent{`n" +
                    [regex]::Replace($body, '(?m)^(?= +\S)', '    ') + "`n$indent}"
            }
        }
        else {
            $count = if ($name -in @('Economy', 'Avatar', 'Booster')) { 2 } else { 1 }
            $code = Replace-Checked $code '(?ms)^( +)(int before = user\.ClientFlexData\["Resource"\]\["Cash"\]\.asInt;\n.*?RecordCashChange\(user, before, after, [^\n]+\);)\n *user\.ClientFlexData\["Resource"\]\["Cash"\]\.asInt = after;' {
                param($match)
                $indent = $match.Groups[1].Value
                $body = $indent + $match.Groups[2].Value
                return "$($indent)lock (CashHistoryGate(user))`n$indent{`n" +
                    [regex]::Replace($body, '(?m)^(?= +\S)', '    ') + "`n$indent}"
            } $count

            if ($name -eq 'Economy') {
                $addCash = @'
public void AddCashInternal(User user, int amount, string reason)
    {
        AddCashWithGrant(user, amount, reason, null, null);
    }

    private void AddCashWithGrant(User user, int amount, string reason, string orderId, string product)
'@
                $code = Replace-Literal $code 'public void AddCashInternal(User user, int amount, string reason)' $addCash.TrimEnd()
                $code = Replace-Checked $code '(?ms)(private void AddCashWithGrant\(.*?RecordCashChange\(user, before, after, reason)\);' {
                    param($match) $match.Groups[1].Value + ', orderId, product, amount);'
                }
                $code = Replace-Literal $code 'AddCashInternal(user, cash, "WebShop_" + purchase.ProductId + "_Order_" + orderId);' 'AddCashWithGrant(user, cash, "WebShop_" + purchase.ProductId + "_Order_" + orderId, orderId, purchase.ProductId);'
            }
        }
        Save-Code $entities $record 'codeScript' $code
    }

    $target = 'GlobalConfig/StoreManager.PaymentCode'
    $globals = $db.GetCollection('GlobalConfig')
    $record = Get-Record $globals { $_['Key'].AsString -eq 'StoreManager.PaymentCode' }
    $code = $record['Value'].AsString.Replace("`r`n", "`n")
    if (!$code.Contains('class PaymentActivity')) { throw "${target}: PaymentActivity missing" }
    $directWrites = [regex]::Matches($code, 'user\.ClientFlexData\["Resource"\]\["Cash"\]\.asInt \+= (?:\d+|rewardCash);').Count
    if ($directWrites -eq 10) {
        $code = Replace-Checked $code 'user\.ClientFlexData\["Resource"\]\["Cash"\]\.asInt \+= (\d+|rewardCash);' {
            param($match) 'AddPurchaseCash(user, purchase, ' + $match.Groups[1].Value + ');'
        } 10
    }
    else {
        $code = Replace-Checked $code '(?ms)^ *private void AddPurchaseCash\(User user, Purchase purchase, int amount\)\s*\{.*?^ *\}(?=\s*\}\s*$)' { '' }
    }
    if ($code.Contains('private void ApplyBooster(')) {
        $code = Replace-Literal $code 'ApplyBooster(user, durationHours:' 'ApplyBooster(user, purchase, durationHours:' 6
        $code = Replace-Literal $code 'private void ApplyBooster(User user, int durationHours' 'private void ApplyBooster(User user, Purchase purchase, int durationHours'
        $code = Replace-Literal $code 'user.ClientFlexData["Resource"]["Cash"].asInt += cashGift;' 'AddPurchaseCash(user, purchase, cashGift);'
    }
    $paymentHelper = @'
    private void AddPurchaseCash(User user, Purchase purchase, int amount)
    {
        if (amount <= 0) return;
        lock (CashHistoryGate(user))
        {
            int before = user.ClientFlexData["Resource"]["Cash"].asInt;
            int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
            string reason = "Market purchase_" + purchase.ProductId + "_Order_" + purchase.OrderId;
            RecordCashChange(user, before, after, reason, purchase.OrderId, purchase.ProductId, amount);
        }
    }
'@
    $code = Add-CashHelper $code $paymentHelper
    Save-Code $globals $record 'Value' $code

    $db.Dispose()
    $db = $null
    [IO.File]::Move($pending, $outputPath, $true)
    "Created $outputPath"
}
finally {
    if ($null -ne $db) { $db.Dispose() }
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
}
