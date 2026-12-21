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
            response.Echo(Status(user, user.GetEntity("FreePrizes", "Manager")));
    }

    [RPC]
    public void ClaimFreePrize(RPCResponse response, User user, string key)
    {
        lock (CashHistoryGate(user))
        {
            var config = user.GetEntity("FreePrizes", "Manager");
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

    private object CashHistoryGate(User user)
    {
        // A bounded set of locks shared by all script assemblies in this process.
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

}
