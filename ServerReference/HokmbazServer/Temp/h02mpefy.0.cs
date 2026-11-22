using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:GameSetup>LiveKit"
public class EntityCode
{
    string apiKey = "APIEVS6iBUa797w";
    string apiSecret = "frJglx8dgKLyUrUW6pR8LTpoG7fVaeEOdisYCe5dBmAA";

    public static List<JObject> activeRooms = new List<JObject>();

    public string Example(User user)
    {
        return user.Nickname;
    }

    [RPC]
    public string GetToken(User user, string roomName)
    {
        var token = Livekit.GenerateToken(apiSecret, apiKey, roomName, user.Id, TimeSpan.FromHours(1));
        user.Analytics("VoiceChat", 1);
        return token;
    }

    [RPC]
    public string GetActiveRooms(User user)
    {
        lock (activeRooms) 
        {
            var lobbyRooms = activeRooms.Where(r => 
                r["RoomId"] != null && 
                !r["RoomId"].ToString().StartsWith("voice_match_")
            ).ToList();

            JArray roomsArray = new JArray(lobbyRooms);
            return roomsArray.ToString(Newtonsoft.Json.Formatting.None);
        }
    }

    [RPC]
    public string CreateVoiceRoom(User user)
    {
        bool isPremium = user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;
        bool isFreeEventActive = user.ClientFlexData["Events"]["FreeVoiceChat"].asIntDef(0) == 1;

        if (!isPremium && !isFreeEventActive)
        {
            throw new Exception("برای ساخت گفتگوی صوتی به اشتراک پریمیوم نیاز دارید!");
        }

        lock (activeRooms)
        {
            var existingRoom = activeRooms.Find(r => r["CreatorId"] != null && r["CreatorId"].ToString() == user.Id);

            if (existingRoom != null)
            {
                
                activeRooms.Remove(existingRoom);
            }

            string newRoomId = "Room_" + Guid.NewGuid().ToString().Substring(0, 6);
            string creatorName = user.ClientFlexData["Meta"]["Nickname"].asString;

            if (string.IsNullOrEmpty(creatorName))
            {
                creatorName = user.Nickname;
            }

            string avatarKey = user.ClientFlexData["Avatar"]["SelectedAvatar"].asString;
            if (string.IsNullOrEmpty(avatarKey))
            {
                avatarKey = "";
            }

            JObject newRoom = new JObject();
            newRoom["RoomId"] = newRoomId;
            newRoom["CreatorName"] = creatorName;
            newRoom["CreatorId"] = user.Id;
            newRoom["CreatorAvatarKey"] = avatarKey;
            newRoom["CurrentPlayers"] = 0;
            newRoom["MaxPlayers"] = 10;

            activeRooms.Add(newRoom);

            return newRoomId;
        }
    }
    
    [RPC]
    public bool CloseVoiceRoom(User user)
    {
        lock (activeRooms)
        {
            var roomToRemove = activeRooms.Find(r => r["CreatorId"] != null && r["CreatorId"].ToString() == user.Id);

            if (roomToRemove != null)
            {
                activeRooms.Remove(roomToRemove);
                return true;
            }
        }

        return false;
    }
    
    [RPC]
    public bool NukeAllRooms(User user)
    {
        lock (activeRooms)
        {
            activeRooms.Clear();
            return true;
        }
    }
    
    [RPC]
    public bool JoinVoiceRoom(User user, string roomId)
    {
        lock (activeRooms)
        {
            var room = activeRooms.Find(r => r["RoomId"].ToString() == roomId);
            
            if (room == null)
            {
                if (roomId.StartsWith("voice_match_"))
                {
                    JObject newRoom = new JObject();
                    newRoom["RoomId"] = roomId;
                    newRoom["CreatorName"] = "Match_Auto"; 
                    newRoom["CreatorId"] = "system";
                    newRoom["CreatorAvatarKey"] = "";
                    newRoom["CurrentPlayers"] = 0; 
                    newRoom["MaxPlayers"] = 4; 
                    
                    activeRooms.Add(newRoom);
                    room = newRoom; 
                }
                else
                {
                    throw new Exception("اتاق مورد نظر یافت نشد!");
                }
            }

            int current = (int)room["CurrentPlayers"];
            int max = (int)room["MaxPlayers"];
            if (current >= max)
                throw new Exception("ظرفیت اتاق تکمیل است!");

            room["CurrentPlayers"] = current + 1;
            return true;
        }
    }
    
    [RPC]
    public bool LeaveVoiceRoom(User user, string roomId)
    {
        lock (activeRooms)
        {
            var room = activeRooms.Find(r => r["RoomId"].ToString() == roomId);
            if (room == null) return false;

            int current = (int)room["CurrentPlayers"];
            if (current > 1)
            {
                room["CurrentPlayers"] = current - 1;
            }
            else
            {
                activeRooms.Remove(room);
            }
            return true;
        }
    }
    
    [RPC]
    public int GetRoomPlayerCount(User user, string roomId)
    {
        lock (activeRooms)
        {
            var room = activeRooms.Find(r => r["RoomId"].ToString() == roomId);
            if (room == null) return 0;
            return (int)room["CurrentPlayers"];
        }
    }
    
    
}
}