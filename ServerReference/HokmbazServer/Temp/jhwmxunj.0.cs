using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>DailyReward"
public class EntityCode
{
    private readonly int[] DayCoinRewards = { 200, 400, 600, 1000, 0, 2000, 3000 };
    private readonly int[] DayCashRewards = { 0, 0, 0, 0, 1, 0, 3 };

    [RPC]
    public void GetDailyRewardConfig(RPCResponse response, User user)
    {
        response.Echo(
            string.Join(",", DayCoinRewards) + "|" +
            string.Join(",", DayCashRewards)
        );
    }

    [RPC]
    public void ClaimDailyReward(RPCResponse response, User user)
    {
        var dailyData = user.ClientFlexData["DailyReward"];

        if (dailyData["Completed"].asInt == 1)
        {
            response.Echo("Error: All rewards claimed");
            return;
        }

        string todayStr = DateTime.UtcNow.ToString("yyyy-MM-dd");
        string lastClaim = dailyData["LastClaimDate"].asString;

        if (lastClaim == todayStr)
        {
            response.Echo("Error: Already claimed today");
            return;
        }

        int currentDay = dailyData["CurrentDay"].asIntDef(1);
        if (currentDay < 1 || currentDay > 7)
            currentDay = 1;

        int coinPrize = DayCoinRewards[currentDay - 1];
        int cashPrize = DayCashRewards[currentDay - 1];

        if (coinPrize > 0)
            AddCoinInternal(user, coinPrize, "Daily Reward Day_" + currentDay);

        if (cashPrize > 0)
            AddCashInternal(user, cashPrize, "Daily Reward Day_" + currentDay);

        dailyData["LastClaimDate"].asString = todayStr;

        if (currentDay >= 7)
            dailyData["Completed"].asInt = 1;
        else
            dailyData["CurrentDay"].asInt = currentDay + 1;

        response.Echo("Success");
    }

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
}
}