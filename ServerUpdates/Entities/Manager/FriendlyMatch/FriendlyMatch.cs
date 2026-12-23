public class EntityCode
{
    private sealed class Room
    {
        public string Host;
        public bool Modern;
        public int Hands;
        public string VoiceRoom = "";
        public DateTime Expires = DateTime.UtcNow.AddHours(1);
        public int Revision = 1;
        public string[] Tokens = new string[4];
        public string[] Users = new string[4];
        public DateTime StartUntil;
        public bool Starting { get { return StartUntil > DateTime.UtcNow; } }
        public bool Started;
    }

    private static readonly object Gate = new object();
    private static readonly Dictionary<string, Room> Rooms = new Dictionary<string, Room>();
    private static readonly System.Random Codes = new System.Random();

    private static bool ValidHands(int hands)
    {
        return hands == 1 || hands == 3 || hands == 5 || hands == 7;
    }

    private static bool UsesTeamLobby(User user)
    {
        return user != null && user.Version >= 1.83;
    }

    // 1.83 shares the lobby with newer builds but must never see or join its voice room.
    private static bool SupportsVoice(User user)
    {
        return user != null && user.Version >= 1.84;
    }

    private static Room Find(User user, string code)
    {
        Room room;
        if (string.IsNullOrEmpty(code) || !Rooms.TryGetValue(code, out room)) return null;
        if (user == null || room.Modern != UsesTeamLobby(user)) return null;
        if (room.Expires > DateTime.UtcNow) return room;
        Rooms.Remove(code);
        return null;
    }

    private static void Remember(User user, string code, bool host)
    {
        user.ClientFlexData["FriendlyRoom"]["ActiveCode"].asString = code;
        user.ClientFlexData["FriendlyRoom"]["IsHost"].asBool = host;
    }

    private static FlexData State(Room room, User user, string code, bool success)
    {
        var result = new FlexData();
        result["success"].asBool = success;
        if (room == null || user == null) return result;
        result["roomCode"].asString = code;
        result["handsCount"].asInt = room.Hands;
        result["isHost"].asBool = room.Host == user.UniqueId;
        result["revision"].asInt = room.Revision;
        result["starting"].asBool = room.Starting;
        result["started"].asBool = room.Started;
        result["full"].asBool = FreeSeat(room, user) < 0;
        if (room.Users.Contains(user.UniqueId))
        {
            if (SupportsVoice(user)) result["voiceRoom"].asString = room.VoiceRoom;
            for (int i = 0; i < 4; i++)
                result["seat" + i].asString = room.Tokens[i] ?? "";
            int hostSeat = Array.IndexOf(room.Users, room.Host);
            result["hostSeat"].asInt = hostSeat;
        }
        return result;
    }

    [RPC]
    public void GenerateRoomCode(RPCResponse response, User user, int handsCount)
    {
        Create(response, user, handsCount, false);
    }

    [RPC]
    public void CreateFriendlyRoom(RPCResponse response, User user)
    {
        Create(response, user, 1, true);
    }

    private void Create(RPCResponse response, User user, int handsCount, bool modern)
    {
        var result = new FlexData();
        result["success"].asBool = false;
        lock (Gate)
        {
            if (user == null) result["error"].asString = "InvalidUser";
            else if (modern != UsesTeamLobby(user)) result["error"].asString = "VersionMismatch";
            else
            {
                bool premium = user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) > 0;
                int used = user.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asIntDef(0);
                if (!premium && used >= 5) result["error"].asString = "PremiumRequired";
                else
                {
                    foreach (var key in Rooms.Where(x => x.Value.Expires <= DateTime.UtcNow).Select(x => x.Key).ToList())
                        Rooms.Remove(key);
                    string code = null;
                    for (int i = 0; i < 1000; i++)
                    {
                        string candidate = Codes.Next(1000, 10000).ToString();
                        if (!Rooms.ContainsKey(candidate)) { code = candidate; break; }
                    }
                    if (code == null) result["error"].asString = "RoomCodeGenerationFailed";
                    else
                    {
                        var room = new Room { Host = user.UniqueId, Modern = modern, Hands = ValidHands(handsCount) ? handsCount : (modern ? 1 : 5) };
                        Rooms.Add(code, room);
                        Remember(user, code, true);
                        if (!premium) user.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asInt = ++used;
                        result = State(room, user, code, true);
                        result["freeRoomsLeft"].asInt = premium ? 999 : 5 - used;
                    }
                }
            }
        }
        response.Echo(result);
    }

    [RPC]
    public void DestroyRoom(RPCResponse response, User user, string roomCode)
    {
        var result = new FlexData();
        lock (Gate)
        {
            var room = Find(user, roomCode);
            bool owner = user != null && room != null && user.UniqueId == room.Host;
            bool canClose = owner && !room.Starting && !room.Started;
            if (canClose) Rooms.Remove(roomCode);
            if (room != null && user != null && user.ClientFlexData["FriendlyRoom"]["ActiveCode"].asStringDef("") == roomCode)
                Remember(user, "", false);
            result["success"].asBool = canClose;
        }
        response.Echo(result);
    }

    [RPC]
    public void SaveActiveRoomCode(RPCResponse response, User user, string roomCode, bool isHost)
    {
        var result = new FlexData();
        lock (Gate)
        {
            var room = Find(user, roomCode);
            bool valid = user != null && room != null && !room.Modern && !room.Started;
            if (valid) Remember(user, roomCode, room.Host == user.UniqueId);
            result["success"].asBool = valid;
        }
        response.Echo(result);
    }

    [RPC]
    public void GetActiveRoomCode(RPCResponse response, User user)
    {
        var result = new FlexData();
        lock (Gate)
        {
            result["success"].asBool = user != null;
            if (user != null)
            {
                string code = user.ClientFlexData["FriendlyRoom"]["ActiveCode"].asStringDef("");
                var room = Find(user, code);
                bool valid = room != null && !room.Started;
                result["roomCode"].asString = valid ? code : "";
                result["isHost"].asBool = valid && room.Host == user.UniqueId;
            }
        }
        response.Echo(result);
    }

    [RPC]
    public void ClearActiveRoomCode(RPCResponse response, User user)
    {
        var result = new FlexData();
        lock (Gate) { if (user != null) Remember(user, "", false); }
        result["success"].asBool = user != null;
        response.Echo(result);
    }

    [RPC]
    public void ValidateRoomCode(RPCResponse response, User user, string roomCode)
    {
        FlexData result;
        lock (Gate)
        {
            var room = Find(user, (roomCode ?? "").Trim());
            result = State(room, user, roomCode, room != null && !room.Modern);
        }
        response.Echo(result);
    }

    [RPC]
    public void UpdateRoomHands(RPCResponse response, User user, string roomCode, int newHandsCount)
    {
        FlexData result;
        lock (Gate)
        {
            var room = Find(user, roomCode);
            bool ok = room != null && !room.Modern && user != null && room.Host == user.UniqueId && ValidHands(newHandsCount);
            if (ok) room.Hands = newHandsCount;
            result = State(room, user, roomCode, ok);
        }
        response.Echo(result);
    }

    [RPC]
    public void ReadFriendlyRoom(RPCResponse response, User user, string code)
    {
        FlexData result;
        lock (Gate)
        {
            var room = Find(user, code);
            result = State(room, user, code, room != null && room.Modern && user != null);
        }
        response.Echo(result);
    }

    [RPC]
    public void SetFriendlyVoice(RPCResponse response, User user, string code, int revision, bool enabled)
    {
        FlexData result;
        lock (Gate)
        {
            var room = Find(user, code);
            bool ok = SupportsVoice(user) && room != null && room.Modern && !room.Starting && !room.Started &&
                room.Host == user.UniqueId && room.Users.Contains(user.UniqueId) && revision == room.Revision;
            bool premiumRequired = ok && enabled && user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) <= 0;
            if (ok && !premiumRequired && enabled != (room.VoiceRoom.Length > 0))
            {
                room.VoiceRoom = enabled ? "friendly_" + code + "_" + Guid.NewGuid().ToString("N") : "";
                room.Revision++;
            }
            result = State(room, user, code, ok && !premiumRequired);
            if (premiumRequired) result["error"].asString = "PremiumRequired";
        }
        response.Echo(result);
    }

    public bool CanJoinFriendlyVoice(User user, string roomName)
    {
        const string prefix = "friendly_";
        if (!SupportsVoice(user) || string.IsNullOrEmpty(roomName) || !roomName.StartsWith(prefix, StringComparison.Ordinal) ||
            roomName.Length < prefix.Length + 4) return false;
        lock (Gate)
        {
            var room = Find(user, roomName.Substring(prefix.Length, 4));
            return room != null && room.Modern && room.VoiceRoom == roomName && room.Users.Contains(user.UniqueId);
        }
    }

    [RPC]
    public void EditFriendlyRoom(RPCResponse response, User user, string code, int revision, int hands, int a, int b)
    {
        FlexData result;
        lock (Gate)
        {
            var room = Find(user, code);
            bool swap = a >= 0 && a < 4 && b >= 0 && b < 4 && a != b;
            bool ok = room != null && room.Modern && !room.Starting && !room.Started &&
                user != null && room.Host == user.UniqueId && room.Users.Contains(user.UniqueId) &&
                revision == room.Revision && ValidHands(hands) && (swap || (a == -1 && b == -1));
            if (ok)
            {
                if (swap)
                {
                    foreach (var list in new[] { room.Users, room.Tokens })
                    {
                        string temp = list[a];
                        list[a] = list[b];
                        list[b] = temp;
                    }
                }
                room.Hands = hands;
                room.Revision++;
            }
            result = State(room, user, code, ok);
        }
        response.Echo(result);
    }

    // Called only by the matchmaking script. Seat tokens are scoped to one lobby entry.
    private static int FreeSeat(Room room, User user)
    {
        int existing = Array.IndexOf(room.Users, user.UniqueId);
        if (existing >= 0) return existing;
        // A chat invitation can reach a guest before the host's lobby entry arrives.
        int first = Array.IndexOf(room.Users, null);
        if (first < 0 || user.UniqueId == room.Host || room.Users.Contains(room.Host)) return first;
        return Array.IndexOf(room.Users, null, first + 1);
    }

    public bool CanJoin(User user, string code, bool modern)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            return user != null && room != null && room.Modern == modern && !room.Starting && !room.Started &&
                (!modern || FreeSeat(room, user) >= 0);
        }
    }

    public int EnterFriendly(User user, string code, string token)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            if (string.IsNullOrEmpty(token) || !CanJoin(user, code, true)) return -1;
            int seat = FreeSeat(room, user);
            if (seat < 0) return -1;
            room.Users[seat] = user.UniqueId;
            room.Tokens[seat] = token;
            room.Revision++;
            Remember(user, code, user.UniqueId == room.Host);
            return seat;
        }
    }

    public void ExitFriendly(User user, string code, string token)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            if (room == null || !room.Modern || room.Started || string.IsNullOrEmpty(token)) return;
            int seat = Array.IndexOf(room.Tokens, token);
            if (seat < 0 || room.Users[seat] != user.UniqueId) return;
            room.Tokens[seat] = room.Users[seat] = null;
            room.Revision++;
        }
    }

    public JObject BeginFriendly(User user, string code, int revision, string roster)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            if (room == null || !room.Modern || room.Started || room.Starting || room.Host != user.UniqueId ||
                !room.Users.Contains(user.UniqueId) || room.Revision != revision ||
                string.Join(",", room.Tokens.Where(t => t != null).OrderBy(t => t, StringComparer.Ordinal)) != roster)
                return null;

            room.StartUntil = DateTime.UtcNow.AddSeconds(25);
            var result = new JObject { { "hands", room.Hands }, { "voiceRoom", room.VoiceRoom } };
            for (int i = 0; i < 4; i++)
                if (room.Tokens[i] != null) result[room.Tokens[i]] = i;
            return result;
        }
    }

    public void FinishFriendlyVoice(User user, string code, string voiceRoom)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            if (room != null && room.Started && room.Users.Contains(user.UniqueId) &&
                !string.IsNullOrEmpty(voiceRoom) && room.VoiceRoom == voiceRoom)
                Rooms.Remove(code);
        }
    }

    public void FinishFriendlyStart(User user, string code, bool success)
    {
        lock (Gate)
        {
            var room = Find(user, code);
            if (room == null || room.Started || !room.Modern) return;
            room.StartUntil = DateTime.MinValue;
            room.Started = success;
            if (success) room.Expires = DateTime.UtcNow.AddMinutes(room.VoiceRoom.Length > 0 ? 120 : 2);
            else room.Revision++;
        }
    }
}
