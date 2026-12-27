public class EntityCode
{
    // Each row: Coin, Cash, PalaceItemId (0 = public), RequiredLevel.
    // Palace IDs come from GachaItem. Change prices and levels here, not in the client.
    private readonly System.Collections.Generic.Dictionary<string, int[]> throwableRules = new System.Collections.Generic.Dictionary<string, int[]>
    {
        { "Tomato",       new int[] { 150, 0, 0, 0 } },
        { "Egg",          new int[] { 150, 0, 0, 0 } },
        { "Cola",         new int[] { 150, 0, 0, 0 } },
        { "Flower",       new int[] { 150, 0, 0, 0 } },
        { "Heart",        new int[] { 200, 0, 0, 0 } },
        { "Kiss",         new int[] { 200, 0, 0, 0 } },
        { "Hammer",       new int[] { 150, 0, 0, 0 } },
        { "Tea",          new int[] { 150, 0, 14, 5 } }, // Tea cart
        { "GoldRain",     new int[] { 150, 0, 7, 8 } },  // Decorative chest
        { "Gramophone",   new int[] { 150, 0, 9, 7 } },
        { "Cactus",       new int[] { 150, 0, 4, 3 } },  // Plant
        { "AlarmClock",   new int[] { 150, 0, 10, 6 } },
        { "VelvetCushion", new int[] { 150, 0, 13, 4 } }, // Shared chairs
        { "EsfandSmoke",   new int[] { 150, 0, 12, 9 } }, // Brazier
        { "GoldenLion",   new int[] { 150, 0, 8, 10 } },
        { "RedCarpet",    new int[] { 150, 0, 3, 5 } },
        { "HafezFortune", new int[] { 150, 0, 11, 6 } } // Bookshelf
    };

    private const int ApprovalLifetimeSeconds = 120;
    private const int RetryLifetimeSeconds = 600;
    private const int MaxRecentThrows = 128;

    private void ValidateRule(int[] rule)
    {
        if (rule == null || rule.Length != 4 || rule[0] < 0 || rule[1] < 0 ||
            (rule[0] > 0 && rule[1] > 0) || rule[2] < 0 || rule[3] < 0 || (rule[2] > 0 && rule[3] < 1))
            throw new System.InvalidOperationException("Invalid throwable configuration");
    }

    private Newtonsoft.Json.Linq.JObject PalaceItems(User user)
    {
        var entity = user.GetEntity("GachaInventory", "Manager");
        var items = entity == null ? null : entity.Invoke("GetThrowableUnlockItems", new object[] { user })
            as Newtonsoft.Json.Linq.JObject;
        if (items == null) throw new System.InvalidOperationException("Palace unavailable");
        return items;
    }

    private Newtonsoft.Json.Linq.JObject Availability(int[] rule, Newtonsoft.Json.Linq.JObject items)
    {
        ValidateRule(rule);
        bool available = rule[2] == 0 || items != null;
        var item = items == null ? null : items[rule[2].ToString()] as Newtonsoft.Json.Linq.JObject;
        int level = item == null ? 0 : ((int?)item["Level"] ?? 0);
        bool owned = item != null && ((bool?)item["Owned"] == true);
        return new Newtonsoft.Json.Linq.JObject {
            { "Available", available }, { "Unlocked", rule[2] == 0 || available && owned && level >= rule[3] },
            { "PalaceItemId", rule[2] }, { "RequiredLevel", rule[3] }, { "CurrentLevel", level }
        };
    }

    [RPC]
    public void GetThrowablePrices(RPCResponse response, User user, FlexData request)
    {
        try
        {
            lock (CashHistoryGate(user))
            {
                Newtonsoft.Json.Linq.JObject items = null;
                try { items = PalaceItems(user); }
                catch (System.Exception) { /* Public throwables remain available during a palace outage. */ }
                var prices = new Newtonsoft.Json.Linq.JObject();
                var availability = new Newtonsoft.Json.Linq.JObject();
                foreach (var entry in throwableRules)
                {
                    availability[entry.Key] = Availability(entry.Value, items);
                    prices[entry.Key] = new Newtonsoft.Json.Linq.JArray(entry.Value[0], entry.Value[1]);
                }
                response.Echo(new Newtonsoft.Json.Linq.JObject {
                    { "Status", "Success" }, { "Prices", prices.ToString(Newtonsoft.Json.Formatting.None) },
                    { "Availability", availability }
                });
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در دریافت قیمت آیتم‌ها: " + ex.Message);
        }
    }

    [RPC]
    public void ThrowItemRequest(RPCResponse response, User user, FlexData request)
    {
        try
        {
            lock (CashHistoryGate(user))
            {
                string itemId = request["ItemId"].asStringDef("");
                int seat = request["TargetSeatIndex"].asIntDef(-1);
                int[] rule;
                if (!throwableRules.TryGetValue(itemId, out rule) || seat < 0 || seat >= 4)
                    throw new System.InvalidOperationException("آیتم یا گیرنده نامعتبر است.");
                ValidateRule(rule);
                string receiptId = request["RequestId"].asStringDef("");
                string sessionId = request["SessionId"].asStringDef("");
                string contentId = request["ContentId"].asStringDef("");
                ValidateContentId(itemId, contentId);
                int target = request["TargetPlayerIndex"].asIntDef(-1);
                bool approvedFlow = !string.IsNullOrEmpty(receiptId);
                if (!approvedFlow && rule[2] != 0)
                    throw new System.InvalidOperationException("برای استفاده از این آیتم بازی را به‌روز کنید.");

                var receipts = ReadReceipts(user);
                if (approvedFlow)
                {
                    System.Guid parsed;
                    if (!System.Guid.TryParseExact(receiptId, "N", out parsed) || string.IsNullOrEmpty(sessionId) ||
                        sessionId.Length > 128 || target < 0 || target >= 4)
                        throw new System.InvalidOperationException("درخواست پرتاب نامعتبر است.");
                    var previous = receipts[receiptId] as Newtonsoft.Json.Linq.JObject;
                    if (previous != null)
                    {
                        if (!Matches(previous, sessionId, itemId, target) || ((string)previous["ContentId"] ?? "") != contentId)
                            throw new System.InvalidOperationException("شناسه درخواست تکراری است.");
                        if (!IsApprovalCurrent(previous))
                            throw new System.InvalidOperationException("مهلت اجرای این پرتاب تمام شده است.");
                        ReplyApproval(response, receiptId, (string)previous["ContentId"] ?? "");
                        return;
                    }
                    if (receipts.Count >= MaxRecentThrows)
                        throw new System.InvalidOperationException("لطفاً کمی بعد دوباره امتحان کنید.");
                }

                if (rule[2] != 0 && !(bool)Availability(rule, PalaceItems(user))["Unlocked"])
                    throw new System.InvalidOperationException("آیتم قصر باید متعلق به شما و حداقل سطح " + rule[3] + " باشد.");
                int coins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
                int cash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);
                if (coins < rule[0]) throw new System.InvalidOperationException("سکه کافی برای پرتاب این آیتم ندارید!");
                if (cash < rule[1]) throw new System.InvalidOperationException("اسکناس کافی برای پرتاب این آیتم ندارید!");
                if (rule[0] > 0) DeductCoinInternal(user, rule[0], "Throwable");
                if (rule[1] > 0) DeductCashInternal(user, rule[1], "Throwable");
                if (approvedFlow)
                {
                    receipts[receiptId] = new Newtonsoft.Json.Linq.JObject {
                        { "SessionId", sessionId }, { "ItemId", itemId }, { "TargetPlayerIndex", target },
                        { "ContentId", contentId },
                        { "CreatedUtcTicks", System.DateTime.UtcNow.Ticks }
                    };
                    user.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asString = receipts.ToString(Newtonsoft.Json.Formatting.None);
                }
                ReplyApproval(response, receiptId, contentId);
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش پرتاب آیتم: " + ex.Message);
        }
    }

    private Newtonsoft.Json.Linq.JObject ReadReceipts(User user)
    {
        var receipts = Newtonsoft.Json.Linq.JObject.Parse(user.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asStringDef("{}"));
        long cutoff = System.DateTime.UtcNow.AddSeconds(-RetryLifetimeSeconds).Ticks;
        var expired = new System.Collections.Generic.List<string>();
        foreach (var entry in receipts)
            if (((long?)entry.Value["CreatedUtcTicks"] ?? 0L) < cutoff) expired.Add(entry.Key);
        foreach (string key in expired) receipts.Remove(key);
        return receipts;
    }

    private bool Matches(Newtonsoft.Json.Linq.JObject receipt, string session, string item, int target)
    {
        return (string)receipt["SessionId"] == session && (string)receipt["ItemId"] == item &&
            (int?)receipt["TargetPlayerIndex"] == target;
    }

    private bool IsApprovalCurrent(Newtonsoft.Json.Linq.JObject receipt)
    {
        long created = (long?)receipt["CreatedUtcTicks"] ?? 0L;
        long now = System.DateTime.UtcNow.Ticks;
        return created <= now && created >= now - System.TimeSpan.FromSeconds(ApprovalLifetimeSeconds).Ticks;
    }

    private void ValidateContentId(string itemId, string contentId)
    {
        if (itemId == "HafezFortune" && string.IsNullOrEmpty(contentId))
            throw new System.InvalidOperationException("فال انتخاب‌شده معتبر نیست.");
        if (contentId.Length > 64) throw new System.InvalidOperationException("فال انتخاب‌شده معتبر نیست.");
        foreach (char c in contentId)
            if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                !(c >= '0' && c <= '9') && c != '-' && c != '_')
                throw new System.InvalidOperationException("فال انتخاب‌شده معتبر نیست.");
    }

    private void ReplyApproval(RPCResponse response, string receiptId, string contentId = "")
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Success" }, { "ReceiptId", receiptId }, { "ContentId", contentId } });
    }

    // Every receiver checks the stored payment approval; the broadcast alone grants no palace access.
    [RPC]
    public void VerifyThrowable(RPCResponse response, User user, FlexData request)
    {
        string sender = request["SenderAccountId"].asStringDef("");
        string id = request["ReceiptId"].asStringDef("");
        string session = request["SessionId"].asStringDef("");
        string item = request["ItemId"].asStringDef("");
        int target = request["TargetPlayerIndex"].asIntDef(-1);
        System.Guid parsed;
        if (string.IsNullOrEmpty(sender) || sender.Length > 128 || !System.Guid.TryParseExact(id, "N", out parsed) ||
            string.IsNullOrEmpty(session) || session.Length > 128 || !throwableRules.ContainsKey(item) || target < 0 || target >= 4)
        {
            SendError(response, "پرتاب تأیید نشد.");
            return;
        }
        UserManager.Get(sender, owner =>
        {
            try
            {
                if (owner == null) throw new System.InvalidOperationException();
                lock (CashHistoryGate(owner))
                {
                    var receipt = ReadReceipts(owner)[id] as Newtonsoft.Json.Linq.JObject;
                    if (receipt == null || !Matches(receipt, session, item, target) || !IsApprovalCurrent(receipt))
                        throw new System.InvalidOperationException();
                    ReplyApproval(response, id, (string)receipt["ContentId"] ?? "");
                }
            }
            catch (System.Exception) { SendError(response, "پرتاب تأیید نشد."); }
        });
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

}
