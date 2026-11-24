$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$source = Join-Path $root 'ServerUpdates/AccountGacha/setup.db'
$output = Join-Path $PSScriptRoot 'setup.db'
$pending = Join-Path $PSScriptRoot ('setup-' + [Guid]::NewGuid().ToString('N') + '.db')
Add-Type -Path (Join-Path $root 'ServerReference/HokmbazServer/LiteDB.dll')

function Replace-Once([string]$code, [string]$old, [string]$new, [string]$label) {
    $count = ([regex]::Matches($code, [regex]::Escape($old))).Count
    if ($count -ne 1) { throw "${label}: expected one match, found $count" }
    return $code.Replace($old, $new)
}

function Replace-Method([string]$code, [string]$name, [string]$replacement, [string]$label) {
    $match = [regex]::Match($code, '(?m)^\s*(?:public|private) void ' + [regex]::Escape($name) + '\(')
    if (!$match.Success) { throw "${label}: missing method $name" }
    $open = $code.IndexOf('{', $match.Index)
    $depth = 0
    $close = -1
    for ($i = $open; $i -lt $code.Length; $i++) {
        if ($code[$i] -eq '{') { $depth++ }
        elseif ($code[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { $close = $i; break }
        }
    }
    if ($close -lt 0) { throw "${label}: unbalanced method $name" }
    return $code.Substring(0, $match.Index) + "`r`n    " + $replacement.Trim() + $code.Substring($close + 1)
}

$helper = @'
private void RecordCashChange(User user, int before, int after, string reason)
{
    if (before == after) return;
    Newtonsoft.Json.Linq.JArray history;
    string raw = user.ClientFlexData["CashHistory"]["Recent"].asStringDef("");
    try
    {
        history = string.IsNullOrEmpty(raw)
            ? new Newtonsoft.Json.Linq.JArray()
            : Newtonsoft.Json.Linq.JArray.Parse(raw);
    }
    catch (System.Exception)
    {
        history = new Newtonsoft.Json.Linq.JArray();
    }
    history.Add(new Newtonsoft.Json.Linq.JObject
    {
        { "utc", System.DateTime.UtcNow.ToString("o") },
        { "before", before }, { "after", after }, { "reason", reason }
    });
    while (history.Count > 10) history.RemoveAt(0);
    user.ClientFlexData["CashHistory"]["Recent"].asString =
        history.ToString(Newtonsoft.Json.Formatting.None);
    user.ClientFlexData["Resource"]["CashChange"].asString =
        new Newtonsoft.Json.Linq.JObject
        {
            { "before", before }, { "after", after }, { "reason", reason }
        }.ToString(Newtonsoft.Json.Formatting.None);
}
'@
$addCash = @'
public void AddCashInternal(User user, int amount, string reason)
{
    if (amount < 0) return;
    user.Analytics("source_resource", amount, "cash_" + reason);
    int before = user.ClientFlexData["Resource"]["Cash"].asInt;
    int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
    RecordCashChange(user, before, after, reason);
    user.ClientFlexData["Resource"]["Cash"].asInt = after;
}
'@
$deductCash = @'
public void DeductCashInternal(User user, int amount, string reason)
{
    if (amount < 0) return;
    int before = user.ClientFlexData["Resource"]["Cash"].asInt;
    if (before < amount) throw new System.Exception("Insufficient cash");
    int after = before - amount;
    user.Analytics("drain_resource", amount, "cash_" + reason);
    RecordCashChange(user, before, after, reason);
    user.ClientFlexData["Resource"]["Cash"].asInt = after;
}
'@

Copy-Item -LiteralPath $source -Destination $pending
$db = $null
try {
    $db = [LiteDB.LiteDatabase]::new("Filename=$pending")
    $collection = $db.GetCollection('Entity')
    $targets = @('Economy','DailyReward','Avatar','GoldenPath','Promo','SkinShop','MatchEconomy','ThrowableManager','Booster','Leaderboard','GachaInventory','QuickChat')
    foreach ($name in $targets) {
        $matches = @($collection.FindAll() | Where-Object { $_['group'].AsString -eq 'Manager' -and $_['name'].AsString -eq $name })
        if ($matches.Count -ne 1) { throw "Manager/${name}: expected one entity" }
        $entity = $matches[0]
        $code = $entity['codeScript'].AsString.Replace("`r`n", "`n")
        if ($code.Contains('RecordCashChange(')) { throw "Manager/$name already patched" }
        if ($name -in @('Economy','DailyReward','Avatar','Promo')) {
            $code = Replace-Method $code 'AddCashInternal' $addCash $name
        }
        if ($name -in @('Economy','Avatar','SkinShop','MatchEconomy','ThrowableManager','Booster')) {
            $visibility = if ($name -in @('Economy','Avatar')) { 'public' } else { 'private' }
            $code = Replace-Method $code 'DeductCashInternal' ($deductCash -replace '^public', $visibility) $name
        }
        if ($name -eq 'Promo') { $code = $code -replace '(?m)^    public void AddCashInternal', '    private void AddCashInternal' }
        if ($name -eq 'Economy') {
            $code = Replace-Once $code 'AddCashInternal(user, cash, "WebShop_" + purchase.ProductId);' 'AddCashInternal(user, cash, "WebShop_" + purchase.ProductId + "_Order_" + orderId);' $name
        }
        if ($name -eq 'GoldenPath') {
            $old = @'
            long currentCash = user.ClientFlexData["Resource"]["Cash"].asInt;
            if (currentCash + cashPrize > int.MaxValue)
                user.ClientFlexData["Resource"]["Cash"].asInt = int.MaxValue;
            else
                user.ClientFlexData["Resource"]["Cash"].asInt = (int)(currentCash + cashPrize);
'@
            $new = @'
            int before = user.ClientFlexData["Resource"]["Cash"].asInt;
            int after = (int)System.Math.Min(int.MaxValue, (long)before + cashPrize);
            RecordCashChange(user, before, after, reason + " level " + level + (isPremium ? " premium" : " free"));
            user.ClientFlexData["Resource"]["Cash"].asInt = after;
'@
            $code = Replace-Once $code $old $new $name
        }
        if ($name -eq 'Booster') {
            $old = 'user.ClientFlexData["Resource"]["Cash"].asInt += cashGift;'
            $new = 'int before = user.ClientFlexData["Resource"]["Cash"].asInt;' + "`r`n" +
                '            int after = (int)System.Math.Min(int.MaxValue, (long)before + cashGift);' + "`r`n" +
                '            RecordCashChange(user, before, after, "Booster cash gift");' + "`r`n" +
                '            user.ClientFlexData["Resource"]["Cash"].asInt = after;'
            $code = Replace-Once $code $old $new $name
        }
        if ($name -eq 'Leaderboard') {
            $old = @'
        long current = user.ClientFlexData["Resource"]["Cash"].asInt;
        user.ClientFlexData["Resource"]["Cash"].asInt =
            current + amount > int.MaxValue ? int.MaxValue : (int)(current + amount);
'@
            $new = @'
        int before = user.ClientFlexData["Resource"]["Cash"].asInt;
        int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
        RecordCashChange(user, before, after, reason);
        user.ClientFlexData["Resource"]["Cash"].asInt = after;
'@
            $code = Replace-Once $code $old $new $name
        }
        if ($name -eq 'GachaInventory') {
            $code = Replace-Once $code 'private void Commit(User u,JObject s,JObject before,JObject after)' 'private void Commit(User u,JObject s,JObject before,JObject after,string cashReason="Gacha")' $name
            $code = Replace-Once $code '{"AccountProgression",true}}.ToString' '{"AccountProgression",true},{"CashReason",cashReason}}.ToString' $name
            $code = Replace-Once $code 'Commit(user,s,before,after);Reply(response,result);' 'Commit(user,s,before,after,"Gacha_"+action+"_"+id);Reply(response,result);' $name
            $old = 'else u.ClientFlexData["Resource"][k].asInt=I(after,k);'
            $new = 'else { if(k=="Cash") RecordCashChange(u,I(current,k),I(after,k),(string)j["CashReason"]??"Gacha recovery"); u.ClientFlexData["Resource"][k].asInt=I(after,k); }'
            $code = Replace-Once $code $old $new $name
        }
        if ($name -eq 'QuickChat') {
            $old = 'cash.asInt = balance - price;'
            $count = ([regex]::Matches($code, [regex]::Escape($old))).Count
            if ($count -ne 2) { throw "QuickChat: expected two cash deductions, found $count" }
            $new = 'RecordCashChange(user, balance, balance - price, cashReason);' + "`n" +
                '            cash.asInt = balance - price;'
            $code = $code.Replace($old, $new)
            $code = Replace-Once $code 'int balance = cash.asIntDef(0);' ('int balance = cash.asIntDef(0);' + "`n" +
                '        string cashReason = packId.EndsWith("Messages", System.StringComparison.Ordinal)' + "`n" +
                '            ? "Chat Pack_" + packId : "Sticker Pack_" + packId;') $name
            $code = Replace-Once $code 'cash.asInt = balance;' ('RecordCashChange(user, cash.asIntDef(0), balance, "Purchase rollback_" + packId);' + "`n" +
                '                cash.asInt = balance;') $name
            $code = Replace-Once $code '"cash_Chat Pack_" + packId' '"cash_" + cashReason' $name
        }
        $lastBrace = $code.LastIndexOf('}')
        if ($lastBrace -lt 0) { throw "Manager/${name}: missing class end" }
        $code = $code.Insert($lastBrace, "`r`n    " + $helper.Trim() + "`r`n")
        $entity['codeScript'] = [LiteDB.BsonValue]::new($code)
        if (!$collection.Update($entity)) { throw "Manager/${name}: update failed" }
        "Updated Manager/$name"
    }
    $globalCollection = $db.GetCollection('GlobalConfig')
    $paymentMatches = @($globalCollection.FindAll() | Where-Object { $_['Key'].AsString -eq 'StoreManager.PaymentCode' })
    if ($paymentMatches.Count -ne 1) { throw 'Expected one StoreManager.PaymentCode entry' }
    $payment = $paymentMatches[0]
    $paymentCode = $payment['Value'].AsString.Replace("`r`n", "`n")
    if (!$paymentCode.Contains('class PaymentActivity')) { throw 'PaymentActivity code missing' }
    $paymentCode = Replace-Once $paymentCode '        string pid = purchase.ProductId;' '' 'PaymentActivity'
    $startBlock = '(?s)\n        if \(pid == "booster_bronze"\).*?\n        }\n    }\n\n    public void OnCompletedPurchase'
    if (([regex]::Matches($paymentCode, $startBlock)).Count -ne 1) { throw 'PaymentActivity: booster start block missing' }
    $paymentCode = [regex]::Replace($paymentCode, $startBlock, "`n    }`n`n    public void OnCompletedPurchase")
    $rewardBlock = '(?s)\n            case "booster_bronze":.*?\n            case "Specialoffer":'
    if (([regex]::Matches($paymentCode, $rewardBlock)).Count -ne 1) { throw 'PaymentActivity: booster reward block missing' }
    $paymentCode = [regex]::Replace($paymentCode, $rewardBlock, "`n            case `"Specialoffer`":")
    $boosterMethod = '(?s)\n    private void ApplyBooster\(User user, int durationHours, float multiplier, int cashGift\).*?\n    }\n\n    private void RecordMarketPurchase'
    if (([regex]::Matches($paymentCode, $boosterMethod)).Count -ne 1) { throw 'PaymentActivity: ApplyBooster method missing' }
    $paymentCode = [regex]::Replace($paymentCode, $boosterMethod, "`n    private void RecordMarketPurchase")
    $cashWrite = 'user.ClientFlexData["Resource"]["Cash"].asInt += '
    $writeCount = ([regex]::Matches($paymentCode, [regex]::Escape($cashWrite))).Count
    if ($writeCount -ne 10) { throw "PaymentActivity: expected 10 cash writes, found $writeCount" }
    $paymentCode = $paymentCode.Replace($cashWrite, 'AddPurchaseCash(user, purchase, ')
    $paymentCode = [regex]::Replace($paymentCode, '(?m)^(\s*AddPurchaseCash\(user, purchase, [^;]+);', '$1);')
    $purchaseHelper = @'
private void AddPurchaseCash(User user, Purchase purchase, int amount)
{
    if (amount <= 0) return;
    int before = user.ClientFlexData["Resource"]["Cash"].asInt;
    int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
    if (before != after)
    {
        string reason = "Market purchase_" + purchase.ProductId + "_Order_" + purchase.OrderId;
        Newtonsoft.Json.Linq.JArray history;
        string raw = user.ClientFlexData["CashHistory"]["Recent"].asStringDef("");
        try
        {
            history = string.IsNullOrEmpty(raw)
                ? new Newtonsoft.Json.Linq.JArray()
                : Newtonsoft.Json.Linq.JArray.Parse(raw);
        }
        catch (System.Exception)
        {
            history = new Newtonsoft.Json.Linq.JArray();
        }
        history.Add(new Newtonsoft.Json.Linq.JObject
        {
            { "utc", System.DateTime.UtcNow.ToString("o") },
            { "before", before }, { "after", after }, { "reason", reason }
        });
        while (history.Count > 10) history.RemoveAt(0);
        user.ClientFlexData["CashHistory"]["Recent"].asString =
            history.ToString(Newtonsoft.Json.Formatting.None);
        user.ClientFlexData["Resource"]["CashChange"].asString =
            new Newtonsoft.Json.Linq.JObject
            {
                { "before", before }, { "after", after },
                { "reason", reason }
            }.ToString(Newtonsoft.Json.Formatting.None);
        user.ClientFlexData["Resource"]["Cash"].asInt = after;
    }
}
'@
    $lastBrace = $paymentCode.LastIndexOf('}')
    if ($lastBrace -lt 0) { throw 'PaymentActivity: missing class end' }
    $paymentCode = $paymentCode.Insert($lastBrace, "`n    " + $purchaseHelper.Trim() + "`n")
    $payment['Value'] = [LiteDB.BsonValue]::new($paymentCode)
    if (!$globalCollection.Update($payment)) { throw 'PaymentActivity update failed' }
    'Updated GlobalConfig/StoreManager.PaymentCode'
    $db.Dispose(); $db = $null
    [IO.File]::Move($pending, $output, $true)
    "Created $output"
} finally {
    if ($null -ne $db) { $db.Dispose() }
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
}
