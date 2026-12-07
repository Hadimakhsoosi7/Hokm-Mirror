public class EntityCode
{
    private static readonly System.DateTime GoldenPathSolarCutoverUtc =
        new System.DateTime(2026, 10, 22, 19, 30, 0, System.DateTimeKind.Utc);

    private string GetGoldenPathSeasonId(System.DateTime nowUtc)
    {
        if (nowUtc < GoldenPathSolarCutoverUtc)
            return nowUtc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        System.DateTime iranTime = nowUtc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        return "IR-" + calendar.GetYear(iranTime).ToString("0000") + "-" +
               calendar.GetMonth(iranTime).ToString("00");
    }

    private void CheckAndResetGoldenPath(User user, System.DateTime nowUtc)
    {
        string currentSeason = GetGoldenPathSeasonId(nowUtc);
        string savedSeason = user.ClientFlexData["GoldenPath"]["SeasonId"].asString;

        if (savedSeason != currentSeason)
        {
            user.ClientFlexData["GoldenPath"]["SeasonId"].asString = currentSeason;
            user.ClientFlexData["GoldenPath"]["HandsWon"].asInt = 0;
            user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 0;
            user.ClientFlexData["GoldenPath"]["ClaimedFree"].asString = ",";
            user.ClientFlexData["GoldenPath"]["ClaimedPremium"].asString = ",";
        }
    }

    [RPC]
    public void BuyGoldenPass(RPCResponse response, User user)
    {
        System.DateTime nowUtc = System.DateTime.UtcNow;
        CheckAndResetGoldenPath(user, nowUtc);

        string currentSeason = GetGoldenPathSeasonId(nowUtc);
        user.Analytics("golden_pass_purchased", 1, currentSeason);

        user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 1;

        try { var clanAccess = user.GetEntity("ClanAccess", "Manager"); if (clanAccess != null) clanAccess.Invoke("AnnounceGoldenPassPurchase", new object[] { user, "season_" + currentSeason }); } catch (System.Exception e) { Debug.Log("ClanGoldenPassGift announce failed: " + e.Message); }

        response.Echo("Success");
    }

    [RPC]
    public void ClaimGoldenPathReward(RPCResponse response, User user, FlexData request)
    {
        CheckAndResetGoldenPath(user, System.DateTime.UtcNow);

        int level = request["Level"].asInt;
        bool isPremium = request["IsPremium"].asBool;

        if (level < 1 || level > 30)
        {
            response.Echo("Error: Invalid level");
            return;
        }

        int winMultiplier = 5;

        if (user.Version > 1.35)
        {
            winMultiplier = 2;
        }

        int requiredWins = level * winMultiplier;

        if (user.ClientFlexData["GoldenPath"]["HandsWon"].asInt < requiredWins)
        {
            response.Echo("Error: Not enough wins for this level");
            return;
        }

        if (isPremium == true)
        {
            if (user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt == 0)
            {
                response.Echo("Error: Premium pass not purchased");
                return;
            }
        }

        string claimKey = "ClaimedFree";
        if (isPremium == true)
        {
            claimKey = "ClaimedPremium";
        }

        string claimedList = user.ClientFlexData["GoldenPath"][claimKey].asString;
        if (string.IsNullOrEmpty(claimedList))
        {
            claimedList = ",";
        }

        string levelMark = level.ToString() + ",";

        if (claimedList.Contains("," + levelMark))
        {
            response.Echo("Error: Reward already claimed");
            return;
        }

        int[] freeCoins = new int[30] {
            150, 200, 300, 250, 0, 300, 350, 400, 500, 0,
            400, 450, 0, 500, 600, 550, 500, 600, 700, 0,
            750, 800, 1000, 900, 0, 1200, 1500, 2000, 2500, 0
        };

        int[] freeCash = new int[30] {
            0, 0, 0, 0, 1, 0, 0, 0, 0, 2,
            0, 0, 1, 0, 0, 0, 0, 0, 0, 2,
            0, 0, 0, 0, 2, 0, 0, 0, 0, 3
        };

        int[] premiumCoins = new int[30] {
            300, 350, 0, 400, 600, 0, 700, 800, 0, 0,
            900, 0, 1000, 1100, 0, 1200, 0, 1300, 1400, 2000,
            0, 1500, 1700, 0, 2000, 0, 2200, 0, 0, 0
        };

        int[] premiumCash = new int[30] {
            0, 0, 1, 0, 0, 1, 0, 0, 2, 3,
            0, 2, 0, 0, 2, 0, 2, 0, 0, 0,
            3, 0, 0, 3, 0, 3, 0, 4, 4, 7
        };

        int coinPrize = 0;
        int cashPrize = 0;
        int index = level - 1;

        if (index >= 0 && index < 30)
        {
            if (isPremium == true)
            {
                coinPrize = premiumCoins[index];
                cashPrize = premiumCash[index];
            }
            else
            {
                coinPrize = freeCoins[index];
                cashPrize = freeCash[index];
            }
        }

        string reason = "Golden Path";

        if (coinPrize > 0)
        {
            user.Analytics("source_resource", coinPrize, "coin_" + reason);

            long currentCoin = user.ClientFlexData["Resource"]["Coin"].asInt;
            if (currentCoin + coinPrize > int.MaxValue)
                user.ClientFlexData["Resource"]["Coin"].asInt = int.MaxValue;
            else
                user.ClientFlexData["Resource"]["Coin"].asInt = (int)(currentCoin + coinPrize);
        }

        if (cashPrize > 0)
        {
            user.Analytics("source_resource", cashPrize, "cash_" + reason);

            lock (CashHistoryGate(user))
            {
                int before = user.ClientFlexData["Resource"]["Cash"].asInt;
                int after = (int)System.Math.Min(int.MaxValue, (long)before + cashPrize);
                RecordCashChange(user, before, after, reason + " level " + level + (isPremium ? " premium" : " free"));
            }
        }

        user.ClientFlexData["GoldenPath"][claimKey].asString = claimedList + levelMark;

        response.Echo("Success");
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