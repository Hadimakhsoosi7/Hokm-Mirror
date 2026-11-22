using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "Match:FriendlyMatch"
public class MatchCode
{
    private bool IsValidHandsCount(int hands)
    {
        return hands == 1 ||
               hands == 3 ||
               hands == 5 ||
               hands == 7;
    }

    public bool CanEnterToLobby(
        User user,
        RuntimeMatchData data,
        Lobby lobby)
    {
        if (lobby.Members.Count >= 4)
            return false;

        return true;
    }

    public void OnUserExitLobby(
        User user,
        RuntimeMatchData data,
        Lobby lobby)
    {
    }

    public void OnUserEnterLobby(
        User user,
        RuntimeMatchData data,
        Lobby lobby)
    {
        /*
         * تنظیم تعداد دست برای بازیکن جدید.
         * Match به EntityCode وابسته نیست؛
         * مقدار فعلی از بازیکن موجود در خود Lobby گرفته می‌شود.
         */

        int selectedHands =
            data.InputFlexData["HandsCount"].asIntDef(5);

        var existingMember = lobby.Members.FirstOrDefault(m =>
            m.User != null &&
            user != null &&
            m.User.UniqueId != user.UniqueId);

        if (existingMember != null)
        {
            selectedHands =
                existingMember.MatchData.InputFlexData["HandsCount"]
                    .asIntDef(5);
        }

        if (!IsValidHandsCount(selectedHands))
        {
            selectedHands = 5;
        }

        data.InputFlexData["HandsCount"].asInt = selectedHands;
        data.InputFlexData["WinsNeeded"].asInt = selectedHands;

        /*
         * تعیین صندلی بازیکن
         */

        if (data.InputFlexData["Seat"].asInt == -1)
        {
            List<int> occupiedSeats = new List<int>();

            foreach (var member in lobby.Members)
            {
                if (member.User != null &&
                    user != null &&
                    member.User.UniqueId != user.UniqueId)
                {
                    int seat =
                        member.MatchData.InputFlexData["Seat"]
                            .asIntDef(lobby.Members.IndexOf(member));

                    occupiedSeats.Add(seat);
                }
            }

            int assignedSeat = 0;

            for (int i = 0; i <= 3; i++)
            {
                if (!occupiedSeats.Contains(i))
                {
                    assignedSeat = i;
                    break;
                }
            }

            data.InputFlexData["Seat"].asInt = assignedSeat;
        }
    }

    public double GetUserMMR(
        User user,
        FlexData matchInput,
        Lobby lobby)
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
    {
    }

    public void OnUserStartMatching(
        User user,
        RuntimeMatchData matchData)
    {
        string roomCode =
            matchData.InputFlexData["RoomCode"].asString;

        int selectedHands =
            matchData.InputFlexData["HandsCount"].asIntDef(5);

        if (!IsValidHandsCount(selectedHands))
        {
            selectedHands = 5;
        }

        matchData.InputFlexData["HandsCount"].asInt = selectedHands;
        matchData.InputFlexData["WinsNeeded"].asInt = selectedHands;
        matchData.InputFlexData["Seat"].asInt = -1;

        matchData.MatchType =
            TMatchType.BotAndPlayer;

        matchData.EnoughMMRDiff = 1000;
        matchData.MMRBlendTime = 0;
        matchData.MMR = 0;

        matchData.Key =
            "FriendlyRoom_" + roomCode;

        matchData.ThresholdTimeout = 3600;

        user.SetBotSample(
            "MainMatch",
            matchData.MMR,
            matchData.InputFlexData);
    }

    public void OnPreGetBots(Lobby lobby)
    {
        lobby.BotSampleName = "MainMatch";
    }

    public void OnTimeOutMatchMaking(
        User user,
        RuntimeMatchData matchData)
    {
    }

    public void OnSessionStart(GameSession session)
    {
        session.ClientFlexData["Scenario"]["id"].asInt = 1;
        session.ClientFlexData["MatchInfo"]["ChatRoomId"].asString = session.Id.ToString();
    }

    public void UpdateUserMatchInterval(
        User user,
        RuntimeMatchData matchData,
        float elapsedTime)
    {
    }

    public void OnGiveupMember(
        GameSession session,
        SessionMember member)
    {
    }

    public void OnEnterMember(
        GameSession session,
        SessionMember member)
    {
    }

    public void OnExitMember(
        GameSession session,
        SessionMember member)
    {
    }

    public void OnFinishedGame(GameSession session)
    {
    }

    public void OnSessionTimeout(GameSession session)
    {
    }

    public TVPublish PublishToTV(GameSession session)
    {
        var result = new TVPublish
        {
            TvTag = "T1",
            SaveFlag = true
        };

        return result;
    }

    public void OnLobbyMessage(
        Lobby lobby,
        User fromUser,
        string message)
    {
        try
        {
            bool isHost =
                fromUser.ClientFlexData["FriendlyRoom"]["IsHost"]
                    .asBoolDef(false);

            if (!isHost)
            {
                return;
            }

            if (message.StartsWith("START_GAME"))
            {
                lobby.PlayersCapacity -= 4;
            }
            else if (message.StartsWith("PLAY_WITH_BOT"))
            {
                lobby.PlayersCapacity -= 4;

                foreach (var member in lobby.Members)
                {
                    member.MatchData.MatchType =
                        TMatchType.BotAndPlayer;

                    member.MatchData.ThresholdTimeout = 1;
                }
            }
            else if (message.StartsWith("SYNC_HANDS_"))
            {
                string handsText =
                    message.Substring("SYNC_HANDS_".Length);

                int hands;

                if (!int.TryParse(handsText, out hands) ||
                    !IsValidHandsCount(hands))
                {
                    return;
                }

                foreach (var member in lobby.Members)
                {
                    member.MatchData.InputFlexData["HandsCount"]
                        .asInt = hands;

                    member.MatchData.InputFlexData["WinsNeeded"]
                        .asInt = hands;
                }
            }
            else if (message.StartsWith("SWAP_PLAYERS_"))
            {
                int swapType;

                if (!int.TryParse(
                        message.Replace("SWAP_PLAYERS_", ""),
                        out swapType))
                {
                    return;
                }

                int targetSeatA = 1;
                int targetSeatB =
                    swapType == 1 ? 2 : 3;

                var playerA = lobby.Members.FirstOrDefault(member =>
                    member.MatchData.InputFlexData["Seat"]
                        .asIntDef(lobby.Members.IndexOf(member))
                    == targetSeatA);

                var playerB = lobby.Members.FirstOrDefault(member =>
                    member.MatchData.InputFlexData["Seat"]
                        .asIntDef(lobby.Members.IndexOf(member))
                    == targetSeatB);

                if (playerA != null)
                {
                    playerA.MatchData.InputFlexData["Seat"]
                        .asInt = targetSeatB;
                }

                if (playerB != null)
                {
                    playerB.MatchData.InputFlexData["Seat"]
                        .asInt = targetSeatA;
                }
            }
        }
        catch (Exception)
        {
            // مطابق رفتار قبلی، خطاهای پیام لابی بازی را متوقف نمی‌کنند.
        }
    }
}
}