using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>ClanAccess"
public class EntityCode
{
    private const string GiftHmacSecret = "Hokm.ClanGoldenPassGift.v1.9f4c2a7e";
    private const int MaxActiveGiftClaims = 200;
    private const int MaxPublishedGifts = 50;

    private object Gate(User user) { return string.Intern("Hokm.Economy.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128)); }
    private Entity Settings(User user) { return user.GetEntity("ClanAccess", "Manager"); }
    private int Level(User user) { int xp = user.ProfileFlexData["Progress"]["XP"].asIntDef(0); return Math.Max(1, (int)Math.Floor((Math.Sqrt(1d + Math.Max(0, xp) / 12.5d) - 1d) / 2d) + 1); }
    private int Cost(User user) { int cost = Settings(user)["CreateCostCoin"].AsIntDef(2000); if (cost < 0) throw new InvalidOperationException("InvalidConfig"); return cost; }
    private int GoldenPassGiftCoin(User user)
    {
        int reward = Settings(user)["GoldenPassGiftCoin"].AsIntDef(500);
        return reward > 0 ? reward : 500;
    }
    private int GoldenPassGiftExpiryHours(User user)
    {
        int hours = Settings(user)["GoldenPassGiftExpiryHours"].AsIntDef(72);
        return hours > 0 ? Math.Min(hours, 720) : 72;
    }
    private string Access(User user)
    {
        if (!Settings(user)["Enabled"].AsBoolDef(true)) return "AllianceDisabled";
        if (Level(user) < Math.Max(1, Settings(user)["MinLevel"].AsIntDef(2))) return "LevelRequired";
        return null;
    }
    private void Error(RPCResponse response, string code) { response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Error" }, { "Code", code } }); }
    private void ProjectScore(User user)
    {
        int trophy = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(-1);
        if (trophy < 0) throw new InvalidOperationException("InvalidTrophyState");
        if (user.GetResource("Trophy", -1) != trophy) user.SetResource("Trophy", trophy, "Alliance access score");
    }

    private static string ComputeGiftMac(string payload)
    {
        byte[] keyBytes = System.Text.Encoding.UTF8.GetBytes(GiftHmacSecret);
        byte[] dataBytes = System.Text.Encoding.UTF8.GetBytes(payload);
        using (var hmac = new System.Security.Cryptography.HMACSHA256(keyBytes))
        {
            byte[] hash = hmac.ComputeHash(dataBytes);
            var sb = new System.Text.StringBuilder(16);
            for (int i = 0; i < 8 && i < hash.Length; i++)
                sb.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    private static string CreateSignedGiftId(string clanId, string buyerId, int rewardCoins, long expiresTicks)
    {
        string expiresText = expiresTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string coinsText = rewardCoins.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string payload = "gp|" + clanId + "|" + buyerId + "|" + coinsText + "|" + expiresText;
        string sig = ComputeGiftMac(payload);
        return payload + "|" + sig;
    }

    private static bool TryVerifyGiftId(string giftId, out string clanId, out string buyerId, out int rewardCoins, out long expiresTicks, out string signature)
    {
        clanId = null;
        buyerId = null;
        rewardCoins = 0;
        expiresTicks = 0;
        signature = null;
        if (string.IsNullOrEmpty(giftId) || giftId.Length > 180) return false;
        string[] parts = giftId.Split('|');
        if (parts.Length != 6 || parts[0] != "gp") return false;
        if (string.IsNullOrEmpty(parts[1]) || string.IsNullOrEmpty(parts[2]) || string.IsNullOrEmpty(parts[4]) || string.IsNullOrEmpty(parts[5]))
            return false;
        int parsedCoins;
        if (!int.TryParse(parts[3], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsedCoins))
            return false;
        if (parsedCoins <= 0 || parsedCoins > 1000000) return false;
        long parsedExpires;
        if (!long.TryParse(parts[4], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsedExpires))
            return false;
        if (parsedExpires <= 0) return false;
        string payload = "gp|" + parts[1] + "|" + parts[2] + "|" + parts[3] + "|" + parts[4];
        string expectedSig = ComputeGiftMac(payload);
        if (!string.Equals(parts[5], expectedSig, StringComparison.Ordinal)) return false;
        clanId = parts[1];
        buyerId = parts[2];
        rewardCoins = parsedCoins;
        expiresTicks = parsedExpires;
        signature = parts[5];
        return true;
    }

    // Claims are stored as "signature:expiresTicks". An entry is dropped only after its gift has expired,
    // so a gift that can still be verified can never be claimed twice.
    private static string PruneExpiredClaims(string csv, long nowTicks, out int activeCount)
    {
        activeCount = 0;
        var result = new System.Text.StringBuilder(",");
        foreach (string entry in (csv ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = entry.IndexOf(':');
            if (separator <= 0) continue;
            long expires;
            if (!long.TryParse(entry.Substring(separator + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out expires))
                continue;
            if (expires <= nowTicks) continue;
            result.Append(entry);
            result.Append(',');
            activeCount++;
        }
        return result.ToString();
    }

    private static string ToClientClaimList(string claims)
    {
        var result = new System.Text.StringBuilder(",");
        foreach (string entry in claims.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = entry.IndexOf(':');
            result.Append(separator > 0 ? entry.Substring(0, separator) : entry);
            result.Append(',');
        }
        return result.ToString();
    }

    private static string NormalizeCsv(string csv)
    {
        if (string.IsNullOrEmpty(csv)) return ",";
        string result = csv.Trim();
        if (!result.StartsWith(",", StringComparison.Ordinal)) result = "," + result;
        if (!result.EndsWith(",", StringComparison.Ordinal)) result = result + ",";
        return result;
    }

    private static string AppendBoundedCsv(string csv, string item, int maxItems)
    {
        string normalized = NormalizeCsv(csv);
        string token = "," + item + ",";
        if (normalized.IndexOf(token, StringComparison.Ordinal) >= 0) return normalized;
        string combined = normalized + item + ",";
        string[] parts = combined.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= maxItems) return combined;
        int start = parts.Length - maxItems;
        var sb = new System.Text.StringBuilder();
        sb.Append(',');
        for (int i = start; i < parts.Length; i++)
        {
            sb.Append(parts[i]);
            sb.Append(',');
        }
        return sb.ToString();
    }

    [RPC] public void GetStatus(RPCResponse response, User user)
    {
        try { lock (Gate(user)) {
            string error = Access(user);
            response.Echo(new Newtonsoft.Json.Linq.JObject {
                { "Status", "Success" }, { "Allowed", error == null }, { "Code", error ?? "" },
                { "MinLevel", Math.Max(1, Settings(user)["MinLevel"].AsIntDef(2)) }, { "Level", Level(user) },
                { "CreateCostCoin", Cost(user) },
                { "GoldenPassClanGiftCoin", GoldenPassGiftCoin(user) },
                { "ClosedMessage", Settings(user)["ClosedMessage"].AsStringDef("بخش اتحاد به‌زودی در دسترس قرار می‌گیرد.") }
            });
        } } catch { Error(response, "InvalidConfig"); }
    }

    [RPC] public void Prepare(RPCResponse response, User user)
    {
        try { lock (Gate(user)) {
            string error = Access(user); if (error != null) { Error(response, error); return; }
            ProjectScore(user);
            response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Success" } });
        } } catch (Exception e) { Error(response, e is InvalidOperationException ? e.Message : "AllianceError"); }
    }

    // Invoked server-side from StoreManager.PaymentActivity (case "goldenpath2") and Manager>GoldenPath.BuyGoldenPass.
    public void AnnounceGoldenPassPurchase(User user, string purchaseKey)
    {
        SendGoldenPassGift(user, purchaseKey);
    }

    // Only Unique IDs listed in the GoldenPassGiftTestAccounts property may use this; an empty list disables it.
    [RPC] public void SendTestGoldenPassGift(RPCResponse response, User user)
    {
        if (!IsGiftTestAccount(user))
        {
            Error(response, "NotAllowed");
            return;
        }

        string failure = SendGoldenPassGift(user, "test_" + DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (failure != null)
        {
            Error(response, failure);
            return;
        }
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Success" } });
    }

    private bool IsGiftTestAccount(User user)
    {
        if (user == null || string.IsNullOrEmpty(user.UniqueId)) return false;
        string allowed = Settings(user)["GoldenPassGiftTestAccounts"].AsStringDef("");
        foreach (string id in (allowed ?? "").Split(new char[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(id.TrimStart('#'), user.UniqueId, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    // Gifts live in clan ClientFlexData instead of the chat, so clients older than 1.78 never see them.
    private static void PublishGift(User user, string clanId, string giftId, int rewardCoins, long expiresTicks)
    {
        lock (string.Intern("Hokm.ClanGoldenPassGifts." + clanId))
        {
            long nowTicks = DateTime.UtcNow.Ticks;
            var items = new Newtonsoft.Json.Linq.JArray();
            string raw = user.Clan.ClientFlexData["GoldenPassGifts"]["Items"].asStringDef("");
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    foreach (var item in Newtonsoft.Json.Linq.JArray.Parse(raw))
                    {
                        if ((long?)item["ExpiresTicks"] > nowTicks) items.Add(item);
                    }
                }
                catch (Exception e)
                {
                    Debug.Log("ClanGoldenPassGift invalid gift list: " + e.Message);
                }
            }

            items.Add(new Newtonsoft.Json.Linq.JObject
            {
                { "GiftId", giftId },
                { "BuyerId", user.Id },
                { "BuyerName", string.IsNullOrWhiteSpace(user.Nickname) ? "هم‌اتحادی" : user.Nickname.Trim() },
                { "Coins", rewardCoins },
                { "SentTicks", nowTicks },
                { "ExpiresTicks", expiresTicks }
            });
            while (items.Count > MaxPublishedGifts) items.RemoveAt(0);
            user.Clan.ClientFlexData["GoldenPassGifts"]["Items"].asString = items.ToString(Newtonsoft.Json.Formatting.None);
        }
    }

    // Returns null when the gift was published, otherwise a failure code.
    private string SendGoldenPassGift(User user, string purchaseKey)
    {
        try
        {
            if (user == null || user.Clan == null || string.IsNullOrEmpty(user.Clan.Id)) return "NotInClan";
            if ((int)user.Clan.GetUserAccess(user) > (int)ClanUserAccess.User) return "NotInClan";

            string clanId = user.Clan.Id;
            string dedupKey = string.IsNullOrEmpty(purchaseKey)
                ? ("season_" + user.ClientFlexData["GoldenPath"]["SeasonId"].asStringDef(DateTime.UtcNow.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)))
                : purchaseKey.Trim();
            dedupKey = dedupKey.Replace(",", "_").Replace("|", "_");

            int rewardCoins;
            string giftId;
            long expiresTicks;
            lock (Gate(user))
            {
                string sentKeys = NormalizeCsv(user.ServerFlexData["ClanGifts"]["SentKeys"].asStringDef(","));
                if (sentKeys.IndexOf("," + dedupKey + ",", StringComparison.Ordinal) >= 0) return "AlreadySent";
                user.ServerFlexData["ClanGifts"]["SentKeys"].asString = AppendBoundedCsv(sentKeys, dedupKey, 32);
                rewardCoins = GoldenPassGiftCoin(user);
                expiresTicks = DateTime.UtcNow.AddHours(GoldenPassGiftExpiryHours(user)).Ticks;
                giftId = CreateSignedGiftId(clanId, user.Id, rewardCoins, expiresTicks);
            }

            PublishGift(user, clanId, giftId, rewardCoins, expiresTicks);
            return null;
        }
        catch (Exception e)
        {
            Debug.Log("ClanGoldenPassGift announce error: " + e.Message);
            return "AnnounceError";
        }
    }

    [RPC] public void ClaimGoldenPassGift(RPCResponse response, User user, FlexData request)
    {
        string giftId = request != null ? request["GiftId"].asStringDef("").Trim() : "";
        string giftClanId;
        string buyerId;
        int rewardCoins;
        long expiresTicks;
        string signature;
        if (!TryVerifyGiftId(giftId, out giftClanId, out buyerId, out rewardCoins, out expiresTicks, out signature))
        {
            Error(response, "GiftNotFound");
            return;
        }
        long nowTicks = DateTime.UtcNow.Ticks;
        if (expiresTicks <= nowTicks)
        {
            Error(response, "GiftExpired");
            return;
        }

        try
        {
            lock (Gate(user))
            {
                if (user == null || user.Clan == null || string.IsNullOrEmpty(user.Clan.Id) ||
                    (int)user.Clan.GetUserAccess(user) > (int)ClanUserAccess.User)
                {
                    Error(response, "NotInClan");
                    return;
                }
                if (!string.Equals(user.Clan.Id, giftClanId, StringComparison.Ordinal))
                {
                    Error(response, "GiftNotFound");
                    return;
                }
                if (string.Equals(user.Id, buyerId, StringComparison.Ordinal))
                {
                    Error(response, "CannotClaimOwnGift");
                    return;
                }

                int activeClaims;
                string claimed = PruneExpiredClaims(user.ServerFlexData["ClanGifts"]["Claimed"].asStringDef(","), nowTicks, out activeClaims);
                if (claimed.IndexOf("," + signature + ":", StringComparison.Ordinal) >= 0)
                {
                    user.ClientFlexData["ClanGifts"]["Claimed"].asString = ToClientClaimList(claimed);
                    Error(response, "AlreadyClaimed");
                    return;
                }
                if (activeClaims >= MaxActiveGiftClaims)
                {
                    Error(response, "GiftLimitReached");
                    return;
                }

                string updatedClaimed = claimed + signature + ":" + expiresTicks.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",";
                user.ServerFlexData["ClanGifts"]["Claimed"].asString = updatedClaimed;
                user.ClientFlexData["ClanGifts"]["Claimed"].asString = ToClientClaimList(updatedClaimed);

                long currentCoin = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
                int newCoin = currentCoin + rewardCoins > int.MaxValue ? int.MaxValue : (int)(currentCoin + rewardCoins);
                user.ClientFlexData["Resource"]["Coin"].asInt = newCoin;
                user.Analytics("source_resource", rewardCoins, "coin_ClanGoldenPassGift");

                response.Echo(new Newtonsoft.Json.Linq.JObject
                {
                    { "Status", "Success" },
                    { "GiftId", giftId },
                    { "RewardCoin", rewardCoins },
                    { "CurrentCoin", newCoin }
                });
            }
        }
        catch
        {
            Error(response, "GiftClaimFailed");
        }
    }

    // A persistent receipt blocks concurrent/replayed debit and ambiguous crash recovery.
    // No client-supplied cost, balance, XP, account ID or level is trusted.
    [RPC] public async void Create(RPCResponse response, User user, FlexData request)
    {
        string id = request["RequestId"].asStringDef("");
        string name = request["Name"].asStringDef("").Trim();
        string description = request["Description"].asStringDef("").Trim();
        int visibility = request["Visibility"].asIntDef(-1);
        int emblem = request["EmblemIndex"].asIntDef(0);
        double minimum = request["MinimumScore"].asFloatDef(-1);
        int quotedCost = request["QuotedCost"].asIntDef(-1);
        if (id.Length < 16 || id.Length > 64 || name.Length < 2 || name.Length > 32 || description.Length > 300 ||
            visibility < 0 || visibility > 2 || emblem < 0 || emblem > 100 || minimum < 0 || double.IsNaN(minimum) || double.IsInfinity(minimum))
        { Error(response, "InvalidCreateRequest"); return; }
        string fingerprint = new Newtonsoft.Json.Linq.JObject { { "Name", name }, { "Description", description },
            { "Visibility", visibility }, { "Emblem", emblem }, { "Minimum", minimum } }.ToString(Newtonsoft.Json.Formatting.None);
        try {
            var core = await TetraEngine.PUser.GetUser_LoginToken(user.LoginToken);
            if (core == null) { Error(response, "AllianceError"); return; }
            lock (Gate(user)) {
                string error = Access(user); if (error != null) { Error(response, error); return; }
                string raw = user.ServerFlexData["ClanAccess"]["CreateReceipt"].asStringDef("");
                if (raw != "") {
                    var previous = Newtonsoft.Json.Linq.JObject.Parse(raw);
                    string state = (string)previous["State"];
                    if ((string)previous["Id"] == id) {
                        if ((string)previous["Fingerprint"] != fingerprint) { Error(response, "RequestConflict"); return; }
                        if (state == "Created") { response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Success" } }); return; }
                        Error(response, state == "Refunded" ? "CreateFailed" : "CreatePending"); return;
                    }
                    if (state != "Created" && state != "Refunded") { Error(response, "CreatePending"); return; }
                }
                if (user.Clan != null && !string.IsNullOrEmpty(user.Clan.Id)) { Error(response, "AlreadyInAlliance"); return; }
                int cost = Cost(user);
                if (quotedCost != cost) { Error(response, "PriceChanged"); return; }
                int coins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
                if (coins < cost) {
                    response.Echo(new Newtonsoft.Json.Linq.JObject {
                        { "Status", "Error" }, { "Code", "InsufficientCoin" },
                        { "CurrentCoin", coins }, { "CurrentCash", user.ClientFlexData["Resource"]["Cash"].asIntDef(0) }
                    });
                    return;
                }
                ProjectScore(user);
                var receipt = new Newtonsoft.Json.Linq.JObject { { "Id", id }, { "Fingerprint", fingerprint },
                    { "Cost", cost }, { "Before", coins }, { "State", "Reserving" }, { "CreatedUtc", DateTime.UtcNow.ToString("o") } };
                user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString = receipt.ToString(Newtonsoft.Json.Formatting.None);
                user.ClientFlexData["Resource"]["Coin"].asInt = coins - cost;
                receipt["State"] = "Debited";
                user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString = receipt.ToString(Newtonsoft.Json.Formatting.None);
            }
            var avatar = new FlexData(); avatar["HokmEmblemIndex"].asInt = emblem;
            var profile = new FlexData(); profile["Description"].asString = description;
            var created = await TetraEngine.Manager.ClanManager.Instance.CreateNewClan(core, name,
                (TetraEngine.Manager.DBManager.ClanType)visibility, avatar, profile, minimum);
            lock (Gate(user)) {
                var receipt = Newtonsoft.Json.Linq.JObject.Parse(user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString);
                if ((int)created.status == 0) {
                    receipt["State"] = "Created";
                    user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString = receipt.ToString(Newtonsoft.Json.Formatting.None);
                    response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Success" } });
                } else {
                    // Refund only a definite native rejection; an exception is ambiguous.
                    receipt["State"] = "Refunding";
                    user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString = receipt.ToString(Newtonsoft.Json.Formatting.None);
                    user.ClientFlexData["Resource"]["Coin"].asInt = checked(user.ClientFlexData["Resource"]["Coin"].asIntDef(0) + (int)receipt["Cost"]);
                    receipt["State"] = "Refunded";
                    user.ServerFlexData["ClanAccess"]["CreateReceipt"].asString = receipt.ToString(Newtonsoft.Json.Formatting.None);
                    Error(response, "CreateFailed");
                }
            }
        } catch { Error(response, "CreatePending"); }
    }
}
}