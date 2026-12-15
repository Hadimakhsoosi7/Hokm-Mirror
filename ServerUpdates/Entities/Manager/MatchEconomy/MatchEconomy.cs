public class EntityCode
{
    private System.Collections.Generic.Dictionary<string, int[]> redealPrices = new System.Collections.Generic.Dictionary<string, int[]>
    {
        { "Table_1", new int[] { 50, 0 } },
        { "Table_2", new int[] { 0, 1 } },
        { "Table_3", new int[] { 0, 1 } },
        { "Table_4", new int[] { 0, 5 } },
        { "Table_1_v2", new int[] { 50, 0 } },
        { "Table_2_v2", new int[] { 0, 1 } },
        { "Friendly", new int[] { 100, 0 } },
        { "Default", new int[] { 0, 500 } }
    };

    [RPC]
    public void GetPrices(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string jsonPrices = Newtonsoft.Json.JsonConvert.SerializeObject(redealPrices);
            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Prices"] = jsonPrices;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در دریافت قیمت: " + ex.Message);
        }
    }

    [RPC]
    public void PayForReDeal(RPCResponse response, User user, FlexData request)
    {
        string modeName = request["ModeName"].asStringDef("Table_1");
        int currentRedealCount = request["CurrentRedealCount"].asIntDef(0);

        if (currentRedealCount >= 3)
        {
            SendError(response, "شما حداکثر ۳ بار مجاز به بر زدن مجدد در هر دست هستید.");
            return;
        }

        int costCoins = 0;
        int costCash = 0;

        if (redealPrices.ContainsKey(modeName))
        {
            costCoins = redealPrices[modeName][0]; 
            costCash  = redealPrices[modeName][1];  
        }
        else
        {
            costCoins = redealPrices["Default"][0];
            costCash = redealPrices["Default"][1];
        }

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (costCoins > 0 && currentCoins < costCoins)
        {
            SendError(response, "سکه کافی برای بر زدن مجدد ندارید!");
            return;
        }

        if (costCash > 0 && currentCash < costCash)
        {
            SendError(response, "اسکناس کافی برای بر زدن مجدد ندارید!");
            return;
        }

        try
        {
            if (costCoins > 0) DeductCoinInternal(user, costCoins, "ReDeal_" + modeName);
            if (costCash > 0) DeductCashInternal(user, costCash, "ReDeal_" + modeName);

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش: " + ex.Message);
        }
    }
    
    [RPC]
    public void PayForVoiceChat(RPCResponse response, User user, FlexData request)
    {
        int costCoins = 500;

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);

        if (currentCoins < costCoins)
        {
            SendError(response, "سکه کافی برای تمدید گفتگوی صوتی ندارید!");
            return;
        }

        try
        {
            DeductCoinInternal(user, costCoins, "VoiceChatExtension");

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Message"] = "پرداخت با موفقیت انجام شد";
            
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش: " + ex.Message);
        }
    }

    private void SendError(RPCResponse response, string message)
    {
        var errorResponse = new Newtonsoft.Json.Linq.JObject();
        errorResponse["Status"] = "Error";
        errorResponse["Message"] = message;
        response.Echo(errorResponse);
    }

    private void DeductCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;
        
        user.Analytics("drain_resource", amount, "coin_" + reason);
        
        int current = user.ClientFlexData["Resource"]["Coin"].asInt;
        
        if (current < amount) throw new Exception("Insufficient coins");
        
        user.ClientFlexData["Resource"]["Coin"].asInt = current - amount;
    }

    private void DeductCashInternal(User user, int amount, string reason)
{
    if (amount < 0) return;
    lock (CashHistoryGate(user))
    {
        int before = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (before < amount) throw new System.Exception("Insufficient cash");
        int after = before - amount;
        user.Analytics("drain_resource", amount, "cash_" + reason);
        RecordCashChange(user, before, after, reason);
    }
}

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

    // Diagnostics only. Keep the first report per round in a bounded window.
    private sealed class RoundReport
    {
        public string Reporter;
        public string Hash;
        public string Version;
        public bool MismatchLogged;
    }

    private static readonly object HashGate = new object();
    private static readonly Dictionary<string, RoundReport> Hashes = new Dictionary<string, RoundReport>();
    private static readonly Queue<string> HashKeys = new Queue<string>();

    [RPC]
    public void ReportRoundHash(RPCResponse response, User user, FlexData request)
    {
        if (user == null || !(user.Version >= 1.83))
        {
            response.Echo("Ignored");
            return;
        }
        string id = request["SessionId"].asStringDef("");
        int round = request["Round"].asIntDef(0);
        string hash = request["Hash"].asStringDef("");
        string version = request["Version"].asStringDef("");
        string mode = request["Mode"].asStringDef("");
        if (id.Length == 0 || id.Length > 128 || round < 1 || round > 10000 ||
            hash.Length != 8 || hash.Any(c => !Uri.IsHexDigit(c)) || version.Length > 32 || mode.Length > 48 ||
            (id + version + mode).Any(c => char.IsControl(c)))
        {
            response.Echo("Ignored");
            return;
        }

        string key = id + "/" + round;
        string mismatch = null;
        lock (HashGate)
        {
            RoundReport first;
            if (!Hashes.TryGetValue(key, out first))
            {
                if (HashKeys.Count >= 8192) Hashes.Remove(HashKeys.Dequeue());
                HashKeys.Enqueue(key);
                Hashes[key] = new RoundReport { Reporter = user.UniqueId, Hash = hash, Version = version };
            }
            else if (first.Reporter != user.UniqueId && first.Hash != hash && !first.MismatchLogged)
            {
                first.MismatchLogged = true;
                mismatch = "[Desync] " + mode + " session/round=" + key + " hashes=" +
                    first.Hash + "/" + hash + " versions=" + first.Version + "/" + version;
            }
        }
        if (mismatch != null) Debug.Log(mismatch);
        response.Echo("OK");
    }
}
