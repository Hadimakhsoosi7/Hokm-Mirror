public class EntityCode
{
    private bool Linked(User user)
    {
        return user.IsVerifyPhoneNumber && !string.IsNullOrWhiteSpace(user.PhoneNumber);
    }

    private bool Social(string key)
    {
        return key == "Telegram" || key == "Instagram" || key == "Rubika";
    }

    private string Link(Entity config, string key)
    {
        if (!Social(key)) return "";
        string url = (config[key + "Url"].AsString ?? "").Trim();
        string host = key == "Telegram" ? "t.me" : key == "Instagram" ? "instagram.com" : "rubika.ir";
        return url.StartsWith("https://" + host + "/", System.StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https://www." + host + "/", System.StringComparison.OrdinalIgnoreCase) ? url : "";
    }

    private JObject Status(User user, Entity config)
    {
        var result = new JObject();
        result["Status"] = "Success";
        result["Linked"] = Linked(user);
        result["ReferralClaimed"] = user.ServerFlexData["Referral"]["InviteeClaimed"].asBoolDef(false);
        foreach (string key in new string[] { "Account", "Telegram", "Instagram", "Rubika" })
        {
            var row = new JObject();
            row["Coins"] = config[key + "Coins"].AsInt;
            row["Url"] = Link(config, key);
            row["Claimed"] = user.ServerFlexData["FreePrizes"][key].asBoolDef(false);
            result[key] = row;
        }
        return result;
    }

    [RPC]
    public void GetFreePrizes(RPCResponse response, User user)
    {
        lock (CashHistoryGate(user))
            response.Echo(Status(user, user.GetEntity("Promo", "Manager")));
    }

    [RPC]
    public void ClaimFreePrize(RPCResponse response, User user, string key)
    {
        lock (CashHistoryGate(user))
        {
            var config = user.GetEntity("Promo", "Manager");
            var result = Status(user, config);
            int granted = 0;
            // A social click is self-reported. Never use it as proof of membership.
            if ((key == "Account" && Linked(user)) || (Social(key) && Link(config, key) != ""))
            {
                int amount = config[key + "Coins"].AsInt;
                if (amount > 0 && !user.ServerFlexData["FreePrizes"][key].asBoolDef(false)
                    && user.ClientFlexData["Resource"]["Coin"].asInt <= int.MaxValue - amount)
                {
                    user.ServerFlexData["FreePrizes"][key].asBool = true;
                    AddCoinInternal(user, amount, "FreePrize_" + key);
                    result[key]["Claimed"] = true;
                    granted = amount;
                }
            }
            result["CoinsAdded"] = granted;
            response.Echo(result);
        }
    }

    private string NormalizeCode(string value)
    {
        return (value ?? "").Trim().Replace('ي', 'ی').Replace('ك', 'ک').ToUpperInvariant();
    }

    private bool ReadDate(string value, out System.DateTimeOffset date)
    {
        date = System.DateTimeOffset.MinValue;
        if (string.IsNullOrWhiteSpace(value)) return true;
        return System.DateTimeOffset.TryParseExact(value.Trim(), "yyyy-MM-dd HH:mm zzz",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out date);
    }

    private JObject Reject(string code, string message)
    {
        return new JObject { { "Status", "Error" }, { "Code", code }, { "Message", message } };
    }

    [RPC]
    public void RedeemPromoCode(RPCResponse response, User user, FlexData request)
    {
        JObject result;
        try
        {
            lock (CashHistoryGate(user))
            {
                result = RedeemLocked(user, request);
            }
        }
        catch (Exception ex)
        {
            Debug.Log("Promo unavailable: " + ex.GetType().Name);
            result = Reject("Unavailable", "ثبت کد فعلاً در دسترس نیست.");
        }
        response.Echo(result);
    }

    private JObject RedeemLocked(User user, FlexData request)
    {
        var config = user.GetEntity("PromoSettings", "Manager");
        if (config == null || !config["Enabled"].AsBool)
            return Reject("Disabled", "ثبت کد هدیه فعلاً غیرفعال است.");

        string code = NormalizeCode(config["GiftCode"].AsString);
        int coins = config["RewardCoins"].AsInt;
        int cash = config["RewardCash"].AsInt;
        string start = config["StartsAt"].AsString;
        string end = config["EndsAt"].AsString;
        System.DateTimeOffset from, until;
        if (code.Length == 0 || code.Length > 64 || coins < 0 || cash < 0 ||
            (coins == 0 && cash == 0) || !ReadDate(start, out from) || !ReadDate(end, out until) ||
            (!string.IsNullOrWhiteSpace(end) && until <= from))
            return Reject("InvalidConfig", "ثبت کد هدیه فعلاً در دسترس نیست.");

        var now = System.DateTimeOffset.UtcNow;
        var state = user.ServerFlexData["FreePrizes"];
        long seconds = CashUnixTime(now.UtcDateTime);
        long window;
        if (!long.TryParse(state["PromoWindow"].asStringDef(""), out window) ||
            seconds < window || seconds - window >= 60)
        {
            state["PromoWindow"].asString = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            state["PromoAttempts"].asInt = 0;
        }
        int attempts = state["PromoAttempts"].asIntDef(0);
        if (attempts >= 5)
            return Reject("RateLimit", "تعداد تلاش‌ها زیاد است. یک دقیقه دیگر امتحان کنید.");

        string raw = request == null ? "" : request["Code"].asStringDef("");
        if (raw.Length > 64 || NormalizeCode(raw) != code)
        {
            state["PromoAttempts"].asInt = attempts + 1;
            return Reject("InvalidCode", "کد هدیه درست نیست.");
        }
        if (now < from) return Reject("NotStarted", "زمان استفاده از این کد هنوز نرسیده است.");
        if (!string.IsNullOrWhiteSpace(end) && now >= until)
            return Reject("Expired", "مهلت استفاده از این کد به پایان رسیده است.");

        var history = Newtonsoft.Json.Linq.JArray.Parse(state["PromoHistory"].asStringDef("[]"));
        string previous = NormalizeCode(user.ClientFlexData["Meta"]["LastPromoCode"].asStringDef(""));
        if (previous != "" && !ContainsCode(history, previous))
        {
            history.Add(previous);
            state["PromoHistory"].asString = history.ToString(Newtonsoft.Json.Formatting.None);
        }
        if (ContainsCode(history, code))
            return Reject("AlreadyClaimed", "جایزه این کد را قبلاً دریافت کرده‌اید.");

        var wallet = user.ClientFlexData["Resource"];
        if (wallet["Coin"].asInt > int.MaxValue - coins || wallet["Cash"].asInt > int.MaxValue - cash)
            return Reject("WalletFull", "موجودی حساب به سقف مجاز رسیده است.");

        // Reserve before crediting. Never automatically replay an ambiguous grant.
        history.Add(code);
        state["PromoHistory"].asString = history.ToString(Newtonsoft.Json.Formatting.None);
        if (cash > 0) AddCashInternal(user, cash, "Promo Code");
        if (coins > 0) AddCoinInternal(user, coins, "Promo Code");
        user.ClientFlexData["Meta"]["LastPromoCode"].asString = code;
        return new JObject { { "Status", "Success" }, { "CoinsAdded", coins }, { "CashAdded", cash } };
    }

    private bool ContainsCode(Newtonsoft.Json.Linq.JArray history, string code)
    {
        foreach (var item in history)
            if (NormalizeCode((string)item) == code) return true;
        return false;
    }

    #region Internal Methods (Server Authoritative)
    
    private void AddCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        long current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Coin"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Coin"].asInt = (int)(current + amount);

        try { user.Analytics("source_resource", amount, "coin_" + reason); }
        catch (Exception ex) { Debug.Log("Coin analytics failed: " + ex.GetType().Name); }
    }

    private void AddCashInternal(User user, int amount, string reason)
{
    if (amount < 0) return;
    try { user.Analytics("source_resource", amount, "cash_" + reason); }
    catch (Exception ex) { Debug.Log("Cash analytics failed: " + ex.GetType().Name); }
    lock (CashHistoryGate(user))
    {
        int before = user.ClientFlexData["Resource"]["Cash"].asInt;
        int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
        RecordCashChange(user, before, after, reason);
    }
}
    
    #endregion

    private object CashHistoryGate(User user)
    {
        // A bounded set of locks shared by all script assemblies in this process.
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private string CashCategory(string reason)
    {
        if (reason == "Welcome Gift") return "welcomeGift";
        if (reason == "Promo Code") return "promo";
        if (reason == "Buy Avatar") return "avatar";
        if (reason == "Card Skin") return "cardSkin";
        if (reason == "Throwable") return "throwable";
        if (reason == "Gacha" || reason == "Gacha recovery") return "gacha";
        if (string.IsNullOrEmpty(reason)) return "other";
        var ordinal = System.StringComparison.Ordinal;
        if (reason.StartsWith("Daily Reward Day_", ordinal)) return "dailyReward";
        if (reason.StartsWith("Golden Path level ", ordinal)) return "goldenPath";
        if (reason.StartsWith("Monthly Leaderboard Rank_", ordinal)) return "leaderboard";
        if (reason.StartsWith("WebShop_", ordinal)) return "webPurchase";
        if (reason.StartsWith("Market purchase_", ordinal)) return "marketPurchase";
        if (reason.StartsWith("Exchange ", ordinal)) return "exchange";
        if (reason.StartsWith("ReDeal_", ordinal)) return "redeal";
        if (reason.StartsWith("Buy_", ordinal)) return "booster";
        if (reason.StartsWith("Gacha_", ordinal)) return "gacha";
        if (reason.StartsWith("Chat Pack_", ordinal)) return "chatPack";
        if (reason.StartsWith("Sticker Pack_", ordinal)) return "stickerPack";
        return "other";
    }

    // Call while holding CashHistoryGate, from the balance read through this write.
    private void RecordCashChange(User user, int before, int after, string reason,
        string orderId = null, string product = null, int requested = 0, string refundCategory = null)
    {
        long delta = (long)after - before;
        bool hasOrder = requested > 0 && !string.IsNullOrWhiteSpace(orderId);
        if (delta == 0 && !hasOrder) return;

        const Newtonsoft.Json.Formatting compact = Newtonsoft.Json.Formatting.None;
        var cashHistory = user.ClientFlexData["CashHistory"];
        long utc = CashUnixTime(System.DateTime.UtcNow);
        var summary = new Newtonsoft.Json.Linq.JObject();
        string rawSummary = cashHistory["Summary"].asStringDef("");
        if (!string.IsNullOrEmpty(rawSummary))
        {
            try { summary = Newtonsoft.Json.Linq.JObject.Parse(rawSummary); }
            catch (Newtonsoft.Json.JsonException) { }
        }
        long since = CashReadTime(summary["t"] ?? summary["sinceUtc"]);
        var earned = CashReadTotals(summary, "e", "earned");
        var spent = CashReadTotals(summary, "s", "spent");
        var refunded = CashReadTotals(summary, "r", "refunded");
        var grants = CashReadGrants(summary);
        if (delta != 0)
        {
            var totals = delta < 0 ? spent : (refundCategory == null ? earned : refunded);
            string key = CashCategoryKey(refundCategory ?? CashCategory(reason));
            totals[key] = CashAmountToken(CashAmount(totals[key]), System.Math.Abs(delta));
        }

        if (hasOrder)
        {
            int channel = CashCategory(reason) == "webPurchase" ? 1 : 0;
            long previousCredited = 0;
            long previousRequested = 0;
            foreach (var token in grants)
            {
                var item = token as Newtonsoft.Json.Linq.JArray;
                if (item == null || item.Count < 5 || (string)item[0] != orderId ||
                    (string)item[1] != product || (int)item[4] != channel) continue;
                previousCredited = CashAmount(item[3]);
                previousRequested = item.Count > 5 ? CashAmount(item[5]) : previousCredited;
                item.Remove();
                break;
            }
            grants.Add(CashGrant(orderId, product, utc, channel,
                CashAmountToken(previousCredited, System.Math.Max(0L, delta)),
                CashAmountToken(previousRequested, requested)));
        }

        while (grants.Count > 5) grants.RemoveAt(0);
        var output = new Newtonsoft.Json.Linq.JObject { { "t", since == 0 ? utc : since } };
        if (earned.Count > 0) output["e"] = earned;
        if (spent.Count > 0) output["s"] = spent;
        if (refunded.Count > 0) output["r"] = refunded;
        if (grants.Count > 0) output["p"] = grants;
        string summaryJson = output.ToString(compact);
        if (delta != 0)
        {
            var recent = new Newtonsoft.Json.Linq.JArray();
            string rawRecent = cashHistory["Recent"].asStringDef("");
            if (!string.IsNullOrEmpty(rawRecent))
            {
                try { recent = Newtonsoft.Json.Linq.JArray.Parse(rawRecent); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            var lastChange = new Newtonsoft.Json.Linq.JObject
            {
                { "before", before }, { "after", after }, { "reason", reason }
            };
            var recentOutput = new Newtonsoft.Json.Linq.JArray();
            for (int i = System.Math.Max(0, recent.Count - 9); i < recent.Count; i++)
            {
                var item = recent[i] as Newtonsoft.Json.Linq.JObject;
                if (item == null)
                {
                    if (recent[i] is Newtonsoft.Json.Linq.JArray) recentOutput.Add(recent[i]);
                    continue;
                }
                if (item["before"] == null || item["after"] == null) continue;
                long previousBefore = (long)item["before"];
                recentOutput.Add(new Newtonsoft.Json.Linq.JArray(CashReadTime(item["utc"]), previousBefore,
                    (long)item["after"] - previousBefore, (string)item["reason"]));
            }
            recentOutput.Add(new Newtonsoft.Json.Linq.JArray(utc, before, delta, reason));
            string recentJson = recentOutput.ToString(compact);

            user.ClientFlexData["Resource"]["Cash"].asInt = after;
            cashHistory["Recent"].asString = recentJson;
            user.ClientFlexData["Resource"]["CashChange"].asString = lastChange.ToString(compact);
        }
        cashHistory["Summary"].asString = summaryJson;
    }

    private long CashUnixTime(System.DateTime utc)
    {
        var epoch = new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
        return (utc.Ticks - epoch.Ticks) / System.TimeSpan.TicksPerSecond;
    }

    private long CashReadTime(Newtonsoft.Json.Linq.JToken value)
    {
        if (value == null) return 0;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Integer) return CashAmount(value);
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Date)
            return CashUnixTime(((System.DateTimeOffset)value).UtcDateTime);
        System.DateTimeOffset parsed;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.String &&
            System.DateTimeOffset.TryParse((string)value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out parsed))
            return CashUnixTime(parsed.UtcDateTime);
        return 0;
    }

    private string CashCategoryKey(string category)
    {
        switch (category)
        {
            case "welcomeGift": return "w";
            case "promo": return "p";
            case "avatar": return "a";
            case "cardSkin": return "s";
            case "throwable": return "t";
            case "gacha": return "g";
            case "dailyReward": return "d";
            case "goldenPath": return "h";
            case "leaderboard": return "l";
            case "webPurchase": return "b";
            case "marketPurchase": return "m";
            case "exchange": return "e";
            case "redeal": return "r";
            case "booster": return "u";
            case "chatPack": return "c";
            case "stickerPack": return "k";
            default: return "o";
        }
    }

    private Newtonsoft.Json.Linq.JObject CashReadTotals(Newtonsoft.Json.Linq.JObject summary, string key, string oldKey)
    {
        var current = summary[key] as Newtonsoft.Json.Linq.JObject;
        if (current != null) return current;
        var totals = new Newtonsoft.Json.Linq.JObject();
        var old = summary[oldKey] as Newtonsoft.Json.Linq.JObject;
        if (old == null) return totals;
        foreach (var item in old.Properties())
        {
            long amount = CashAmount(item.Value);
            if (amount == 0) continue;
            string category = CashCategoryKey(item.Name);
            totals[category] = CashAmountToken(CashAmount(totals[category]), amount);
        }
        return totals;
    }

    private Newtonsoft.Json.Linq.JArray CashReadGrants(Newtonsoft.Json.Linq.JObject summary)
    {
        var current = summary["p"] as Newtonsoft.Json.Linq.JArray;
        if (current != null) return current;
        var grants = new Newtonsoft.Json.Linq.JArray();
        var old = summary["purchaseGrants"] as Newtonsoft.Json.Linq.JArray;
        if (old == null) return grants;
        for (int i = System.Math.Max(0, old.Count - 5); i < old.Count; i++)
        {
            var item = old[i] as Newtonsoft.Json.Linq.JObject;
            if (item == null || item["requested"] == null || item["credited"] == null) continue;
            grants.Add(CashGrant((string)item["orderId"], (string)item["product"], CashReadTime(item["utc"]),
                (string)item["channel"] == "webPurchase" ? 1 : 0, item["credited"], item["requested"]));
        }
        return grants;
    }

    private Newtonsoft.Json.Linq.JArray CashGrant(string orderId, string product, long utc, int channel,
        Newtonsoft.Json.Linq.JToken credited, Newtonsoft.Json.Linq.JToken requested)
    {
        var grant = new Newtonsoft.Json.Linq.JArray(orderId, product, utc, credited, channel);
        if (CashAmount(credited) != CashAmount(requested)) grant.Add(requested);
        return grant;
    }

    private long CashAmount(Newtonsoft.Json.Linq.JToken value)
    {
        long amount;
        return value != null && long.TryParse(value.ToString(), out amount) && amount > 0 ? amount : 0;
    }

    private Newtonsoft.Json.Linq.JValue CashAmountToken(long previous, long amount)
    {
        long next = previous + System.Math.Min(long.MaxValue - previous, amount);
        return next <= 9007199254740991L
            ? new Newtonsoft.Json.Linq.JValue(next)
            : new Newtonsoft.Json.Linq.JValue(next.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

}