using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>QuickChat"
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

        var cash = user.ClientFlexData["Resource"]["Cash"];
        int balance = cash.asIntDef(0);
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
            cash.asInt = balance - price;
            try
            {
                user.CommitServerFlexData(diff);
                paidPacks[packId].asString = expiry;
            }
            catch
            {
                cash.asInt = balance;
                throw;
            }
        }
        else
        {
            // Legacy purchases still follow the legacy price and renewal checks.
            cash.asInt = balance - price;
        }

        mirror[packId].asString = expiry;
        try { user.Analytics("drain_resource", price, "cash_Chat Pack_" + packId); }
        catch (Exception ex) { Debug.Log("QuickChat analytics: " + ex.Message); }
        return PurchaseResult(packId, expiry);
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
            return false;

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
}
}