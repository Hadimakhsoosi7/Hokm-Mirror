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
