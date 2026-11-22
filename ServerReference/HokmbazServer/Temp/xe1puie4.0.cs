using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>Leaderboard"
public class EntityCode
{ 
    [RPC]
    public void CheckAndClaimBadges(RPCResponse response, User user, FlexData request)
    {
        try
        {
            System.Collections.Generic.List<string> prevDailies = GetPreviousDailyLeaderboardIds(7);
            System.Collections.Generic.List<string> prevWeeklies = GetPreviousWeeklyLeaderboardIds(3);
            System.Collections.Generic.List<string> prevMonthlies = GetPreviousMonthlyLeaderboardIds(2);

            CheckMultipleLeaderboards(user, prevDailies, "Daily", () =>
            {
                CheckMultipleLeaderboards(user, prevWeeklies, "Weekly", () =>
                {
                    CheckMultipleLeaderboards(user, prevMonthlies, "Monthly", () => GrantMonthlyPrizes(user, !request["PrizePanel"].asBoolDef(false), (monthlyPrizes) =>
                    {
                        try
                        {
                            var resultResponse = new Newtonsoft.Json.Linq.JObject();
                            resultResponse["Status"] = "Success";
                            resultResponse["MonthlyPrizes"] = monthlyPrizes;

                            if (user.ProfileFlexData["Badges"] != null)
                            {
                                resultResponse["Badges"] = user.ProfileFlexData["Badges"].ToJObject();
                            }
                            else
                            {
                                resultResponse["Badges"] = new Newtonsoft.Json.Linq.JObject();
                            }

                            response.Echo(resultResponse);
                        }
                        catch (System.Exception ex)
                        {
                            response.Echo("{\"Status\":\"Error\", \"Message\":\"JSON Error: " + ex.Message + "\"}");
                        }
                    }));
                });
            });
        }
        catch (System.Exception ex)
        {
            response.Echo("{\"Status\":\"Error\", \"Message\":\"Main Error: " + ex.Message + "\"}");
        }
    }


    private void CheckMultipleLeaderboards(User user, System.Collections.Generic.List<string> leaderboardIds, string typePrefix, System.Action onComplete)
    {
        if (leaderboardIds == null || leaderboardIds.Count == 0)
        {
            if (onComplete != null) onComplete();
            return;
        }

        string currentId = leaderboardIds[0];
        leaderboardIds.RemoveAt(0);

        CheckAndAwardBadge(user, currentId, typePrefix, () =>
        {
            CheckMultipleLeaderboards(user, leaderboardIds, typePrefix, onComplete);
        });
    }

    private void CheckAndAwardBadge(User user, string leaderboardId, string typePrefix, System.Action onComplete)
    {
        try
        {
            string claimKey = "BadgeClaimed_" + leaderboardId;

            if (user.ClientFlexData["Meta"] == null)
            {
                user.ClientFlexData["Meta"] = new FlexData();
            }

            if (user.ClientFlexData["Meta"][claimKey].asBoolDef(false))
            {
                if (onComplete != null) onComplete();
                return;
            }

            CustomLeaderboardManager.Get(leaderboardId, (CustomLeaderboard leaderboard) =>
            {
                try
                {
                    if (leaderboard == null)
                    {
                        user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Leaderboard is NULL: " + leaderboardId;
                        user.ClientFlexData["Meta"][claimKey].asBool = true;
                        if (onComplete != null) onComplete();
                        return;
                    }

                    leaderboard.TopList(3, (rows) =>
                    {
                        try
                        {
                            if (rows != null)
                            {
                                int rank = 1;
                                bool foundUser = false;
                                string logText = "Check " + leaderboardId + " | ";

                                foreach (var row in rows)
                                {
                                    if (row.entityId != null)
                                    {
                                        logText = logText + "R" + rank.ToString() + "=" + row.entityId.ToString() + " | ";
                                        
                                        if (row.entityId.ToString() == user.Id.ToString())
                                        {
                                            string badgeName = typePrefix + "_" + rank.ToString();

                                            if (user.ProfileFlexData["Badges"] == null)
                                            {
                                                user.ProfileFlexData["Badges"] = new FlexData();
                                            }

                                            int currentCount = user.ProfileFlexData["Badges"][badgeName].asIntDef(0);
                                            user.ProfileFlexData["Badges"][badgeName].asInt = currentCount + 1;
                                            
                                            logText = logText + "SUCCESS! Given: " + badgeName;
                                            foundUser = true;
                                            break;
                                        }
                                    }
                                    rank++;
                                }

                                if (foundUser == false)
                                {
                                    logText = logText + "FAILED! Not in Top3. MyID: " + user.Id.ToString();
                                }
                                
                                user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = logText;
                            }

                            user.ClientFlexData["Meta"][claimKey].asBool = true;
                            if (onComplete != null) onComplete();
                        }
                        catch (System.Exception ex)
                        {
                            user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err1: " + ex.Message;
                            if (onComplete != null) onComplete();
                        }
                    });
                }
                catch (System.Exception ex)
                {
                    user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err2: " + ex.Message;
                    if (onComplete != null) onComplete();
                }
            });
        }
        catch (System.Exception ex)
        {
            if (user != null && user.ClientFlexData != null && user.ClientFlexData["Meta"] != null)
            {
                user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err3: " + ex.Message;
            }
            if (onComplete != null) onComplete();
        }
    }

    
    private System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();
    
