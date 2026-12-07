public class MatchCode
{
    private int GetEntryCost(string modeName)
    {
        switch (modeName)
        {
            case "Table_1":
                return 100;
            case "Table_2":
                return 2500;

            case "Table_1_v2":
                return 100;   
            case "Table_2_v2":
                return 1000;  

            case "Table_3":
                return 2500;
            case "Table_4":
                return 20000;
            default:
                return 0;
        }
    }
        
    private void InternalAddCoin(User user, int amount, string reason)
    {
        if (amount <= 0) return;
        
        user.Analytics("source_resource", amount, "coin_" + reason);
        
        long current = user.ClientFlexData["Resource"]["Coin"].asInt;
        user.ClientFlexData["Resource"]["Coin"].asInt = (int)System.Math.Min(int.MaxValue, current + amount);
    }

    private bool InternalDeductCoin(User user, int amount, string reason)
    {
        if (amount <= 0) return true;
        int current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current < amount) return false;

        user.Analytics("drain_resource", amount, "coin_" + reason);

        user.ClientFlexData["Resource"]["Coin"].asInt = current - amount;
        return true;
    }
    
    public bool CanEnterToLobby(User user, RuntimeMatchData data, Lobby lobby)
    {
        string modeName = data.InputFlexData["ModeName"].asString;
        int cost = GetEntryCost(modeName);

        int userCoin = user.ClientFlexData["Resource"]["Coin"].asInt;
        
        if (userCoin < cost)
        {
            return false;
        }
        return true;
    }

    public void OnUserExitLobby(User user, RuntimeMatchData data, Lobby lobby)
    {
        string modeName = data.InputFlexData["ModeName"].asString;
        int cost = GetEntryCost(modeName);

        if (cost > 0)
        {
            InternalAddCoin(user, cost, "Refund Exit Lobby_" + modeName);
        }
    }

    public void OnUserEnterLobby(User user, RuntimeMatchData data, Lobby lobby)
    {
    }

    public double GetUserMMR(User user, FlexData matchInput, Lobby lobby)
    {
        return 0;
    }

    public BotQuery GetBotQuery(Lobby lobby)
    {
        var query = new BotQuery
        {
            minMMR = lobby.AvgMMR - 10000,
            maxMMR = lobby.AvgMMR + 10000
        };
        return query;
    }

    public void OnMatchFailed(Lobby lobby)
    { }

    public void OnUserStartMatching(User user, RuntimeMatchData matchData)
    {
        string modeName = matchData.InputFlexData["ModeName"].asString;
        int cost = GetEntryCost(modeName);
        InternalDeductCoin(user, cost, "Match Entry_" + modeName);
        
        if (user.BuildName == "bazaa" && user.Version > 1.73)
        {
            matchData.MatchType = TMatchType.OnlyBot;
        }
        else
        {
            matchData.MatchType = TMatchType.BotAndPlayer;
        }
        matchData.EnoughMMRDiff    = 1000;
        matchData.ThresholdTimeout = 13;
        matchData.MMRBlendTime     = 13;
        matchData.MMR              = 0;
        matchData.Key              = "match_table_2_v2"; // کلید مخصوص میز 1 و 2
        
        user.SetBotSample("MainMatch", matchData.MMR, matchData.InputFlexData);
    }
    
    public void OnPreGetBots(Lobby lobby)
    {
        lobby.BotSampleName = "MainMatch";
    }

    public void OnTimeOutMatchMaking(User user, RuntimeMatchData matchData)
    {
        string modeName = matchData.InputFlexData["ModeName"].asString;
        int cost = GetEntryCost(modeName);

        if (cost > 0)
        {
            InternalAddCoin(user, cost, "Refund Timeout_" + modeName);
        }
    }

    public void OnSessionStart(GameSession session)
    {
        session.ClientFlexData["Scenario"]["id"].asInt = 1;
        session.ClientFlexData["MatchInfo"]["ChatRoomId"].asString = session.Id.ToString();
        if (session.Memebers == null) return;
        foreach (var seat in session.Memebers)
        {
            if (seat.Type.ToString() != "Player" || seat.User == null) continue;
            try
            {
                seat.User.GetEntity("MatchSettlement", "Manager").Invoke("Begin",
                    new object[] { seat.User, session, seat });
            }
            catch (Exception error)
            {
                Debug.Log("Settlement Begin " + session.Id + ": " + error.Message);
            }
        }
    }

    public void UpdateUserMatchInterval(User user, RuntimeMatchData matchData, float elapsedTime)
    { }

    public void OnGiveupMember(GameSession session, SessionMember member)
    {
        if (session.Memebers == null) return;
        foreach (var seat in session.Memebers)
        {
            if (seat.Type.ToString() != "Player" || seat.User == null) continue;
            if (seat.PlayerId != member.PlayerId) continue;
            try
            {
                seat.User.GetEntity("MatchSettlement", "Manager").Invoke("GiveUp",
                    new object[] { seat.User, session, seat });
            }
            catch (Exception error)
            {
                Debug.Log("Settlement GiveUp " + session.Id + ": " + error.Message);
            }
        }
    }

    public void OnEnterMember(GameSession session, SessionMember member)
    { }

    public void OnExitMember(GameSession session, SessionMember member)
    { }

    public void OnFinishedGame(GameSession session)
    {
        if (session.Memebers == null) return;
        foreach (var seat in session.Memebers)
        {
            if (seat.Type.ToString() != "Player" || seat.User == null) continue;
            try
            {
                seat.User.GetEntity("MatchSettlement", "Manager").Invoke("Finish",
                    new object[] { seat.User, session, seat });
            }
            catch (Exception error)
            {
                Debug.Log("Settlement Finish " + session.Id + ": " + error.Message);
            }
        }
    }

    public void OnSessionTimeout(GameSession session)
    { }

    public TVPublish PublishToTV(GameSession session)
    {
        var result = new TVPublish
        {
            TvTag = "T1",
            SaveFlag = true
        };
        return result;
    }
}