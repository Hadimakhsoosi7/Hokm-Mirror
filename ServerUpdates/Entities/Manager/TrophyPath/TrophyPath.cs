public class EntityCode
{
    private const int Step = 40;
    private const int Goal = 200;

    private object Gate(User user)
    {
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private Newtonsoft.Json.Linq.JObject Rewards(User user)
    {
        return Newtonsoft.Json.Linq.JObject.Parse(user.GetEntity("TrophyPath", "Manager")["Rewards"].AsString);
    }

    private int NextClaimable(User user, Newtonsoft.Json.Linq.JObject claims, Newtonsoft.Json.Linq.JObject rewards)
    {
        var progress = user.ProfileFlexData["Progress"];
        int trophy = progress["Trophy"].asIntDef(0);
        if (trophy >= Goal || progress["MaxArenaUnlocked"].asIntDef(0) > 0)
            return 0;

        for (int milestone = Step; milestone <= trophy; milestone += Step)
        {
            string key = milestone.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if ((int?)rewards[key] > 0 && (bool?)claims[key] != true)
                return milestone;
        }
        return 0;
    }

    private Newtonsoft.Json.Linq.JObject Load(User user)
    {
        var data = user.ServerFlexData["TrophyPath"];
        string raw = data["Claims"].asStringDef("");
        var claims = raw == "" ? new Newtonsoft.Json.Linq.JObject() : Newtonsoft.Json.Linq.JObject.Parse(raw);
        string pending = data["Pending"].asStringDef("");
        if (pending == "") return claims;

        var receipt = Newtonsoft.Json.Linq.JObject.Parse(pending);
        string milestone = (string)receipt["Milestone"];
        if (claims[milestone] == null)
        {
            var coin = user.ClientFlexData["Resource"]["Coin"];
            int current = coin.asIntDef(0);
            int before = (int)receipt["Before"];
            int after = (int)receipt["After"];
            if (current != before && current != after)
                throw new System.InvalidOperationException("TrophyPathRecoveryConflict");
            if (current != after)
                user.ClientFlexData["Resource"]["Coin"].asInt = after;
            claims[milestone] = true;
            data["Claims"].asString = claims.ToString(Newtonsoft.Json.Formatting.None);
        }
        data["Pending"].asString = "";
        return claims;
    }

    [RPC]
    public void GetState(RPCResponse response, User user)
    {
        lock (Gate(user))
        {
            response.Echo(new Newtonsoft.Json.Linq.JObject
            {
                { "Claims", Load(user) },
                { "Rewards", Rewards(user) }
            });
        }
    }

    [RPC]
    public void Claim(RPCResponse response, User user, int trophy)
    {
        lock (Gate(user))
        {
            var claims = Load(user);
            var rewards = Rewards(user);
            if (trophy <= 0 || trophy != NextClaimable(user, claims, rewards))
            {
                response.Echo(new Newtonsoft.Json.Linq.JObject { { "Claims", claims }, { "Granted", 0 } });
                return;
            }

            string milestone = trophy.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int amount = (int)rewards[milestone];
            int before = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
            int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
            var pending = new Newtonsoft.Json.Linq.JObject { { "Milestone", milestone }, { "Before", before }, { "After", after } };
            user.ServerFlexData["TrophyPath"]["Pending"].asString = pending.ToString(Newtonsoft.Json.Formatting.None);
            claims = Load(user);
            int granted = after - before;
            response.Echo(new Newtonsoft.Json.Linq.JObject { { "Claims", claims }, { "Granted", granted } });
            if (granted > 0) user.Analytics("source_resource", granted, "coin_TrophyPath_" + milestone);
        }
    }
}