    private System.DateTime GetIranTime()
    {
        return System.DateTime.UtcNow.AddMinutes(270); 
    }
    
    
    

    private string GetDailyLeaderboardId()
    {
        return "daily_" + GetIranTime().ToString("yyyy-MM-dd");
    }

    private string GetPreviousDailyLeaderboardId()
    {
        return "daily_" + GetIranTime().AddDays(-1).ToString("yyyy-MM-dd");
    }

    private System.Collections.Generic.List<string> GetPreviousDailyLeaderboardIds(int daysToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime iranTime = GetIranTime();
        for (int i = 1; i <= daysToCheck; i++)
        {
            list.Add("daily_" + iranTime.AddDays(-i).ToString("yyyy-MM-dd"));
        }
        return list;
    }


    private string GetWeeklyLeaderboardId()
    {
        System.DateTime now         = GetIranTime();
        int diff                    = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfWeek = now.AddDays(-1 * diff).Date;

        return "weekly_" + startOfWeek.ToString("yyyy-MM-dd");
    }

    private string GetPreviousWeeklyLeaderboardId()
    {
        System.DateTime now = GetIranTime();
        int diff = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfThisWeek = now.AddDays(-1 * diff).Date;

        System.DateTime startOfLastWeek = startOfThisWeek.AddDays(-7);
        return "weekly_" + startOfLastWeek.ToString("yyyy-MM-dd");
    }

    private System.Collections.Generic.List<string> GetPreviousWeeklyLeaderboardIds(int weeksToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime now = GetIranTime();
        int diff = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfThisWeek = now.AddDays(-1 * diff).Date;

        for (int i = 1; i <= weeksToCheck; i++)
        {
            System.DateTime pastWeek = startOfThisWeek.AddDays(-7 * i);
            list.Add("weekly_" + pastWeek.ToString("yyyy-MM-dd"));
        }
        return list;
    }


    private string GetMonthlyLeaderboardId()
    {
        return GetMonthlyLeaderboardIdForDate(GetIranTime());
    }

    private string GetMonthlyLeaderboardIdForDate(System.DateTime date)
    {
        int year = pc.GetYear(date);
        int month = pc.GetMonth(date);
        string prefix = year > 1405 || (year == 1405 && month >= 7)
            ? "monthly_v6_"
            : "monthly_";
        return prefix + year.ToString("0000") + "-" + month.ToString("00");
    }

    private string GetPreviousMonthlyLeaderboardId()
    {
        System.DateTime now       = GetIranTime();
        System.DateTime lastMonth = pc.AddMonths(now, -1);
        return GetMonthlyLeaderboardIdForDate(lastMonth);
    }

    private System.Collections.Generic.List<string> GetPreviousMonthlyLeaderboardIds(int monthsToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime now = GetIranTime();
        for (int i = 1; i <= monthsToCheck; i++)
        {
            System.DateTime pastMonth = pc.AddMonths(now, -i);
            list.Add(GetMonthlyLeaderboardIdForDate(pastMonth));
        }
        return list;
    }
    
    
    

