public class EntityCode
{
    private const double SecureVersion = 1.81;
    private const string SafeRoot = "ChatPacksSafe";

    private static readonly string[] AllPacks =
    {
        "GeneralMessages", "KalKalMessages", "FriendlyMessages", "HokmBazMessages",
        "Emojis", "Fromg", "Skeleton", "Banana", "Pepe", "MrBean", "Friends", "Zombie"
    };

    private object Gate(User user)
    {
        return string.Intern("Hokm.Economy.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    [RPC]
    public void GetChatPacks(RPCResponse response, User user)
    {
        if (user.Version < SecureVersion)
        {
            SendError(response, "Unsupported client version.");
            return;
        }

        try
        {
            Newtonsoft.Json.Linq.JObject state;
            lock (Gate(user))
                state = CreateSnapshot(user, DateTime.UtcNow);
            response.Echo(state);
        }
        catch (Exception ex)
        {
            Debug.Log("QuickChat.GetChatPacks: " + ex);
            SendError(response, "دریافت وضعیت پک‌ها انجام نشد.");
        }
    }

    [RPC]
    public void BuyChatPack(RPCResponse response, User user, FlexData request)
    {
        Newtonsoft.Json.Linq.JObject result;
        try
        {
            lock (Gate(user))
                result = Buy(user, request);
        }
        catch (Exception ex)
        {
            Debug.Log("QuickChat.BuyChatPack: " + ex);
            SendError(response, user.Version < SecureVersion ? ex.Message : "خرید پک انجام نشد. دوباره تلاش کنید.");
            return;
        }
        response.Echo(result);
    }

    private Newtonsoft.Json.Linq.JObject Buy(User user, FlexData request)
    {
        string packId = request["PackId"].asString;
        bool secure = user.Version >= SecureVersion;
        DateTime now = DateTime.UtcNow;

        if (user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt == 1)
        {
            DateTime grantUntil = now.AddMonths(1);
            string grantExpiry = grantUntil.ToString("O");
            if (secure)
            {
                var diff = new FlexData();
                var savedPacks = user.ServerFlexData[SafeRoot]["Packs"];
                var grantedPacks = diff[SafeRoot]["Packs"];
                var updated = new System.Collections.Generic.List<string>();
                foreach (string pack in AllPacks)
                {
                    DateTime savedExpiry;
                    if (TryUtc(savedPacks[pack].asStringDef(""), out savedExpiry) && savedExpiry >= grantUntil)
                        continue;
                    grantedPacks[pack].asString = grantExpiry;
                    updated.Add(pack);
                }
                if (updated.Count > 0)
                {
                    user.CommitServerFlexData(diff);
                    foreach (string pack in updated) savedPacks[pack].asString = grantExpiry;
                }
            }
            foreach (string pack in AllPacks)
                user.ClientFlexData["Inventory"]["ChatPacks"][pack].asString = grantExpiry;
            var result = PurchaseResult("AllPacks_Premium", grantExpiry);
            if (secure) result["GrantedPacks"] = new Newtonsoft.Json.Linq.JArray((object[])AllPacks);
            return result;
        }

        if (string.IsNullOrEmpty(packId))
            return Error("Invalid pack ID.");

        var mirror = user.ClientFlexData["Inventory"]["ChatPacks"];
        var paidPacks = user.ServerFlexData[SafeRoot]["Packs"];

        if (!secure)
        {
            DateTime legacy;
            if (DateTime.TryParse(mirror[packId].asStringDef(""), null,
                System.Globalization.DateTimeStyles.RoundtripKind, out legacy) && legacy > now)
                return Error("You already have an active subscription for this pack.");
        }

        int price = GetPackCostCash(packId);
        if (price < 0 || (secure && packId == "GeneralMessages"))
            return Error("Requested pack not found in the store.");

        if (secure)
        {
            DateTime paidUntil;
            if (TryUtc(paidPacks[packId].asStringDef(""), out paidUntil) && paidUntil > now)
                return Error("این پک هنوز فعال است.");
        }

        if (!secure && user.ClientFlexData["Resource"]["Coin"].asIntDef(0) < 0)
            return Error("Insufficient coins.");

        lock (CashHistoryGate(user))
        {
            var cash = user.ClientFlexData["Resource"]["Cash"];
            int balance = cash.asIntDef(0);
            string cashReason = packId.EndsWith("Messages", System.StringComparison.Ordinal)
                ? "Chat Pack_" + packId : "Sticker Pack_" + packId;
            if (balance < price)
                return Error("اسکناس نا کافی است، برای خرید به فروشگاه مراجعه کنید!");

            DateTime nextExpiry = now.AddMonths(1);
            string expiry = nextExpiry.ToString("O");
            string previous = paidPacks[packId].asStringDef("");
            DateTime previousExpiry;
            if (!TryUtc(previous, out previousExpiry) || previousExpiry < nextExpiry)
            {
                var diff = new FlexData();
                diff[SafeRoot]["Packs"][packId].asString = expiry;
                RecordCashChange(user, balance, balance - price, cashReason);
                try
                {
                    user.CommitServerFlexData(diff);
                    paidPacks[packId].asString = expiry;
                }
                catch
                {
                    RecordCashChange(user, cash.asIntDef(0), balance, "Purchase rollback_" + packId, refundCategory: CashCategory(cashReason));
                    throw;
                }
            }
            else
            {
                // Legacy purchases still follow the legacy price and renewal checks.
                RecordCashChange(user, balance, balance - price, cashReason);
            }

            mirror[packId].asString = expiry;
            try { user.Analytics("drain_resource", price, "cash_" + cashReason); }
            catch (Exception ex) { Debug.Log("QuickChat analytics: " + ex.Message); }
            return PurchaseResult(packId, expiry);
        }
    }

    private Newtonsoft.Json.Linq.JObject PurchaseResult(string packId, string expiry)
    {
        var result = new Newtonsoft.Json.Linq.JObject();
        result["Status"] = "Success";
        result["PackId"] = packId;
        result["ExpiryDate"] = expiry;
        return result;
    }

    private Newtonsoft.Json.Linq.JObject CreateSnapshot(User user, DateTime now)
    {
        var packs = new Newtonsoft.Json.Linq.JObject();
        foreach (string pack in AllPacks)
        {
            DateTime expiry;
            if (TryUtc(user.ServerFlexData[SafeRoot]["Packs"][pack].asStringDef(""), out expiry) && expiry > now)
                packs[pack] = expiry.ToString("O");
        }

        var result = new Newtonsoft.Json.Linq.JObject();
        result["Status"] = "Success";
        result["Packs"] = packs;
        return result;
    }

    private int GetPackCostCash(string packId)
    {
        switch (packId)
        {
            case "GeneralMessages":
            case "KalKalMessages":
            case "FriendlyMessages":
            case "HokmBazMessages":
                return 5;
            case "Emojis":
            case "Fromg":
            case "Skeleton":
            case "Banana":
            case "Pepe":
            case "MrBean":
            case "Friends":
            case "Zombie":
                return 10;
            default:
                return -1;
        }
    }

    private bool TryUtc(string value, out DateTime utc)
    {
        if (!DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out utc))
        {
            if (string.IsNullOrWhiteSpace(value) || !value.TrimStart().StartsWith("{", StringComparison.Ordinal))
                return false;

            // Tetra exposes BSON datetime values as Extended JSON through asStringDef.
            try
            {
                using (var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(value)))
                {
                    reader.DateParseHandling = Newtonsoft.Json.DateParseHandling.None;
                    var date = Newtonsoft.Json.Linq.JObject.Load(reader)["$date"];
                    var canonical = date as Newtonsoft.Json.Linq.JObject;
                    if (canonical != null)
                        date = canonical["$numberLong"];

                    if (date == null) return false;
                    long milliseconds;
                    if (long.TryParse(date.ToString(), System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out milliseconds))
                    {
                        utc = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
                        return true;
                    }

                    if (date.Type != Newtonsoft.Json.Linq.JTokenType.String ||
                        !DateTime.TryParse((string)date, System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.RoundtripKind, out utc))
                        return false;
                }
            }
            catch (Newtonsoft.Json.JsonException) { return false; }
            catch (ArgumentOutOfRangeException) { return false; }
        }

        utc = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc.ToUniversalTime();
        return true;
    }

    private Newtonsoft.Json.Linq.JObject Error(string message)
    {
        var error = new Newtonsoft.Json.Linq.JObject();
        error["Status"] = "Error";
        error["Message"] = message;
        return error;
    }

    private void SendError(RPCResponse response, string message)
    {
        response.Echo(Error(message));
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