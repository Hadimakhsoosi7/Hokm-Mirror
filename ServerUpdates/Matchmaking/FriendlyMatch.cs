public class MatchCode
{
    private static bool UsesTeamLobby(User user)
    {
        return user != null && user.Version >= 1.83;
    }

    private static bool SupportsVoice(User user)
    {
        return user != null && user.Version >= 1.84;
    }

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
        if (user == null || lobby.Members.Count >= 4) return false;
        var input = data.InputFlexData;
        return (bool)user.GetEntity("FriendlyMatch", "Manager").Invoke("CanJoin",
            new object[] { user, input["RoomCode"].asString, UsesTeamLobby(user) });
    }

    public void OnUserExitLobby(
        User user,
        RuntimeMatchData data,
        Lobby lobby)
    {
        var input = data.InputFlexData;
        if (UsesTeamLobby(user))
            user.GetEntity("FriendlyMatch", "Manager").Invoke("ExitFriendly",
                new object[] { user, input["RoomCode"].asString, input["SeatToken"].asString });
    }

    public void OnUserEnterLobby(
        User user,
        RuntimeMatchData data,
        Lobby lobby)
    {
        var input = data.InputFlexData;
        if (UsesTeamLobby(user))
        {
            // Reserve a fifth lobby slot to keep four humans in the lobby until Start.
            // Admission is still capped at four and the match has four one-member teams.
            lobby.PlayersCapacity = 5;
            string token = input["SeatToken"].asString;
            int seatIndex = (int)user.GetEntity("FriendlyMatch", "Manager").Invoke("EnterFriendly",
                new object[] { user, input["RoomCode"].asString, token });
            if (seatIndex < 0) throw new InvalidOperationException("Friendly room unavailable");
            input["Seat"].asInt = seatIndex;
            return;
        }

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
        foreach (var member in lobby.Members.ToList())
        {
            if (member.User == null) continue;
            var input = member.MatchData.InputFlexData;
            if (!UsesTeamLobby(member.User)) continue;
            member.User.GetEntity("FriendlyMatch", "Manager").Invoke("FinishFriendlyStart",
                new object[] { member.User, input["RoomCode"].asString, false });
            OnUserExitLobby(member.User, member.MatchData, lobby);
        }
    }

    public void OnUserStartMatching(
        User user,
        RuntimeMatchData matchData)
    {
        string roomCode =
            matchData.InputFlexData["RoomCode"].asString;

        // The server selects the protocol. Never trust a client-supplied feature flag.
        bool modern = UsesTeamLobby(user);
        matchData.InputFlexData["FriendlyV2"].asBool = modern;
        int defaultHands = modern ? 1 : 5;
        int selectedHands = matchData.InputFlexData["HandsCount"].asIntDef(defaultHands);

        if (!IsValidHandsCount(selectedHands))
        {
            selectedHands = defaultHands;
        }

        matchData.InputFlexData["HandsCount"].asInt = selectedHands;
        matchData.InputFlexData["WinsNeeded"].asInt = selectedHands;
        matchData.InputFlexData["Seat"].asInt = -1;

        matchData.MatchType =
            TMatchType.BotAndPlayer;

        matchData.EnoughMMRDiff = 1000;
        matchData.MMRBlendTime = 0;
        matchData.MMR = 0;

        matchData.InputFlexData["ModeName"].asString = "Friendly";
        matchData.InputFlexData["FriendlyVoiceRoom"].asString = "";
        if (modern)
            matchData.InputFlexData["SeatToken"].asString = Guid.NewGuid().ToString("N");
        matchData.Key = (modern ? "FriendlyV2_" : "FriendlyRoom_") + roomCode;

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
        if (session.Memebers == null) return;
        foreach (var seat in session.Memebers)
        {
            if (seat.Type.ToString() != "Player" || seat.User == null) continue;
            var input = seat.MatchMakeInputFlexData;
            if (!UsesTeamLobby(seat.User) || !input["FriendlyV2"].asBoolDef(false)) return;
            seat.User.GetEntity("FriendlyMatch", "Manager").Invoke("FinishFriendlyStart",
                new object[] { seat.User, input["RoomCode"].asString, true });
            break;
        }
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

    private void CloseFriendlyVoice(GameSession session)
    {
        if (session.Memebers == null) return;
        foreach (var seat in session.Memebers)
        {
            if (seat.Type.ToString() != "Player" || seat.User == null) continue;
            var input = seat.MatchMakeInputFlexData;
            string voice = input["FriendlyVoiceRoom"].asStringDef("");
            // A 1.83 player has no voice room even when the rest of the table does.
            if (string.IsNullOrEmpty(voice)) continue;
            seat.User.GetEntity("FriendlyMatch", "Manager").Invoke("FinishFriendlyVoice",
                new object[] { seat.User, input["RoomCode"].asString, voice });
            break;
        }
    }

    public void OnFinishedGame(GameSession session)
    {
        CloseFriendlyVoice(session);
    }

    public void OnSessionTimeout(GameSession session)
    {
        CloseFriendlyVoice(session);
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
            var sender = lobby.Members.FirstOrDefault(m => m.User != null && m.User.UniqueId == fromUser.UniqueId);
            if (sender == null || string.IsNullOrEmpty(message)) return;
            var input = sender.MatchData.InputFlexData;
            if (UsesTeamLobby(fromUser))
            {
                const string prefix = "START_ROOM_";
                int revision;
                if (!message.StartsWith(prefix) || !int.TryParse(message.Substring(prefix.Length), out revision)) return;
                var humans = lobby.Members.Where(m => m.User != null).ToList();
                var tokens = humans.Select(m => m.MatchData.InputFlexData["SeatToken"].asString)
                    .OrderBy(t => t, StringComparer.Ordinal);
                var state = fromUser.GetEntity("FriendlyMatch", "Manager").Invoke("BeginFriendly",
                    new object[] { fromUser, input["RoomCode"].asString, revision, string.Join(",", tokens) })
                    as Newtonsoft.Json.Linq.JObject;
                if (state == null) return;

                foreach (var member in humans)
                {
                    var data = member.MatchData;
                    var fields = data.InputFlexData;
                    fields["Seat"].asInt = (int)state[fields["SeatToken"].asString];
                    fields["WinsNeeded"].asInt = (int)state["hands"];
                    fields["HandsCount"].asInt = (int)state["hands"];
                    fields["FriendlyVoiceRoom"].asString =
                        SupportsVoice(member.User) ? (string)state["voiceRoom"] ?? "" : "";
                    // Updated clients show this player's palace. Older clients ignore the field.
                    fields["FriendlyHost"].asInt = member.User.UniqueId == fromUser.UniqueId ? 1 : 0;
                    data.MatchType = TMatchType.BotAndPlayer;
                    data.ThresholdTimeout = 1;
                }
                lobby.PlayersCapacity = 4;
                return;
            }

            bool isHost =
                fromUser.ClientFlexData["FriendlyRoom"]["IsHost"]
                    .asBoolDef(false);

            if (!isHost || fromUser.ClientFlexData["FriendlyRoom"]["ActiveCode"].asStringDef("") != input["RoomCode"].asString)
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
        catch (Exception error)
        {
            Debug.Log("Friendly lobby message failed: " + error.Message);
        }
    }
}