    [RPC]
    public void Global(RPCResponse response, User user, FlexData request)
    {
        // Market board has its own score and weekly namespace; existing boards are unchanged.
        string marketType = request["Type"].asString;
        if (marketType == "market_weekly" || marketType == "previous_market_weekly")
        {
            var market = user.GetEntity("BazaarLeadersService", "MarketLeaderboard");
            if (market == null) throw new System.InvalidOperationException("MarketLeaderboardMissing");
            market.Invoke("Global", new object[] { response, user, request });
            return;
        }

        string requestedType = request["Type"].asString;

        if (string.IsNullOrEmpty(requestedType))
        {
            requestedType = "monthly";
        }

        string targetId = GetMonthlyLeaderboardId();

        if (requestedType == "daily")
        {
            targetId = GetDailyLeaderboardId();
        }
        else if (requestedType == "previous_daily")
        {
            targetId = GetPreviousDailyLeaderboardId();
        }
        else if (requestedType == "weekly")
        {
            targetId = GetWeeklyLeaderboardId();
        }
        else if (requestedType == "previous_weekly")
        {
            targetId = GetPreviousWeeklyLeaderboardId();
        }
        else if (requestedType == "monthly")
        {
            targetId = GetMonthlyLeaderboardId();
        }
        else if (requestedType == "previous_monthly")
        {
            targetId = GetPreviousMonthlyLeaderboardId();
        }

        CustomLeaderboardManager.Get(targetId, (CustomLeaderboard leaderboard) =>
        {
            if (leaderboard == null)
            {
                var emptyResult = new Newtonsoft.Json.Linq.JObject();
                emptyResult["rows"] = new Newtonsoft.Json.Linq.JArray();
                response.Echo(emptyResult);
                return;
            }

            leaderboard.TopList(50, (rowsResult) =>
            {
                var result = new Newtonsoft.Json.Linq.JObject();
                var rowJArray = new Newtonsoft.Json.Linq.JArray();

                if (rowsResult != null)
                {
                    int rank = 1;

                    foreach (var lRow in rowsResult)
                    {
                        if (rank > 50)
                        {
                            break;
                        }

                        Newtonsoft.Json.Linq.JObject metaData = new Newtonsoft.Json.Linq.JObject();

                        if (!string.IsNullOrEmpty(lRow.metaData))
                        {
                            try
                            {
                                metaData = Newtonsoft.Json.Linq.JObject.Parse(lRow.metaData);
                            }
                            catch
                            {
                                metaData = new Newtonsoft.Json.Linq.JObject();
                            }
                        }

                        var profileData = metaData["ProfileFlexData"] ?? metaData["AvatarFlexData"];

                        long userXp = 0;
                        try
                        {
                            if (profileData != null && profileData.Type != Newtonsoft.Json.Linq.JTokenType.String)
                            {
                                if (profileData["Progress"] != null && profileData["Progress"]["XP"] != null)
                                {
                                    userXp = System.Convert.ToInt64(profileData["Progress"]["XP"]);
                                }
                                else if (profileData["Stats"] != null && profileData["Stats"]["XP"] != null)
                                {
                                    userXp = System.Convert.ToInt64(profileData["Stats"]["XP"]);
                                }
                            }
                            else if (metaData["xp"] != null)
                            {
                                userXp = System.Convert.ToInt64(metaData["xp"]);
                            }
                        }
                        catch { }

                        var rowObject = new Newtonsoft.Json.Linq.JObject();
                        var playerInfo = new Newtonsoft.Json.Linq.JObject();

                        playerInfo["AccountId"] = lRow.entityId;
                        playerInfo["UniqueId"] = metaData["UniqueId"] ?? metaData["uniqueId"] ?? "";
                        playerInfo["Nickname"] = metaData["Nickname"] ?? metaData["nickname"] ?? "Unknown";

                        if (profileData != null && profileData.Type != Newtonsoft.Json.Linq.JTokenType.String)
                        {
                            playerInfo["AvatarFlexData"] = profileData; 
                            playerInfo["ProfileFlexData"] = profileData; 
                        }
                        else
                        {
                            var fallbackProfile = new Newtonsoft.Json.Linq.JObject();
                            
                            var fallbackAvatarNode = new Newtonsoft.Json.Linq.JObject();
                            string stringAvatar = (metaData["avatar"] != null) ? metaData["avatar"].ToString() : "Avatar01";
                            fallbackAvatarNode["SelectedAvatar"] = stringAvatar;
                            fallbackProfile["Avatar"] = fallbackAvatarNode;
                            
                            var fallbackProgressNode = new Newtonsoft.Json.Linq.JObject();
                            fallbackProgressNode["XP"] = userXp;
                            fallbackProfile["Progress"] = fallbackProgressNode;
                            
                            playerInfo["AvatarFlexData"] = fallbackProfile;
                            playerInfo["ProfileFlexData"] = fallbackProfile;
                        }

                        if (metaData["Badges"] != null)
                        {
                            playerInfo["Badges"] = metaData["Badges"];
                        }
                        else
                        {
                            playerInfo["Badges"] = new Newtonsoft.Json.Linq.JObject();
                        }

                        rowObject["Rank"] = rank;
                        rowObject["Delta"] = lRow.deltaRank;
                        rowObject["Score"] = System.Convert.ToInt32(lRow.score);
                        rowObject["PlayerInfo"] = playerInfo;

                        rowJArray.Add(rowObject);
                        rank++;
                    }
                }

                result["rows"] = rowJArray;
                response.Echo(result);
            });
        });
    }

    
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

