public class EntityCode
{
    // Test feature: pay cash to look at one of the partner's cards.
    // Every setting is a field of the PartnerPeek / Manager entity, so nothing here needs editing.
    // Prices, tables and events are in the Config field as one JSON.
    private const string FeatureName = "PartnerPeek";
    private const int HardMaxCost = 100000;
    private const int IranOffsetMinutes = 210;

    private sealed class Rules
    {
        public bool Enabled;
        // One value per match stage. The last one covers any later stage.
        public int[] BaseCost = { 1, 2, 3 };
        public int[] CostStep = { 1 };
        // Percent of the match at which stages 2, 3, ... begin.
        public int[] StageAt = { 33, 66 };
        public bool RefundUnused = true;
        public string RefundMessage = "";
        // Set from the request, not from the config.
        public int Stage;
        public int MaxCost;
        public int MaxPerMatch;
        public int RevealMs;
    }

    // One record per user. A new session id starts a new match and resets the price.
    private sealed class PeekState
    {
        public string Session = "";
        public int Count;
        public bool Pending;
        public string LastKey = "";
        // Price of the pending peek; -1 when it is not refundable and stays usable instead.
        public int PaidCost = -1;
        // Not saved: cash returned while handling this request.
        public int Refunded;
    }

    [RPC]
    public void GetState(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string session = ReadSession(request);
            lock (CashHistoryGate(user))
            {
                var rules = ReadRules(user, ReadMode(user, session, request), request);
                response.Echo(BuildState(user, rules, ReadState(user, session)));
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "Error", ex.Message);
        }
    }

    /// Charges once. The purchase stays pending until Use or Refund, so a lost reply or a missed turn never costs twice.
    [RPC]
    public void Pay(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string session = ReadSession(request);
            string key = ReadKey(request, "Key");
            lock (CashHistoryGate(user))
            {
                var rules = ReadRules(user, ReadMode(user, session, request), request);
                var state = ReadState(user, session);

                // Set when the client's last Use call did not reach the server.
                string usedKey = request["UsedKey"].asStringDef("");
                // A key already recorded is a repeat and must not clear a newer purchase.
                if (usedKey.Length > 0 && usedKey.Length <= 32 && state.Pending && state.LastKey != usedKey)
                {
                    state.Pending = false;
                    state.LastKey = usedKey;
                    SaveState(user, state);
                }

                if (!rules.Enabled && !state.Pending)
                {
                    SendError(response, "Disabled", "این قابلیت در حال حاضر فعال نیست.");
                    return;
                }
                if (state.LastKey == key)
                {
                    SendError(response, "AlreadyUsed", "در این تریک یک کارت دیده‌ای.");
                    return;
                }
                if (!state.Pending)
                {
                    if (LimitReached(rules, state))
                    {
                        SendError(response, "LimitReached", "سقف استفاده در این مسابقه تمام شده است.");
                        return;
                    }
                    int cost = NextCost(rules, state);
                    if (request["ExpectedCost"].asIntDef(-1) != cost)
                    {
                        var changed = BuildState(user, rules, state);
                        changed["Status"] = "PriceChanged";
                        response.Echo(changed);
                        return;
                    }
                    if (user.ClientFlexData["Resource"]["Cash"].asIntDef(0) < cost)
                    {
                        SendError(response, "NotEnoughCash", "اسکناس کافی نداری!");
                        return;
                    }
                    if (cost > 0) DeductCashInternal(user, cost, FeatureName);
                    state.Count++;
                    state.Pending = true;
                    state.PaidCost = rules.RefundUnused ? cost : -1;
                    SaveState(user, state);
                }
                response.Echo(BuildState(user, rules, state));
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "Error", "خطا در تراکنش: " + ex.Message);
        }
    }

    [RPC]
    public void Use(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string session = ReadSession(request);
            string key = ReadKey(request, "Key");
            lock (CashHistoryGate(user))
            {
                var rules = ReadRules(user, ReadMode(user, session, request), request);
                var state = ReadState(user, session);
                if (state.Pending && state.LastKey != key)
                {
                    state.Pending = false;
                    state.LastKey = key;
                    SaveState(user, state);
                }
                response.Echo(BuildState(user, rules, state));
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "Error", ex.Message);
        }
    }

    /// Returns the cash of a peek that was paid for but never used. Repeating it is harmless.
    [RPC]
    public void Refund(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string session = ReadSession(request);
            lock (CashHistoryGate(user))
            {
                var rules = ReadRules(user, ReadMode(user, session, request), request);
                var state = ReadState(user, session);
                RefundPending(user, state);
                response.Echo(BuildState(user, rules, state));
            }
        }
        catch (System.Exception ex)
        {
            SendError(response, "Error", ex.Message);
        }
    }

    // Call while holding CashHistoryGate. An unused peek does not raise the next price.
    private void RefundPending(User user, PeekState state)
    {
        if (!state.Pending || state.PaidCost < 0) return;
        int amount = state.PaidCost;
        state.Pending = false;
        state.PaidCost = -1;
        state.Count = System.Math.Max(0, state.Count - 1);
        SaveState(user, state);
        if (amount == 0) return;

        int before = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);
        int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
        user.Analytics("source_resource", amount, "cash_" + FeatureName + " refund");
        RecordCashChange(user, before, after, FeatureName + " refund", refundCategory: CashCategory(FeatureName));
        state.Refunded = amount;
    }

    // Order: version, blocked account, allowed account, global switch, table, event.
    // The version limit applies to everybody, allowed accounts included.
    private Rules ReadRules(User user, string mode, FlexData request)
    {
        var cfg = user.GetEntity(FeatureName, "Manager");
        var config = Newtonsoft.Json.Linq.JObject.Parse(cfg["Config"].AsStringDef("{}"));

        // Default, then the table, then every running event. Later values win.
        var rules = new Rules { RevealMs = 1800 };
        ApplyRules(rules, config["Default"]);
        rules.Enabled = false; // A table that is not listed stays closed.
        var tables = config["Tables"] as Newtonsoft.Json.Linq.JObject;
        var table = tables == null ? null : tables[mode];
        if (table != null)
        {
            rules.Enabled = true;
            ApplyRules(rules, table);
        }
        var events = config["Events"] as Newtonsoft.Json.Linq.JArray;
        if (events != null)
        {
            System.DateTime now = System.DateTime.UtcNow.AddMinutes(IranOffsetMinutes);
            foreach (var item in events)
                if (IsEventRunning(item, mode, now)) ApplyRules(rules, item);
        }

        // Older clients do not send their progress and stay in the first stage.
        long lead = request["Lead"].asIntDef(0);
        long target = request["Target"].asIntDef(0);
        if (target > 0)
            foreach (int percent in rules.StageAt)
                if (lead * 100 >= percent * target) rules.Stage++;

        double minVersion;
        if (!double.TryParse(cfg["MinVersion"].AsStringDef("1.84"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out minVersion)) minVersion = 1.84;

        if (user.Version < minVersion - 0.0001) rules.Enabled = false;
        else if (InList(user, cfg["BlockedAccounts"].AsStringDef(""))) rules.Enabled = false;
        else if (InList(user, cfg["AllowedAccounts"].AsStringDef(""))) rules.Enabled = true;
        else rules.Enabled = cfg["Enabled"].AsBoolDef(false) && rules.Enabled;
        return rules;
    }

    // A source is true, false or an object. Fields it does not have keep their value.
    private void ApplyRules(Rules rules, Newtonsoft.Json.Linq.JToken source)
    {
        if (source == null) return;
        if (source.Type == Newtonsoft.Json.Linq.JTokenType.Boolean)
        {
            rules.Enabled = (bool)source;
            return;
        }
        rules.Enabled = (bool?)source["Enabled"] ?? rules.Enabled;
        rules.BaseCost = ReadNumbers(source["BaseCost"], rules.BaseCost);
        rules.CostStep = ReadNumbers(source["CostStep"], rules.CostStep);
        rules.StageAt = ReadNumbers(source["StageAt"], rules.StageAt);
        rules.RefundUnused = (bool?)source["RefundUnused"] ?? rules.RefundUnused;
        rules.RefundMessage = (string)source["RefundMessage"] ?? rules.RefundMessage;
        rules.MaxCost = (int?)source["MaxCost"] ?? rules.MaxCost;
        rules.MaxPerMatch = (int?)source["MaxPerMatch"] ?? rules.MaxPerMatch;
        rules.RevealMs = (int?)source["RevealMs"] ?? rules.RevealMs;
    }

    // A single number or a list. A missing or empty value keeps the current one.
    private int[] ReadNumbers(Newtonsoft.Json.Linq.JToken value, int[] current)
    {
        if (value == null || value.Type == Newtonsoft.Json.Linq.JTokenType.Null) return current;
        var list = value as Newtonsoft.Json.Linq.JArray;
        if (list == null) return new int[] { (int)value };
        if (list.Count == 0) return current;
        var numbers = new int[list.Count];
        for (int i = 0; i < numbers.Length; i++) numbers[i] = (int)list[i];
        return numbers;
    }

    private int ForStage(int[] values, int stage)
    {
        return values[System.Math.Min(stage, values.Length - 1)];
    }

    // "Tables" is a list of mode names, or "*" for every table. From and To are Iran dates.
    private bool IsEventRunning(Newtonsoft.Json.Linq.JToken item, string mode, System.DateTime now)
    {
        try
        {
            var names = item["Tables"];
            bool matches = false;
            if (names is Newtonsoft.Json.Linq.JArray)
                foreach (var name in names) matches |= (string)name == mode || (string)name == "*";
            else matches = (string)names == mode || (string)names == "*";
            return matches && now >= ReadIranDate((string)item["From"], false) &&
                   now < ReadIranDate((string)item["To"], true);
        }
        catch (System.Exception ex)
        {
            // One bad event must not close the feature or start by accident.
            Debug.Log("PartnerPeek event ignored: " + ex.Message + " " + item);
            return false;
        }
    }

    // "1405/09/30" or "1405/09/30 18:00", with Latin or Persian digits.
    // An end is inclusive: a date alone runs to midnight and a time runs to the end of that minute.
    private System.DateTime ReadIranDate(string text, bool isEnd)
    {
        var latin = new System.Text.StringBuilder();
        foreach (char c in text ?? "")
            latin.Append(char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c);
        var match = System.Text.RegularExpressions.Regex.Match(latin.ToString(),
            @"^\s*(1[34]\d\d)[/-](\d{1,2})[/-](\d{1,2})(?:\s+(\d{1,2}):(\d{2}))?\s*$");
        if (!match.Success) throw new System.FormatException("Bad date '" + text + "'");

        bool hasTime = match.Groups[4].Success;
        var date = new System.Globalization.PersianCalendar().ToDateTime(
            int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value),
            hasTime ? int.Parse(match.Groups[4].Value) : 0, hasTime ? int.Parse(match.Groups[5].Value) : 0, 0, 0);
        if (!isEnd) return date;
        return hasTime ? date.AddMinutes(1) : date.AddDays(1);
    }

    private bool InList(User user, string list)
    {
        if (string.IsNullOrEmpty(user.UniqueId)) return false;
        foreach (string id in (list ?? "").Split(new char[] { ',', ';', ' ', '\r', '\n', '\t' },
                     System.StringSplitOptions.RemoveEmptyEntries))
            if (string.Equals(id.TrimStart('#'), user.UniqueId, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private bool LimitReached(Rules rules, PeekState state)
    {
        return rules.MaxPerMatch > 0 && state.Count >= rules.MaxPerMatch;
    }

    private int NextCost(Rules rules, PeekState state)
    {
        long cost = ForStage(rules.BaseCost, rules.Stage) + (long)ForStage(rules.CostStep, rules.Stage) * state.Count;
        if (rules.MaxCost > 0) cost = System.Math.Min(cost, rules.MaxCost);
        return (int)System.Math.Max(0L, System.Math.Min(cost, HardMaxCost));
    }

    private Newtonsoft.Json.Linq.JObject BuildState(User user, Rules rules, PeekState state)
    {
        var cfg = user.GetEntity(FeatureName, "Manager");
        return new Newtonsoft.Json.Linq.JObject {
            { "Status", "Success" },
            // A paid peek stays usable when an event ends or the table closes during the match.
            { "Enabled", state.Pending || (rules.Enabled && !LimitReached(rules, state)) },
            { "Cost", NextCost(rules, state) },
            { "Pending", state.Pending },
            { "Refunded", state.Refunded },
            { "LastKey", state.LastKey },
            { "Message", cfg["PopupMessage"].AsStringDef("") },
            { "ConfirmText", cfg["ConfirmText"].AsStringDef("") },
            { "CancelText", cfg["CancelText"].AsStringDef("") },
            { "RefundMessage", rules.RefundMessage },
            { "RevealMs", System.Math.Max(500, System.Math.Min(10000, rules.RevealMs)) }
        };
    }

    // The match start snapshot knows the real table. Friendly rooms have no snapshot.
    private string ReadMode(User user, string session, FlexData request)
    {
        string requested = request["ModeName"].asStringDef("");
        try
        {
            var starts = Newtonsoft.Json.Linq.JObject.Parse(
                user.ServerFlexData["MatchReward"]["Starts"].asStringDef("{}"));
            var start = starts[session] as Newtonsoft.Json.Linq.JObject;
            string mode = start == null ? null : (string)start["Mode"];
            if (!string.IsNullOrEmpty(mode)) return mode;
        }
        catch (Newtonsoft.Json.JsonException) { }
        return requested;
    }

    private string ReadSession(FlexData request)
    {
        string session = request["SessionId"].asStringDef("");
        if (session.Length == 0 || session.Length > 128) throw new System.InvalidOperationException("Invalid session");
        return session;
    }

    private string ReadKey(FlexData request, string field)
    {
        string key = request[field].asStringDef("");
        if (key.Length == 0 || key.Length > 32) throw new System.InvalidOperationException("Invalid trick");
        return key;
    }

    private PeekState ReadState(User user, string session)
    {
        var state = new PeekState { Session = session };
        try
        {
            var saved = Newtonsoft.Json.Linq.JObject.Parse(
                user.ServerFlexData[FeatureName]["State"].asStringDef("{}"));
            var stored = new PeekState {
                Session = (string)saved["s"] ?? "",
                Count = (int?)saved["c"] ?? 0,
                Pending = (bool?)saved["p"] ?? false,
                LastKey = (string)saved["k"] ?? "",
                PaidCost = (int?)saved["m"] ?? -1
            };
            if (stored.Session == session) return stored;
            // The last match ended before its unused peek was returned.
            RefundPending(user, stored);
            state.Refunded = stored.Refunded;
        }
        catch (Newtonsoft.Json.JsonException) { }
        return state;
    }

    private void SaveState(User user, PeekState state)
    {
        user.ServerFlexData[FeatureName]["State"].asString = new Newtonsoft.Json.Linq.JObject {
            { "s", state.Session }, { "c", state.Count }, { "p", state.Pending }, { "k", state.LastKey },
            { "m", state.Pending ? state.PaidCost : -1 }
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    private void SendError(RPCResponse response, string status, string message)
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", status }, { "Message", message } });
    }

    // The cash history code below is the same copy every paying entity carries (see MatchEconomy.cs).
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
