using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>GoldenPath"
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

            long currentCash = user.ClientFlexData["Resource"]["Cash"].asInt;
            if (currentCash + cashPrize > int.MaxValue)
                user.ClientFlexData["Resource"]["Cash"].asInt = int.MaxValue;
            else
                user.ClientFlexData["Resource"]["Cash"].asInt = (int)(currentCash + cashPrize);
        }

        user.ClientFlexData["GoldenPath"][claimKey].asString = claimedList + levelMark;

        response.Echo("Success");
    }
}
}