    // ===== Monthly leaderboard cash prizes =====
    // Paste inside EntityCode of Manager>Leaderboard. See README-fa.md.
    // The script compiler is C# 5, so keep this file free of newer syntax.

    // Aban 1405 is the first paid month. Ordinal comparison works on this zero-padded id.
    private const string FirstMonthlyPrizeBoard = "monthly_v6_1405-08";

    // Matches finished at the rollover may still write to the closed board for a moment.
    private const int MonthlyPrizeSettleMinutes = 15;

    // Index 0 is rank 1. The length of this array is also the number of paid ranks.
    private static readonly int[] MonthlyPrizeCash = { 900, 500, 300, 100, 100, 100, 100, 100, 100, 100 };

    // Account ids that must not be paid. They stay unclaimed, so removing an id later pays them.
    private static readonly string[] MonthlyPrizeExcludedAccountIds = { };

    private static readonly object MonthlyPrizeGate = new object();

    // Called by the congratulations panel's claim button. Pays every unclaimed prize.
    [RPC]
    public void CollectMonthlyPrizes(RPCResponse response, User user, FlexData request)
    {
        try
        {
            GrantMonthlyPrizes(user, true, (paid) =>
            {
                var result = new Newtonsoft.Json.Linq.JObject();
                result["Status"] = "Success";
                result["MonthlyPrizes"] = paid;
                response.Echo(result);
            });
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize collect: " + ex.Message);
            var error = new Newtonsoft.Json.Linq.JObject();
            error["Status"] = "Error";
            response.Echo(error);
        }
    }

    // payNow false only lists the prizes; nothing is paid or recorded for winners.
    private void GrantMonthlyPrizes(User user, bool payNow, System.Action<Newtonsoft.Json.Linq.JArray> onComplete)
    {
        var granted = new Newtonsoft.Json.Linq.JArray();
        System.Collections.Generic.List<string> boards;

        try
        {
            boards = GetUnclaimedMonthlyPrizeBoards(user);
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize boards: " + ex.Message);
            onComplete(granted);
            return;
        }

        ProcessNextMonthlyPrizeBoard(user, boards, payNow, granted, onComplete);
    }

    private System.Collections.Generic.List<string> GetUnclaimedMonthlyPrizeBoards(User user)
    {
        var boards = new System.Collections.Generic.List<string>();
        System.DateTime settledTime = GetIranTime().AddMinutes(-MonthlyPrizeSettleMinutes);

        // Prizes never expire: walk back through every closed month down to the first paid one.
        for (int i = 1; ; i++)
        {
            string boardId = GetMonthlyLeaderboardIdForDate(pc.AddMonths(settledTime, -i));

            if (string.CompareOrdinal(boardId, FirstMonthlyPrizeBoard) < 0)
                break;

            if (user.ServerFlexData["MonthlyPrize"][boardId].asStringDef("") == "")
                boards.Add(boardId);
        }

        return boards;
    }

