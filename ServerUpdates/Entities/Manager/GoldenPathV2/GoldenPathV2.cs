public class EntityCode
{
    private const int LevelCount = 30;
    private static readonly DateTime SolarCutoverUtc = new DateTime(2026, 10, 22, 19, 30, 0, DateTimeKind.Utc);
    private static readonly string[] ChestTypes =
        { "Wooden", "Silver", "Golden", "Magical" };

    private static string GetSeasonId(DateTime nowUtc)
    {
        if (nowUtc < SolarCutoverUtc)
            return nowUtc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        var iranTime = nowUtc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "IR-{0:0000}-{1:00}",
            calendar.GetYear(iranTime), calendar.GetMonth(iranTime));
    }

    private static DateTime GetSeasonEndUtc(DateTime nowUtc)
    {
        if (nowUtc < SolarCutoverUtc)
        {
            var nextMonth = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
            return nextMonth < SolarCutoverUtc ? nextMonth : SolarCutoverUtc;
        }

        var iranTime = nowUtc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        var start = calendar.ToDateTime(calendar.GetYear(iranTime), calendar.GetMonth(iranTime), 1, 0, 0, 0, 0);
        return calendar.AddMonths(start, 1).AddMinutes(-270);
    }

    private static void ResetSeasonIfNeeded(User user, string season)
    {
        var progress = user.ClientFlexData["GoldenPath"];
        if (progress["SeasonId"].asStringDef("") == season)
            return;

        progress["HandsWon"].asInt = 0;
        user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 0;
        progress["ClaimedFree"].asString = ",";
        progress["ClaimedPremium"].asString = ",";
        progress["SeasonId"].asString = season;
    }

    private static JObject ReadReward(JObject reward)
    {
        if (reward == null || reward["Kind"] == null || reward["Kind"].Type != JTokenType.String)
            throw new InvalidOperationException("InvalidReward");

        string kind = (string)reward["Kind"];
        if (kind == "Chest")
        {
            string chestType = (string)reward["ChestType"];
            if (reward["Amount"] != null || Array.IndexOf(ChestTypes, chestType) < 0)
                throw new InvalidOperationException("InvalidChestReward");
            return new JObject { { "Kind", kind }, { "ChestType", chestType } };
        }

        var amount = reward["Amount"];
        if ((kind != "Coin" && kind != "Cash") || reward["ChestType"] != null ||
            amount == null || amount.Type != JTokenType.Integer || (long)amount < 1 || (long)amount > int.MaxValue)
            throw new InvalidOperationException("InvalidCurrencyReward");

        return new JObject { { "Kind", kind }, { "Amount", (int)amount } };
    }

    private static JArray ReadConfiguredRewards(User user, string season)
    {
        var entity = user.GetEntity("GoldenPathV2", "Manager");
        if (entity == null || !entity.HasProperty("RewardsJson"))
            return null;

        string json = entity["RewardsJson"].AsString;
        string legacyStart = entity.HasProperty("StartSeasonId") ? entity["StartSeasonId"].AsString : null;
        return ReadRewards(json, season, legacyStart);
    }

    private static JArray ReadRewards(string json, string season, string legacyStart)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(json));
        using (reader)
        {
            reader.DateParseHandling = Newtonsoft.Json.DateParseHandling.None;
            var config = JToken.Load(reader, new Newtonsoft.Json.Linq.JsonLoadSettings
            {
                DuplicatePropertyNameHandling = Newtonsoft.Json.Linq.DuplicatePropertyNameHandling.Error
            });
            if (reader.Read())
                throw new InvalidOperationException("InvalidRewards");

            var rewards = config as JArray;
            var legacySeasons = config as JObject;
            if (legacySeasons != null)
            {
                // Preserve the existing rollout until an installed season-keyed table is migrated.
                if (string.IsNullOrWhiteSpace(legacyStart))
                    return null;
                if (!System.Text.RegularExpressions.Regex.IsMatch(legacyStart, @"\AIR-[0-9]{4}-(0[1-9]|1[0-2])\z"))
                    throw new InvalidOperationException("InvalidStartSeason");
                if (!season.StartsWith("IR-", StringComparison.Ordinal) || string.CompareOrdinal(season, legacyStart) < 0)
                    return null;
                rewards = legacySeasons[season] as JArray;
            }

            if (rewards == null || rewards.Count != LevelCount)
                throw new InvalidOperationException("InvalidRewardCount");

            var validated = new JArray();
            foreach (var entry in rewards)
            {
                var tier = entry as JObject;
                validated.Add(new JObject
                {
                    { "Free", ReadReward(tier == null ? null : tier["Free"] as JObject) },
                    { "Premium", ReadReward(tier == null ? null : tier["Premium"] as JObject) }
                });
            }
            return validated;
        }
    }

    private static string Revision(JArray rewards)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            string json = rewards.ToString(Newtonsoft.Json.Formatting.None);
            return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(json)));
        }
    }

    private static void Error(RPCResponse response, string code)
    {
        response.Echo(new JObject { { "Status", "Error" }, { "Code", code } });
    }

    [RPC]
    public void GetRewards(RPCResponse response, User user)
    {
        string season = GetSeasonId(DateTime.UtcNow);
        try
        {
            var rewards = ReadConfiguredRewards(user, season);
            if (rewards == null)
            {
                response.Echo(new JObject { { "Status", "Legacy" }, { "SeasonId", season } });
                return;
            }

            if (GetSeasonId(DateTime.UtcNow) != season)
            {
                Error(response, "RewardsChanged");
                return;
            }
            ResetSeasonIfNeeded(user, season);
            response.Echo(new JObject
            {
                { "Status", "Success" }, { "SeasonId", season },
                { "Revision", Revision(rewards) }, { "Rewards", rewards }
            });
        }
        catch (Exception error)
        {
            Debug.Log("GoldenPathV2 invalid configuration for " + season + ": " + error.Message);
            Error(response, "RewardsUnavailable");
        }
    }

    [RPC]
    public void ClaimReward(RPCResponse response, User user, FlexData request)
    {
        DateTime nowUtc = DateTime.UtcNow;
        string season = GetSeasonId(nowUtc);
        int level = request["Level"].asIntDef(0);
        bool premium = request["IsPremium"].asBool;
        if (level < 1 || level > LevelCount || user.Version <= 1.35)
        {
            Error(response, "InvalidLevel");
            return;
        }

        if (request["SeasonId"].asStringDef("") != season)
        {
            Error(response, "RewardsChanged");
            return;
        }

        try
        {
            var rewards = ReadConfiguredRewards(user, season);
            if (rewards == null || request["Revision"].asStringDef("") != Revision(rewards))
            {
                Error(response, "RewardsChanged");
                return;
            }

            var inventory = user.GetEntity("GachaInventory", "Manager");
            if (inventory == null)
            {
                Error(response, "RewardsUnavailable");
                return;
            }

            var reward = (JObject)rewards[level - 1][premium ? "Premium" : "Free"];
            var receipt = inventory.Invoke("GrantGoldenPathV2Reward",
                new object[] { user, season, GetSeasonEndUtc(nowUtc), level, premium, reward }) as JObject;
            if (receipt == null)
                Error(response, "RewardsUnavailable");
            else
                response.Echo(receipt);
        }
        catch (Exception error)
        {
            Debug.Log("GoldenPathV2 claim failed: " + error.Message);
            Error(response, "RewardsUnavailable");
        }
    }
}