public class EntityCode
{
    private const int COIN_PER_CASH = 600;

    private System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();

    // Return the current time in Iran.
    private DateTime GetIranTime()
    {
        return DateTime.UtcNow.AddMinutes(270);
    }

    private static readonly System.DateTime GoldenPathSolarCutoverUtc =
        new System.DateTime(2026, 10, 22, 19, 30, 0, System.DateTimeKind.Utc);

    // Return the Golden Path month ID using the season calendar.
    private string GetGoldenPathSeasonId(System.DateTime nowUtc)
    {
        if (nowUtc < GoldenPathSolarCutoverUtc)
            return nowUtc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        System.DateTime iranTime = nowUtc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        return "IR-" + calendar.GetYear(iranTime).ToString("0000") + "-" +
               calendar.GetMonth(iranTime).ToString("00");
    }

    // Return the daily leaderboard ID.
    private string GetDailyLeaderboardId(int offset = 0)
    {
        return "daily_" + GetIranTime().AddDays(offset).ToString("yyyy-MM-dd");
    }

    // Return the weekly leaderboard ID.
    private string GetWeeklyLeaderboardId(int offset = 0)
    {
        DateTime now         = GetIranTime();
        int diff             = (7 + (now.DayOfWeek - DayOfWeek.Saturday)) % 7;
        DateTime startOfWeek = now.AddDays(-1 * diff).Date;

        return "weekly_" + startOfWeek.AddDays(offset * 7).ToString("yyyy-MM-dd");
    }

    // Return the monthly leaderboard ID.
    private string GetMonthlyLeaderboardId(int offset = 0)
    {
        DateTime now = GetIranTime();

        if (offset != 0)
        {
            now = pc.AddMonths(now, offset);
        }

        int year = pc.GetYear(now);
        int month = pc.GetMonth(now);

        string prefix = year > 1405 || (year == 1405 && month >= 7)
            ? "monthly_v6_"
            : "monthly_";
        return prefix + year.ToString("0000") + "-" + month.ToString("00");
    }

    // Initialize the account and refresh its Golden Path season at login.
    [RPC]
    public void LoginOrRegister(RPCResponse response, User user)
    {
        if (!user.ClientFlexData["Meta"]["HasReceivedWelcomeGift"].asBool)
        {
            AddCoinInternal(user, 2000, "Welcome Gift");
            AddCashInternal(user, 4, "Welcome Gift");
            user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 0;
            user.ProfileFlexData["Progress"]["Trophy"].asInt = 0;
            user.ProfileFlexData["Progress"]["XP"].asInt = 0;

            user.ClientFlexData["Meta"]["HasReceivedWelcomeGift"].asBool = true;
            user.ClientFlexData["Meta"]["IsNewUser"].asBool = true;
        }
        else
        {
            user.ClientFlexData["Meta"]["IsNewUser"].asBool = false;
        }

        CheckAndResetGoldenPath(user);

        // WebShop addition: deliver website purchases waiting in Shop.ToClaim. Login must never fail because of it.
        try { ClaimWebPurchasesInternal(user); } catch (Exception e) { Debug.Log("WebShop claim on login failed: " + user.Id + " / " + e.Message); }

        // WebShop addition: verify paid-but-unreported website payments in the background.
        // Works for every client version; login is not delayed by the Zarinpal call.
        RecoverWebPurchasesInBackground(user);

        response.Echo(user.ClientFlexData.ToJObject());
    }

    // Recover unverified web payments without blocking login.
    private async void RecoverWebPurchasesInBackground(User user)
    {
        try { await RecoverUnverifiedWebPurchases(user); }
        catch (Exception e) { Debug.Log("WebShop recover on login failed: " + user.Id + " / " + e.Message); }
    }

    // ===================== WebShop claim =====================
    // The Webshop live script appends verified website purchases to ClientFlexData.Shop.ToClaim
    // (a JSON array string) and never grants them. This delivers them exactly once.

    private static readonly object WebClaimGate = new object();

    // Deliver web purchases and clear the display list for older clients.
    [RPC]
    public void ClaimWebPurchases(RPCResponse response, User user)
    {
        ClaimWebPurchasesAsync(response, user, true);
    }

    // Deliver web purchases and keep rewards until acknowledgement.
    [RPC]
    public void SyncWebPurchases(RPCResponse response, User user)
    {
        ClaimWebPurchasesAsync(response, user, false);
    }