    private void ProcessNextMonthlyPrizeBoard(
        User user,
        System.Collections.Generic.List<string> boards,
        bool payNow,
        Newtonsoft.Json.Linq.JArray granted,
        System.Action<Newtonsoft.Json.Linq.JArray> onComplete)
    {
        if (boards.Count == 0)
        {
            onComplete(granted);
            return;
        }

        string boardId = boards[0];
        boards.RemoveAt(0);

        int advanced = 0;
        System.Action next = () =>
        {
            if (System.Threading.Interlocked.Exchange(ref advanced, 1) == 0)
                ProcessNextMonthlyPrizeBoard(user, boards, payNow, granted, onComplete);
        };

        try
        {
            CustomLeaderboardManager.Get(boardId, (CustomLeaderboard leaderboard) =>
            {
                if (leaderboard == null)
                {
                    // Not marked as claimed: a temporary read failure must not lose the prize.
                    Debug.Log("MonthlyPrize: leaderboard unavailable: " + boardId);
                    next();
                    return;
                }

                try
                {
                    leaderboard.TopList(MonthlyPrizeCash.Length, (rows) =>
                    {
                        try
                        {
                            int rowCount = 0;
                            int myRank = 0;

                            if (rows != null)
                            {
                                foreach (var row in rows)
                                {
                                    rowCount++;
                                    if (rowCount > MonthlyPrizeCash.Length)
                                        break;

                                    if (row.entityId != null && row.entityId.ToString() == user.Id.ToString())
                                    {
                                        myRank = rowCount;
                                        break;
                                    }
                                }
                            }

                            ClaimMonthlyPrize(user, boardId, rowCount, myRank, payNow, granted);
                        }
                        catch (System.Exception ex)
                        {
                            Debug.Log("MonthlyPrize claim: " + boardId + " / " + ex.Message);
                        }

                        next();
                    });
                }
                catch (System.Exception ex)
                {
                    Debug.Log("MonthlyPrize read: " + boardId + " / " + ex.Message);
                    next();
                }
            });
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize get: " + boardId + " / " + ex.Message);
            next();
        }
    }

    private void ClaimMonthlyPrize(
        User user, string boardId, int rowCount, int myRank, bool payNow, Newtonsoft.Json.Linq.JArray granted)
    {
        // An empty result is treated as a failed read, so nothing is recorded.
        if (rowCount == 0)
            return;

        int cash = myRank >= 1 && myRank <= MonthlyPrizeCash.Length ? MonthlyPrizeCash[myRank - 1] : 0;

        if (cash > 0 && System.Array.IndexOf(MonthlyPrizeExcludedAccountIds, user.Id.ToString()) >= 0)
        {
            Debug.Log("MonthlyPrize excluded: " + boardId + " / " + user.Id + " / rank " + myRank);
            return;
        }

        if (!payNow && cash > 0)
        {
            AddMonthlyPrizeEntry(granted, boardId, myRank, cash);
            return;
        }

        lock (MonthlyPrizeGate)
        {
            if (user.ServerFlexData["MonthlyPrize"][boardId].asStringDef("") != "")
                return;

            // Persist the receipt before paying: a commit failure must never allow a second payment.
            string receipt = myRank + ":" + cash;
            user.ServerFlexData["MonthlyPrize"][boardId].asString = receipt;

            var diff = new FlexData();
            diff["MonthlyPrize"][boardId].asString = receipt;
            user.CommitServerFlexData(diff);

            if (cash > 0)
                AddMonthlyPrizeCash(user, cash, "Monthly Leaderboard Rank_" + myRank);
        }

        if (cash > 0)
        {
            Debug.Log("MonthlyPrize paid: " + boardId + " / " + user.Id + " / rank " + myRank + " / cash " + cash);
            AddMonthlyPrizeEntry(granted, boardId, myRank, cash);
        }
    }

    private void AddMonthlyPrizeEntry(Newtonsoft.Json.Linq.JArray list, string boardId, int rank, int cash)
    {
        var prize = new Newtonsoft.Json.Linq.JObject();
        prize["Board"] = boardId;
        prize["Rank"] = rank;
        prize["Cash"] = cash;
        list.Add(prize);
    }

    private void AddMonthlyPrizeCash(User user, int amount, string reason)
    {
        user.Analytics("source_resource", amount, "cash_" + reason);

        long current = user.ClientFlexData["Resource"]["Cash"].asInt;
        user.ClientFlexData["Resource"]["Cash"].asInt =
            current + amount > int.MaxValue ? int.MaxValue : (int)(current + amount);
    }
    // ===== End of monthly leaderboard cash prizes =====

}
}