    // Acknowledge a displayed reward already granted to the player.
    [RPC]
    public void AckWebReward(RPCResponse response, User user, FlexData request)
    {
        var result = new Newtonsoft.Json.Linq.JObject();
        result["Status"] = "Success";
        try
        {
            string id = request["Id"].asStringDef("");
            lock (WebClaimGate)
            {
                var list = ReadWebRewardDisplay(user);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var idToken = list[i]["Id"];
                    if (idToken != null && idToken.ToString() == id)
                        list.RemoveAt(i);
                }
                user.ClientFlexData["Shop"]["Rewards"].asString = list.ToString(Newtonsoft.Json.Formatting.None);
            }
        }
        catch (Exception e)
        {
            Debug.Log("WebShop ack failed: " + user.Id + " / " + e.Message);
            result["Status"] = "Error";
        }
        response.Echo(result);
    }

    // Read the pending web rewards for display.
    private Newtonsoft.Json.Linq.JArray ReadWebRewardDisplay(User user)
    {
        try { return Newtonsoft.Json.Linq.JArray.Parse(user.ClientFlexData["Shop"]["Rewards"].asStringDef("[]")); }
        catch { return new Newtonsoft.Json.Linq.JArray(); }
    }

    // Recover payments, deliver purchases, and return reward details.
    private async void ClaimWebPurchasesAsync(RPCResponse response, User user, bool legacyClient)
    {
        var result = new Newtonsoft.Json.Linq.JObject();
        result["Status"] = "Success";

        // 1) Payments completed on Zarinpal that the website never reported (webshop-compeleted not called).
        try { await RecoverUnverifiedWebPurchases(user); }
        catch (Exception e) { Debug.Log("WebShop recover failed: " + user.Id + " / " + e.Message); }

        // 2) Purchases already written to Shop.ToClaim by the Webshop live script.
        try { ClaimWebPurchasesInternal(user); }
        catch (Exception e)
        {
            Debug.Log("WebShop claim failed: " + user.Id + " / " + e.Message);
            result["Status"]  = "Error";
            result["Message"] = e.Message;
        }

        // Everything delivered since the client last asked (including on login), for the reward panel.
        // CashAdded/CoinsAdded are totals for older clients; Rewards has one entry per purchase.
        int announceCash, announceCoin;
        result["Rewards"]    = TakeWebAnnounce(user, out announceCash, out announceCoin);
        result["CashAdded"]  = announceCash;
        result["CoinsAdded"] = announceCoin;

        if (legacyClient)
        {
            try
            {
                lock (WebClaimGate)
                {
                    if (user.ClientFlexData["Shop"]["Rewards"].asStringDef("[]") != "[]")
                        user.ClientFlexData["Shop"]["Rewards"].asString = "[]";
                }
            }
            catch (Exception e) { Debug.Log("WebShop reward list clear failed: " + user.Id + " / " + e.Message); }
        }

        response.Echo(result);
    }

    // Delivered-but-not-yet-shown website rewards, one entry per purchase: { Cash, Coin, Gift, Message }.
    // Delivery never depends on this; it only drives the client reward panel.
    private const int MaxWebAnnounce = 20;

    // Queue one granted web reward for display.
    private void AddWebAnnounce(User user, int cash, int coin, bool gift, string message)
    {
        if (cash <= 0 && coin <= 0) return;
        lock (WebClaimGate)
        {
            Newtonsoft.Json.Linq.JArray list;
            try { list = Newtonsoft.Json.Linq.JArray.Parse(user.ServerFlexData["WebShop"]["AnnounceList"].asStringDef("[]")); }
            catch { list = new Newtonsoft.Json.Linq.JArray(); }

            list.Add(MakeWebAnnounce(cash, coin, gift, message));
            while (list.Count > MaxWebAnnounce) list.RemoveAt(0);

            user.ServerFlexData["WebShop"]["AnnounceList"].asString = list.ToString(Newtonsoft.Json.Formatting.None);

            // Same reward for the newer client's panel; it stays until AckWebReward.
            var display = ReadWebRewardDisplay(user);
            var shown   = MakeWebAnnounce(cash, coin, gift, message);
            shown["Id"] = Guid.NewGuid().ToString("N");
            display.Add(shown);
            while (display.Count > MaxWebAnnounce) display.RemoveAt(0);
            user.ClientFlexData["Shop"]["Rewards"].asString = display.ToString(Newtonsoft.Json.Formatting.None);
        }
    }

    // Build a web reward entry using C# 5 syntax.
    private static Newtonsoft.Json.Linq.JObject MakeWebAnnounce(int cash, int coin, bool gift, string message)
    {
        var o = new Newtonsoft.Json.Linq.JObject();
        o["Cash"]    = Math.Max(0, cash);
        o["Coin"]    = Math.Max(0, coin);
        o["Gift"]    = gift;
        o["Message"] = message ?? "";
        return o;
    }

    // Read web reward totals and clear the display queue.
    private Newtonsoft.Json.Linq.JArray TakeWebAnnounce(User user, out int totalCash, out int totalCoin)
    {
        totalCash = 0;
        totalCoin = 0;
        lock (WebClaimGate)
        {
            Newtonsoft.Json.Linq.JArray list;
            try { list = Newtonsoft.Json.Linq.JArray.Parse(user.ServerFlexData["WebShop"]["AnnounceList"].asStringDef("[]")); }
            catch { list = new Newtonsoft.Json.Linq.JArray(); }
            if (list.Count > 0) user.ServerFlexData["WebShop"]["AnnounceList"].asString = "[]";

            // Counters left by the previous version of this script.
            int legacyCash = user.ServerFlexData["WebShop"]["AnnounceCash"].asIntDef(0);
            int legacyCoin = user.ServerFlexData["WebShop"]["AnnounceCoin"].asIntDef(0);
            if (legacyCash != 0) user.ServerFlexData["WebShop"]["AnnounceCash"].asInt = 0;
            if (legacyCoin != 0) user.ServerFlexData["WebShop"]["AnnounceCoin"].asInt = 0;
            if (legacyCash > 0 || legacyCoin > 0)
                list.Add(MakeWebAnnounce(legacyCash, legacyCoin, false, ""));

            foreach (var t in list)
            {
                int c;
                if (t["Cash"] != null && int.TryParse(t["Cash"].ToString(), out c)) totalCash += Math.Max(0, c);
                if (t["Coin"] != null && int.TryParse(t["Coin"].ToString(), out c)) totalCoin += Math.Max(0, c);
            }
            return list;
        }
    }

    // Read the order's gift flag and message.
    private void TakeWebOrderNote(User user, string orderId, out bool gift, out string message)
    {
        gift = false;
        message = "";
        try
        {
            var notes = Newtonsoft.Json.Linq.JObject.Parse(user.ServerFlexData["WebShop"]["OrderNotes"].asStringDef("{}"));
            var note  = notes[orderId] as Newtonsoft.Json.Linq.JObject;
            if (note == null) return;
            gift    = note["Gift"] != null && note["Gift"].Type == Newtonsoft.Json.Linq.JTokenType.Boolean && (bool)note["Gift"];
            message = note["Message"] != null ? note["Message"].ToString() : "";
            notes.Remove(orderId);
            user.ServerFlexData["WebShop"]["OrderNotes"].asString = notes.ToString(Newtonsoft.Json.Formatting.None);
        }
        catch (Exception e) { Debug.Log("[WebShop] Order note read failed " + orderId + " / " + e.Message); }
    }

    // ===================== WebShop Zarinpal recovery =====================
    // The website does not call webshop-compeleted after payment, so paid orders stay unverified.
    // Zarinpal lists paid-but-unverified payments; each callback_url carries our orderId.
    // We verify with the exact amount Zarinpal reports (no price math), and grant only on code 100,
    // so a payment is delivered once even if Webshop later verifies it too (that returns 101).

    private const string WebShopMerchantId = "87fdebf4-e42c-4c36-9c6a-ac11f5551ddf";
    private const string ZarinpalUnverifiedUrl = "https://payment.zarinpal.com/pg/v4/payment/unVerified.json";
    private const string ZarinpalVerifyUrl = "https://payment.zarinpal.com/pg/v4/payment/verify.json";

    private static readonly object WebVerifyGate = new object();
    private static readonly System.Collections.Generic.HashSet<string> WebVerifyInFlight =
        new System.Collections.Generic.HashSet<string>();

    // Map each WebShop SKU to its cash amount.
    private int WebShopCashForSku(string sku)
    {
        switch (sku)
        {
            case "gem1": return 15;
            case "gem2": return 35;
            case "gem3": return 80;
            case "gem4": return 180;
            case "gem5": return 400;
            case "gem6": return 900;
            default: return 0;
        }
    }

    // Only payments created by Webshop (webshop-begin) return to this page.
    private const string WebShopCallbackPrefix = "https://hokmbaz.ir/payment/result?";
    private const string WebShopGateway = "web-site";
    private const int WebRecoverCooldownSeconds = 15;

    // Return the matching WebShop price in rials.
    private long WebShopRialsForSku(string sku)
    {
        switch (sku)
        {
            case "gem1": return 129000;
            case "gem2": return 299000;
            case "gem3": return 699000;
            case "gem4": return 1379000;
            case "gem5": return 3379000;
            case "gem6": return 6749000;
            default: return 0;
        }
    }

    // Verify unreported Zarinpal payments and queue them for delivery.
    private async System.Threading.Tasks.Task<int> RecoverUnverifiedWebPurchases(User user)
    {
        // Server-side rate limit: every call hits Zarinpal, so a spamming client must not reach it.
        long nowTicks = DateTime.UtcNow.Ticks;
        lock (WebVerifyGate)
        {
            long lastTicks;
            long.TryParse(user.ServerFlexData["WebShop"]["LastRecoverTicks"].asStringDef(""), out lastTicks);
            if (lastTicks > 0 && nowTicks - lastTicks < TimeSpan.TicksPerSecond * WebRecoverCooldownSeconds)
                return 0;
            user.ServerFlexData["WebShop"]["LastRecoverTicks"].asString = nowTicks.ToString();
        }

        var listReq = new RequestDataPro();
        listReq.SetBody(new { merchant_id = WebShopMerchantId });
        var listRes = await HttpRequestPro.PostAsync<Newtonsoft.Json.Linq.JObject>(ZarinpalUnverifiedUrl, listReq);

        var data = listRes != null && listRes.Data != null ? listRes.Data["data"] : null;
        if (data == null || data.Type != Newtonsoft.Json.Linq.JTokenType.Object)
            return 0;

        var list = data["authorities"] as Newtonsoft.Json.Linq.JArray;
        if (list == null || list.Count == 0)
            return 0;

        int totalCash = 0;

        foreach (var row in list)
        {
            string authority = row["authority"] != null ? row["authority"].ToString() : "";
            string callback  = row["callback_url"] != null ? row["callback_url"].ToString() : "";
            int amount;
            if (string.IsNullOrEmpty(authority) || row["amount"] == null || !int.TryParse(row["amount"].ToString(), out amount))
                continue;

            // In-app Zarinpal payments (Direct_Android via Tetra) use the same merchant; never touch them.
            if (!callback.StartsWith(WebShopCallbackPrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var match = System.Text.RegularExpressions.Regex.Match(callback, @"[?&]orderId=([^&#]+)");
            if (!match.Success)
                continue;
            string orderId = Uri.UnescapeDataString(match.Groups[1].Value);

            var purchase = await Purchase.GetByOrderIdAsync(orderId);
            if (purchase == null || purchase.AccountId != user.Id)
                continue;

            if (purchase.Gateway != WebShopGateway)
                continue;

            // An order is delivered once. Blocks extra payments made against an already delivered orderId.
            if (purchase.State == PurchaseState.Valid)
                continue;

            // If Webshop stored the authority at begin, it must be the same payment.
            bool hasToken = !string.IsNullOrEmpty(purchase.PurchaseToken);
            if (hasToken && purchase.PurchaseToken != authority)
                continue;

            // Without a stored authority, anyone who knows the merchant id could open a cheap payment whose
            // callback carries our orderId, so the paid amount must reach the real Rial price of the sku.
            // PriceIRR is not used: older Webshop versions stored it differently.
            if (!hasToken)
            {
                long expectedRials = WebShopRialsForSku(purchase.ProductId);
                if (expectedRials <= 0 || amount < expectedRials)
                {
                    Debug.Log("[WebShop] Recover rejected low amount order=" + orderId + " paid=" + amount + " expected=" + expectedRials);
                    continue;
                }
            }

            int cash = WebShopCashForSku(purchase.ProductId);
            if (cash <= 0)
                continue;

            lock (WebVerifyGate)
            {
                if (!WebVerifyInFlight.Add(authority))
                    continue;
            }

            try
            {
                var verifyReq = new RequestDataPro();
                verifyReq.SetBody(new { merchant_id = WebShopMerchantId, amount = amount, authority = authority });
                var verifyRes = await HttpRequestPro.PostAsync<Newtonsoft.Json.Linq.JObject>(ZarinpalVerifyUrl, verifyReq);

                var vData = verifyRes != null && verifyRes.Data != null ? verifyRes.Data["data"] : null;
                int code = 0;
                if (vData != null && vData.Type == Newtonsoft.Json.Linq.JTokenType.Object && vData["code"] != null)
                    int.TryParse(vData["code"].ToString(), out code);

                Debug.Log("[WebShop] Recover verify order=" + orderId + " user=" + user.Id + " sku=" + purchase.ProductId + " code=" + code);

                if (code == 100)
                {
                    AddCashInternal(user, cash, "WebShop_" + purchase.ProductId);
                    bool noteGift;
                    string noteMessage;
                    TakeWebOrderNote(user, orderId, out noteGift, out noteMessage);
                    AddWebAnnounce(user, cash, 0, noteGift, noteMessage);
                    totalCash += cash;
                    Debug.Log("[WebShop] Recovered " + purchase.ProductId + " for " + user.Id + " cash=" + cash);

                    try
                    {
                        purchase.State         = PurchaseState.Valid;
                        purchase.PurchaseToken = authority;
                        await purchase.Save();
                    }
                    catch (Exception e) { Debug.Log("[WebShop] Purchase save failed " + orderId + " / " + e.Message); }
                }
            }
            catch (Exception e)
            {
                Debug.Log("[WebShop] Recover verify failed " + orderId + " / " + e.Message);
            }
            finally
            {
                lock (WebVerifyGate) { WebVerifyInFlight.Remove(authority); }
            }
        }

        return totalCash;
    }

    // Deliver queued purchases and return cash, coins, and claim count.
    private int[] ClaimWebPurchasesInternal(User user)
    {
        int totalCash = 0, totalCoin = 0, claimed = 0;
        var announces = new System.Collections.Generic.List<object[]>();

        lock (WebClaimGate)
        {
            string raw = user.ClientFlexData["Shop"]["ToClaim"].asStringDef("[]");
            if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "[]")
                return new int[] { 0, 0, 0 };

            Newtonsoft.Json.Linq.JArray entries;
            try { entries = Newtonsoft.Json.Linq.JArray.Parse(raw); }
            catch (Exception e)
            {
                Debug.Log("WebShop claim: invalid ToClaim for " + user.Id + " / " + e.Message);
                return new int[] { 0, 0, 0 };
            }

            var keep = new Newtonsoft.Json.Linq.JArray();

            foreach (var token in entries)
            {
                var entry = token as Newtonsoft.Json.Linq.JObject;
                int cash, coin;
                if (entry == null || !TryReadWebClaimEntry(entry, out cash, out coin))
                {
                    // Unknown reward types stay in the queue instead of being lost.
                    keep.Add(token);
                    continue;
                }

                string sku = entry["SKU"] != null ? entry["SKU"].ToString() : "";
                if (cash > 0) AddCashInternal(user, cash, "WebShop_" + sku);
                if (coin > 0) AddCoinInternal(user, coin, "WebShop_" + sku);

                totalCash += cash;
                totalCoin += coin;
                claimed++;

                // "Gift" is written only by the new Webshop; old entries had IsGift=true for every purchase.
                bool gift = entry["Gift"] != null && entry["Gift"].Type == Newtonsoft.Json.Linq.JTokenType.Boolean && (bool)entry["Gift"];
                string message = gift && entry["Message"] != null ? entry["Message"].ToString() : "";
                announces.Add(new object[] { cash, coin, gift, message });
                Debug.Log("[WebShop] Claimed " + sku + " for " + user.Id + " cash=" + cash + " coin=" + coin);
            }

            if (claimed == 0)
                return new int[] { 0, 0, 0 };

            // Webshop appends at the end of the array; keep anything added after we read.
            string latest = user.ClientFlexData["Shop"]["ToClaim"].asStringDef("[]");
            if (latest != raw)
            {
                try
                {
                    var latestArr = Newtonsoft.Json.Linq.JArray.Parse(latest);
                    for (int i = entries.Count; i < latestArr.Count; i++)
                        keep.Add(latestArr[i]);
                }
                catch (Exception e) { Debug.Log("WebShop claim: re-read failed " + e.Message); }
            }

            user.ClientFlexData["Shop"]["ToClaim"].asString = keep.ToString(Newtonsoft.Json.Formatting.None);
        }

        foreach (var a in announces)
            AddWebAnnounce(user, (int)a[0], (int)a[1], (bool)a[2], (string)a[3]);

        return new int[] { totalCash, totalCoin, claimed };
    }

    // Read supported rewards from a queued WebShop purchase.
    private bool TryReadWebClaimEntry(Newtonsoft.Json.Linq.JObject entry, out int cash, out int coin)
    {
        cash = 0;
        coin = 0;

        var pfd = entry["PurchaseFlexData"];
        if (pfd != null && pfd.Type == Newtonsoft.Json.Linq.JTokenType.String)
            pfd = Newtonsoft.Json.Linq.JToken.Parse(pfd.ToString());
        if (pfd == null || pfd.Type != Newtonsoft.Json.Linq.JTokenType.Object)
            return false;

        var itemsToken = pfd["Items"];
        if (itemsToken == null)
            return false;

        var items = new System.Collections.Generic.List<Newtonsoft.Json.Linq.JToken>();
        if (itemsToken.Type == Newtonsoft.Json.Linq.JTokenType.Array)
            foreach (var t in itemsToken) items.Add(t);
        else if (itemsToken.Type == Newtonsoft.Json.Linq.JTokenType.Object)
            foreach (var p in ((Newtonsoft.Json.Linq.JObject)itemsToken).Properties()) items.Add(p.Value);
        else
            return false;

        if (items.Count == 0)
            return false;

        foreach (var t in items)
        {
            var item = t.Type == Newtonsoft.Json.Linq.JTokenType.String
                ? Newtonsoft.Json.Linq.JObject.Parse(t.ToString())
                : t as Newtonsoft.Json.Linq.JObject;
            if (item == null)
                return false;

            string type = item["Type"] != null ? item["Type"].ToString() : "";
            int amount;
            if (item["Amount"] == null || !int.TryParse(item["Amount"].ToString(), out amount) || amount < 0)
                return false;

            if (type == "Gem" || type == "gem" || type == "Cash")
                cash += amount;
            else if (type == "Coin" || type == "coin")
                coin += amount;
            else
                return false;
        }

        return true;
    }
    // =========================================================

    // Return the player's current resource balances.
    [RPC]
    public void GetBalance(RPCResponse response, User user)
    {
        response.Echo(user.ClientFlexData["Resource"].ToJObject());
    }

    // Charge for a name change and update the profile.
    [RPC]
    public void ChangeName(RPCResponse response, User user)
    {
        bool hasChangedBefore = user.ClientFlexData["Meta"]["HasChangedName"].asBoolDef(false);

        if (hasChangedBefore)
        {
            if (user.ClientFlexData["Resource"]["Coin"].asInt < 1000)
            {
                response.Echo("Insufficient coins");
                return;
            }

            DeductCoinInternal(user, 1000, "Change Name");
        }

        user.ClientFlexData["Meta"]["HasChangedName"].asBool = true;

        response.Echo("Success");
    }

    // Buy a coin package with in-game cash.
    [RPC]
    public void BuyCoinPackage(RPCResponse response, User user, FlexData request)
    {
        int packageId = request["PackageId"].asInt;

        int costCash = 0;
        int rewardCoins = 0;

        switch (packageId)
        {
            case 1:
                costCash    = 5;
                rewardCoins = 2800;
                break;
            case 2:
                costCash    = 25;
                rewardCoins = 15000;
                break;
            case 3:
                costCash    = 80;
                rewardCoins = 50000;
                break;
            default:
                var invalidResponse = new Newtonsoft.Json.Linq.JObject();
                invalidResponse.Add("Status", "Error");
                invalidResponse.Add("Message", "Pakage is not valid.");
                response.Echo(invalidResponse);
                return;
        }

        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (currentCash < costCash)
        {
            var noCashResponse = new Newtonsoft.Json.Linq.JObject();
            noCashResponse.Add("Status", "Error");
            noCashResponse.Add("Message", "اسکناس کافی نیست.");
            response.Echo(noCashResponse);
            return;
        }

        try
        {
            DeductCashInternal(user, costCash, "Exchange Package_ " + packageId);
            AddCoinInternal(user, rewardCoins, "Exchange Package_ " + packageId);

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse.Add("Status", "Success");
            successResponse.Add("CoinsAdded", rewardCoins);
            response.Echo(successResponse);
        }
        catch (Exception ex)
        {
            var exceptionResponse = new Newtonsoft.Json.Linq.JObject();
            exceptionResponse.Add("Status", "Error");
            exceptionResponse.Add("Message", ex.Message);
            response.Echo(exceptionResponse);
        }
    }

    // Convert in-game cash to coins.
    [RPC]
    public void ExchangeCashForCoin(RPCResponse response, User user, FlexData request)
    {
        int cashToSpend = request["CashToSpend"].asInt;

        if (cashToSpend <= 0)
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "مقدار نامعتبر است";
            response.Echo(errorResponse);
            return;
        }

        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (currentCash < cashToSpend)
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "اسکناس کافی نیست";
            response.Echo(errorResponse);
            return;
        }

        try
        {
            DeductCashInternal(user, cashToSpend, "Exchange Cash To Coin");

            int coinsToAdd = cashToSpend * COIN_PER_CASH;
            AddCoinInternal(user, coinsToAdd, "Exchange Cash To Coin");

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["CoinsAdded"] = coinsToAdd;
            response.Echo(successResponse);
        }
        catch (Exception ex)
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = ex.Message;
            response.Echo(errorResponse);
        }
    }


    private static readonly object RewardSessionGate = new object();

    // Claims without a live session cannot be de-duplicated by id, so they are rate limited.
    private const int EmptySessionRewardCooldownSeconds = 45;

    // Grant match rewards and update progression.
    [RPC]
    public void ClaimMatchReward(RPCResponse response, User user, FlexData request)
    {
        // Gacha addition: capture identity; the original reward code below is unchanged.
        string gachaRewardSessionId = "";
        try { var activeGachaSession = user.CurrentGameSession(); if(activeGachaSession != null) gachaRewardSessionId = activeGachaSession.Id; } catch(Exception e) { Debug.Log("Gacha identity: "+e.Message); }

        string modeName = request["ModeName"].asString;
        bool isWinner = request["IsWinner"].asBool;

        int myPoints = request["MyPoints"].asInt;
        int rewardType = request["RewardType"].asInt;

        int baseRewardAmount = 0;
        int baseXpReward = 0;
        int baseWinTrophy = 0;
        int loseTrophyPenalty = 0;

        switch (modeName)
        {
            case "Table_1":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Table_2":
                baseRewardAmount  = 4500;
                baseXpReward      = 30;
                baseWinTrophy     = 50;
                loseTrophyPenalty = 25;
                break;
            case "Table_3":
                baseRewardAmount  = 4700;
                baseXpReward      = 30;
                baseWinTrophy     = 75;
                loseTrophyPenalty = 40;
                break;
            case "Table_4":
                baseRewardAmount  = 30000;
                baseXpReward      = 35;
                baseWinTrophy     = 100;
                loseTrophyPenalty = 60;
                break;
            case "Table_1_v2":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Table_2_v2":
                baseRewardAmount  = 1700;
                baseXpReward      = 25;
                baseWinTrophy     = 50;
                loseTrophyPenalty = 25;
                break;
            case "Tarneeb":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Shelem":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Coup":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Upside":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Treasure":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Thunder":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
            case "Liars":
                baseRewardAmount  = 300;
                baseXpReward      = 15;
                baseWinTrophy     = 30;
                loseTrophyPenalty = 10;
                break;
            default:
                Debug.Log("[CHEAT DETECTED][CHEAT DETECTED][CHEAT DETECTED][CHEAT DETECTED][CHEAT DETECTED][CHEAT DETECTED]");
                user.ClientFlexData["Meta"]["IsCheater"].asBool = true;

                var errorResponse = new Newtonsoft.Json.Linq.JObject();
                errorResponse.Add("Status", "Error");
                errorResponse.Add("Message", "Invalid table data detected.");
                response.Echo(errorResponse);
                return;
        }

        // One reward per game session. Empty IDs are limited by a short cooldown.
        bool hasSessionId = !string.IsNullOrEmpty(gachaRewardSessionId);
        bool repeatedReward;
        long nowTicks = System.DateTime.UtcNow.Ticks;

        lock (RewardSessionGate)
        {
            if (hasSessionId)
            {
                repeatedReward =
                    user.ServerFlexData["MatchReward"]["LastSessionId"].asStringDef("") == gachaRewardSessionId;

                if (!repeatedReward)
                    user.ServerFlexData["MatchReward"]["LastSessionId"].asString = gachaRewardSessionId;
            }
            else
            {
                long lastRewardTicks;
                long.TryParse(user.ServerFlexData["MatchReward"]["LastRewardTicks"].asStringDef(""), out lastRewardTicks);
                repeatedReward = lastRewardTicks > 0 &&
                    nowTicks - lastRewardTicks < System.TimeSpan.TicksPerSecond * EmptySessionRewardCooldownSeconds;
            }

            if (!repeatedReward)
                user.ServerFlexData["MatchReward"]["LastRewardTicks"].asString = nowTicks.ToString();
        }

        if (!hasSessionId)
        {
            Debug.Log("[Reward] Missing session id: user=" + user.Id + " mode=" + modeName + " win=" + isWinner + " repeated=" + repeatedReward);
        }

        if (repeatedReward)
        {
            if (hasSessionId)
                Debug.Log("[Reward] Duplicate ignored: user=" + user.Id + " session=" + gachaRewardSessionId);

            var duplicateResponse = new Newtonsoft.Json.Linq.JObject();
            duplicateResponse.Add("Status", "Success");
            duplicateResponse.Add("Mode", modeName);
            duplicateResponse.Add("IsWinner", isWinner);
            duplicateResponse.Add("XpGiven", 0);
            duplicateResponse.Add("TrophyChange", 0);
            duplicateResponse.Add("CoinsGiven", 0);
            duplicateResponse.Add("BoosterMultiplier", 1.0f);
            duplicateResponse.Add("Duplicate", true);
            response.Echo(duplicateResponse);
            return;
        }

        PrepareMonthlySeasonForMatch(user);

        int finalRewardAmount = baseRewardAmount;
        int finalXpReward = baseXpReward;
        int finalWinTrophy = baseWinTrophy;
        int finalLoseTrophyPenalty = loseTrophyPenalty;
        float appliedMultiplier = 1.0f;

        int currentTrophies = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);

        if (!isWinner)
        {
            if (currentTrophies <= 500)
            {
                finalLoseTrophyPenalty = 0;
            }
            else if (currentTrophies < 1000)
            {
                float multiplier = (currentTrophies - 500) / 500f;
                finalLoseTrophyPenalty = (int)(loseTrophyPenalty * multiplier);
            }
        }

        if (isWinner)
        {
            System.DateTime boosterExpiry = user.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(System.DateTime.MinValue);

            if (System.DateTime.UtcNow < boosterExpiry)
            {
                appliedMultiplier = user.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1.0f);

                finalRewardAmount = (int)(baseRewardAmount * appliedMultiplier);
                finalXpReward = (int)(baseXpReward * appliedMultiplier);
            }
        }

        AddXpInternal(user, finalXpReward);

        int currentGames = user.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
        user.ProfileFlexData["Stats"]["TotalGames"].asInt = currentGames + 1;

        int actualDeducted = 0;

        if (isWinner)
        {
            if (finalRewardAmount > 0 && rewardType == 0)
            {
                AddCoinInternal(user, finalRewardAmount, "Match Win_" + modeName);
            }
            AddTrophyInternal(user, finalWinTrophy, "Match Win_" + modeName);

            int currentWins = user.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
            user.ProfileFlexData["Stats"]["TotalWins"].asInt = currentWins + 1;
        }
        else
        {
            actualDeducted = System.Math.Min(currentTrophies, finalLoseTrophyPenalty);
            DeductTrophyInternal(user, actualDeducted, "Match Lose_" + modeName);
        }

        if (myPoints > 0)
        {
            AddGoldenPathPointsInternal(user, myPoints);
        }

        // Gacha addition: original money, trophies and GoldenPath were already handled above.
        try { var gacha = user.GetEntity("GachaInventory", "Manager"); if(gacha != null && !string.IsNullOrEmpty(gachaRewardSessionId)) gacha.Invoke("RecordRewardedMatch", new object[]{user, gachaRewardSessionId, modeName, isWinner}); else if(gacha != null) Debug.Log("Gacha chest skipped: missing active match identity"); } catch(Exception e) { Debug.Log("Gacha chest grant failed; original match reward preserved: "+e.Message); }

        string metaDataString = GenerateLeaderboardMetaData(user);
        int trophyDelta = isWinner ? finalWinTrophy : -actualDeducted;

        string monthlyLeaderboardId = GetMonthlyLeaderboardId();
        CustomLeaderboardManager.IncValue(GetDailyLeaderboardId(), user.Id, trophyDelta, metaDataString);
        CustomLeaderboardManager.IncValue(GetWeeklyLeaderboardId(), user.Id, trophyDelta, metaDataString);

        try { var clanWeekly = user.GetEntity("ClanWeeklyLeaderboard", "Manager"); if(clanWeekly != null) clanWeekly.Invoke("RecordMatchScore", new object[]{user, gachaRewardSessionId, trophyDelta}); } catch(Exception e) { Debug.Log("ClanWeekly record failed: "+e.Message); }


        var responseData = new Newtonsoft.Json.Linq.JObject();
        responseData.Add("Status", "Success");
        responseData.Add("Mode", modeName);
        responseData.Add("IsWinner", isWinner);
        responseData.Add("XpGiven", finalXpReward);
        responseData.Add("TrophyChange", trophyDelta);
        responseData.Add("CoinsGiven", isWinner && rewardType == 0 ? finalRewardAmount : 0);
        responseData.Add("BoosterMultiplier", appliedMultiplier);

        QueueMonthlyTrophySync(user, monthlyLeaderboardId, () =>
        {
            response.Echo(responseData);
        });
    }






    private static readonly object MonthlySyncGate = new object();

    private static readonly System.Collections.Generic.Dictionary<string,
        System.Collections.Generic.Queue<System.Action>> MonthlySyncQueues =
        new System.Collections.Generic.Dictionary<string,
            System.Collections.Generic.Queue<System.Action>>();

    // Queue a trophy sync for this player and leaderboard.
    private void QueueMonthlyTrophySync(
        User user, string leaderboardId, System.Action onComplete)
    {
        string key = leaderboardId + ":" + user.Id;
        System.Action job = () =>
        {
            SyncMonthlyTrophy(user, leaderboardId, () =>
            {
                try
                {
                    onComplete();
                }
                finally
                {
                    FinishMonthlyTrophySync(key);
                }
            });
        };

        bool start;
        lock (MonthlySyncGate)
        {
            System.Collections.Generic.Queue<System.Action> queue;
            if (!MonthlySyncQueues.TryGetValue(key, out queue))
            {
                queue = new System.Collections.Generic.Queue<System.Action>();
                MonthlySyncQueues.Add(key, queue);
            }
            queue.Enqueue(job);
            start = queue.Count == 1;
        }

        if (start) job();
    }

    // Finish the current trophy sync and start the next.
    private static void FinishMonthlyTrophySync(string key)
    {
        System.Action next = null;
        lock (MonthlySyncGate)
        {
            var queue = MonthlySyncQueues[key];
            queue.Dequeue();
            if (queue.Count == 0)
                MonthlySyncQueues.Remove(key);
            else
                next = queue.Peek();
        }
        if (next != null) next();
    }

    // Sync the player's trophies to the monthly leaderboard.
    private void SyncMonthlyTrophy(
        User user, string leaderboardId, System.Action onComplete)
    {
        int completed = 0;
        System.Action finish = () =>
        {
            if (System.Threading.Interlocked.Exchange(ref completed, 1) == 0)
                onComplete();
        };

        try
        {
            CustomLeaderboardManager.Get(leaderboardId, leaderboard =>
            {
                if (leaderboard == null)
                {
                    Debug.Log("Monthly trophy sync: leaderboard unavailable.");
                    finish();
                    return;
                }

                try
                {
                    string metaData = GenerateLeaderboardMetaData(user);
                    leaderboard.IncValue(user.Id, 0f, metaData, row =>
                    {
                        try
                        {
                            if (row == null)
                            {
                                Debug.Log("Monthly trophy sync: score unavailable.");
                                finish();
                                return;
                            }

                            int target = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
                            double current = (double)row.score;
                            double correction = (double)target - current;
                            float increment = (float)correction;

                            if (double.IsNaN(correction) ||
                                double.IsInfinity(correction) ||
                                (double)increment != correction ||
                                (double)(float)target != (double)target)
                            {
                                Debug.Log("Monthly trophy sync: score cannot be represented exactly.");
                                finish();
                                return;
                            }

                            if (correction == 0d)
                            {
                                finish();
                                return;
                            }

                            leaderboard.IncValue(
                                user.Id, increment, GenerateLeaderboardMetaData(user), verified =>
                                {
                                    try
                                    {
                                        if (verified == null ||
                                            (double)verified.score != (double)target)
                                            Debug.Log("Monthly trophy sync: verification failed.");
                                    }
                                    finally
                                    {
                                        finish();
                                    }
                                });
                        }
                        catch (System.Exception ex)
                        {
                            Debug.Log("Monthly trophy sync: " + ex.Message);
                            finish();
                        }
                    });
                }
                catch (System.Exception ex)
                {
                    Debug.Log("Monthly trophy sync: " + ex.Message);
                    finish();
                }
            });
        }
        catch (System.Exception ex)
        {
            Debug.Log("Monthly trophy sync: " + ex.Message);
            finish();
        }
    }


    // Apply the season rollover and then add match points.
    private void AddGoldenPathPointsInternal(User user, int pointsToAdd)
    {
        if (pointsToAdd <= 0) return;

        CheckAndResetGoldenPath(user);

        int currentPoints = user.ClientFlexData["GoldenPath"]["HandsWon"].asInt;
        if (currentPoints < 150)
        {
            int newTotal = currentPoints + pointsToAdd;
            if (newTotal > 150) newTotal = 150;

            user.ClientFlexData["GoldenPath"]["HandsWon"].asInt = newTotal;
        }
    }

    // Reset Golden Path progress and premium when the month changes.
    private void CheckAndResetGoldenPath(User user)
    {
        string currentSeason = GetGoldenPathSeasonId(DateTime.UtcNow);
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

    // Add experience to the player's profile.
    public void AddXpInternal(User user, int amount)
    {
        if (amount < 0) return;

        long current = user.ProfileFlexData["Progress"]["XP"].asInt;
        if (current + amount > int.MaxValue)
            user.ProfileFlexData["Progress"]["XP"].asInt = int.MaxValue;
        else
            user.ProfileFlexData["Progress"]["XP"].asInt = (int)(current + amount);
    }

    // Grant coins and record the source.
    public void AddCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "coin_" + reason);

        long current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Coin"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Coin"].asInt = (int)(current + amount);
    }

    // Deduct coins and record the spend.
    public void DeductCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "coin_" + reason);

        int current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current < amount)
            throw new Exception("Insufficient coins");

        user.ClientFlexData["Resource"]["Coin"].asInt = current - amount;
    }

    // Grant in-game cash and record the source.
    public void AddCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "cash_" + reason);

        long current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Cash"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Cash"].asInt = (int)(current + amount);
    }

    // Deduct in-game cash and record the spend.
    public void DeductCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "cash_" + reason);

        int current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current < amount)
            throw new Exception("Insufficient cash");

        user.ClientFlexData["Resource"]["Cash"].asInt = current - amount;
    }

    // Grant trophies and record the source.
    public void AddTrophyInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "trophy_" + reason);

        user.ProfileFlexData["Progress"]["Trophy"].asInt += amount;
    }

    // Deduct trophies and record the loss.
    public void DeductTrophyInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "trophy_" + reason);

        int current = user.ProfileFlexData["Progress"]["Trophy"].asInt;
        user.ProfileFlexData["Progress"]["Trophy"].asInt = Math.Max(0, current - amount);
    }

    // Prepare monthly leaderboard entry and apply trophy conversion.
    private bool PrepareMonthlySeasonForMatch(User user)
    {
        System.DateTime seasonTime = GetIranTime();
        int seasonYear = pc.GetYear(seasonTime);
        int seasonMonth = pc.GetMonth(seasonTime);
        if (seasonYear < 1405 || (seasonYear == 1405 && seasonMonth < 7))
            return false;

        string currentMonthId = GetMonthlyLeaderboardId();
        const int threshold = 8000;
        string lastConversionSeason = user.ClientFlexData["Meta"]["LastTrophyConversionSeason"].asString;

        bool shouldConvertTrophies = seasonYear > 1405 || (seasonYear == 1405 && seasonMonth >= 8);

        if (shouldConvertTrophies && lastConversionSeason != currentMonthId)
        {
            int oldTrophies = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
            if (oldTrophies > threshold)
            {
                long excess = (long)oldTrophies - threshold;
                int convertedTrophies = (int)System.Math.Min(10000L, threshold + excess / 35);
                user.ProfileFlexData["Progress"]["Trophy"].asInt = convertedTrophies;
            }

            user.ClientFlexData["Meta"]["LastTrophyConversionSeason"].asString = currentMonthId;
        }

        string lastJoinedMonth = user.ClientFlexData["Meta"]["LastMonthlyLeaderboardJoin"].asString;
        if (lastJoinedMonth == currentMonthId)
            return false;

        user.ClientFlexData["Meta"]["LastMonthlyLeaderboardJoin"].asString = currentMonthId;
        return true;
    }

    // Build the player's leaderboard profile metadata.
    private string GenerateLeaderboardMetaData(User user)
    {
        Newtonsoft.Json.Linq.JObject metaData = new Newtonsoft.Json.Linq.JObject();

        string realName = user.ClientFlexData["Meta"]["Nickname"].asString;
        metaData["Nickname"] = string.IsNullOrEmpty(realName) ? user.Nickname : realName;
        metaData["UniqueId"] = user.UniqueId;

        string realAvatar = user.ClientFlexData["Avatar"]["SelectedAvatar"].asString;
        if (string.IsNullOrEmpty(realAvatar))
        {
            realAvatar = "Avatar01";
        }

        int userXP = user.ProfileFlexData["Progress"]["XP"].asIntDef(0);
        if (userXP == 0 && user.ProfileFlexData["Stats"] != null)
        {
            userXP = user.ProfileFlexData["Stats"]["XP"].asIntDef(0);
        }

        Newtonsoft.Json.Linq.JObject profileNode = new Newtonsoft.Json.Linq.JObject();

        Newtonsoft.Json.Linq.JObject appearanceNode = new Newtonsoft.Json.Linq.JObject();
        appearanceNode["Selected"] = realAvatar;
        profileNode["Appearance"] = appearanceNode;

        Newtonsoft.Json.Linq.JObject statsNode = new Newtonsoft.Json.Linq.JObject();
        statsNode["XP"] = userXP;
        statsNode["TotalGames"] = user.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
        statsNode["TotalWins"] = user.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        profileNode["Stats"] = statsNode;

        Newtonsoft.Json.Linq.JObject avatarNode = new Newtonsoft.Json.Linq.JObject();
        avatarNode["SelectedAvatar"] = realAvatar;
        profileNode["Avatar"] = avatarNode;

        Newtonsoft.Json.Linq.JObject progressNode = new Newtonsoft.Json.Linq.JObject();
        progressNode["XP"] = userXP;
        progressNode["Trophy"] = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
        profileNode["Progress"] = progressNode;

        int isPremium = user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0);
        Newtonsoft.Json.Linq.JObject goldenPathNode = new Newtonsoft.Json.Linq.JObject();
        goldenPathNode["IsPremium"] = isPremium;
        profileNode["GoldenPath"] = goldenPathNode;

        metaData["ProfileFlexData"] = profileNode;

        if (user.ProfileFlexData["Badges"] != null)
        {
            metaData["Badges"] = user.ProfileFlexData["Badges"].ToJObject();
        }
        else
        {
            metaData["Badges"] = new Newtonsoft.Json.Linq.JObject();
        }

        return metaData.ToString(Newtonsoft.Json.Formatting.None);
    }


    private static readonly object RoundHashGate = new object();
    private static readonly System.Collections.Generic.Dictionary<string, string> RoundHashes =
    new System.Collections.Generic.Dictionary<string, string>();
    private static int roundHashChecks = 0;
    private static int roundHashMismatches = 0;

    // Record round hashes and log mismatches.
    [RPC]
    public void ReportRoundHash(RPCResponse response, User user, FlexData request)
    {
        string sessionId = request["SessionId"].asStringDef("");
        int round = request["Round"].asIntDef(0);
        string hash = request["Hash"].asStringDef("");
        string version = request["Version"].asStringDef("");

        if (sessionId.Length == 0 || sessionId.Length > 128 || hash.Length == 0 || hash.Length > 16 || version.Length > 32)
        {
            response.Echo("Ignored");
            return;
        }

        string key = sessionId + ":" + round;
        string current = hash + "@" + version;
        string first = null;
        bool isMismatch = false;
        bool logSummary = false;
        int checks = 0;
        int mismatches = 0;

        lock (RoundHashGate)
        {
            if (RoundHashes.Count > 20000) RoundHashes.Clear();

            if (!RoundHashes.TryGetValue(key, out first))
            {
                RoundHashes[key] = current;
            }
            else
            {
                roundHashChecks++;
                isMismatch = !first.StartsWith(hash + "@");
                if (isMismatch) roundHashMismatches++;
                logSummary = roundHashChecks % 200 == 0;
            }

            checks = roundHashChecks;
            mismatches = roundHashMismatches;
        }

        if (isMismatch)
            Debug.Log("[Desync] session=" + sessionId + " round=" + round + " first=" + first + " now=" + current + " user=" + user.Id);

        if (logSummary)
            Debug.Log("[DesyncCheck] checks=" + checks + " mismatches=" + mismatches);

        response.Echo("OK");
    }

}
