using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>FriendlyMatch"
public class EntityCode
{
    private const int DefaultHandsCount = 5;

    public static Dictionary<string, DateTime> ActiveRooms =
        new Dictionary<string, DateTime>();

    public static Dictionary<string, string> RoomHosts =
        new Dictionary<string, string>();

    public static Dictionary<string, int> RoomHands =
        new Dictionary<string, int>();

    private static bool IsValidHandsCount(int handsCount)
    {
        return handsCount == 1 ||
               handsCount == 3 ||
               handsCount == 5 ||
               handsCount == 7;
    }

    private static int NormalizeHandsCount(int handsCount)
    {
        if (IsValidHandsCount(handsCount))
        {
            return handsCount;
        }

        return DefaultHandsCount;
    }

    [RPC]
    public void GenerateRoomCode(
        RPCResponse response,
        User user,
        int handsCount)
    {
        var result = new FlexData();

        if (user == null)
        {
            result["success"].asBool = false;
            result["error"].asString = "InvalidUser";
            response.Echo(result);
            return;
        }

        bool isPremium =
            user.ProfileFlexData["GoldenPath"]["IsPremium"]
                .asIntDef(0) > 0;

        int freeRoomsCreated =
            user.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"]
                .asIntDef(0);

        if (!isPremium && freeRoomsCreated >= 5)
        {
            result["success"].asBool = false;
            result["error"].asString = "PremiumRequired";
            response.Echo(result);
            return;
        }

        var expiredCodes = ActiveRooms
            .Where(x =>
                (DateTime.UtcNow - x.Value).TotalHours >= 1)
            .Select(x => x.Key)
            .ToList();

        foreach (var code in expiredCodes)
        {
            ActiveRooms.Remove(code);
            RoomHosts.Remove(code);
            RoomHands.Remove(code);
        }

        string newCode = "";
        System.Random random = new System.Random();
        int attempts = 0;

        do
        {
            newCode = random.Next(1000, 9999).ToString();
            attempts++;

            if (attempts > 1000)
            {
                result["success"].asBool = false;
                result["error"].asString =
                    "RoomCodeGenerationFailed";

                response.Echo(result);
                return;
            }
        }
        while (ActiveRooms.ContainsKey(newCode));

        int normalizedHands =
            NormalizeHandsCount(handsCount);

        ActiveRooms[newCode] = DateTime.UtcNow;
        RoomHosts[newCode] = user.UniqueId;
        RoomHands[newCode] = normalizedHands;

        user.ClientFlexData["FriendlyRoom"]["ActiveCode"]
            .asString = newCode;

        user.ClientFlexData["FriendlyRoom"]["IsHost"]
            .asBool = true;

        if (!isPremium)
        {
            freeRoomsCreated++;

            user.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"]
                .asInt = freeRoomsCreated;
        }

        result["success"].asBool = true;
        result["roomCode"].asString = newCode;
        result["handsCount"].asInt = normalizedHands;
        result["freeRoomsLeft"].asInt =
            isPremium ? 999 : 5 - freeRoomsCreated;

        response.Echo(result);
    }

    [RPC]
    public void DestroyRoom(
        RPCResponse response,
        User user,
        string roomCode)
    {
        var result = new FlexData();

        string hostId = "";
        bool hasHost = false;

        if (!string.IsNullOrEmpty(roomCode))
        {
            hasHost =
                RoomHosts.TryGetValue(roomCode, out hostId);
        }

        bool isRoomHost =
            user != null &&
            hasHost &&
            hostId == user.UniqueId;

        if (isRoomHost)
        {
            ActiveRooms.Remove(roomCode);
            RoomHosts.Remove(roomCode);
            RoomHands.Remove(roomCode);

            result["success"].asBool = true;
        }
        else
        {
            result["success"].asBool = false;
        }

        if (user != null)
        {
            user.ClientFlexData["FriendlyRoom"]["ActiveCode"]
                .asString = "";

            user.ClientFlexData["FriendlyRoom"]["IsHost"]
                .asBool = false;
        }

        response.Echo(result);
    }

    [RPC]
    public void SaveActiveRoomCode(
        RPCResponse response,
        User user,
        string roomCode,
        bool isHost)
    {
        var result = new FlexData();

        if (user == null)
        {
            result["success"].asBool = false;
            response.Echo(result);
            return;
        }

        if (roomCode == null)
        {
            roomCode = "";
        }

        user.ClientFlexData["FriendlyRoom"]["ActiveCode"]
            .asString = roomCode;

        user.ClientFlexData["FriendlyRoom"]["IsHost"]
            .asBool = isHost;

        result["success"].asBool = true;

        response.Echo(result);
    }

    [RPC]
    public void GetActiveRoomCode(
        RPCResponse response,
        User user)
    {
        var result = new FlexData();

        if (user == null)
        {
            result["success"].asBool = false;
            response.Echo(result);
            return;
        }

        result["success"].asBool = true;

        result["roomCode"].asString =
            user.ClientFlexData["FriendlyRoom"]["ActiveCode"]
                .asStringDef("");

        result["isHost"].asBool =
            user.ClientFlexData["FriendlyRoom"]["IsHost"]
                .asBoolDef(false);

        response.Echo(result);
    }

    [RPC]
    public void ClearActiveRoomCode(
        RPCResponse response,
        User user)
    {
        var result = new FlexData();

        if (user == null)
        {
            result["success"].asBool = false;
            response.Echo(result);
            return;
        }

        user.ClientFlexData["FriendlyRoom"]["ActiveCode"]
            .asString = "";

        user.ClientFlexData["FriendlyRoom"]["IsHost"]
            .asBool = false;

        result["success"].asBool = true;

        response.Echo(result);
    }

    [RPC]
    public void ValidateRoomCode(
        RPCResponse response,
        User user,
        string roomCode)
    {
        var result = new FlexData();

        if (roomCode == null)
        {
            roomCode = "";
        }

        roomCode = roomCode.Trim();

        if (string.IsNullOrEmpty(roomCode) ||
            !ActiveRooms.ContainsKey(roomCode))
        {
            result["success"].asBool = false;
            response.Echo(result);
            return;
        }

        int handsCount = DefaultHandsCount;
        int storedHands = DefaultHandsCount;

        bool hasStoredHands =
            RoomHands.TryGetValue(roomCode, out storedHands);

        if (hasStoredHands)
        {
            handsCount =
                NormalizeHandsCount(storedHands);

            RoomHands[roomCode] = handsCount;
        }

        result["success"].asBool = true;
        result["handsCount"].asInt = handsCount;

        response.Echo(result);
    }

    [RPC]
    public void UpdateRoomHands(
        RPCResponse response,
        User user,
        string roomCode,
        int newHandsCount)
    {
        var result = new FlexData();

        if (roomCode == null)
        {
            roomCode = "";
        }

        roomCode = roomCode.Trim();

        string hostId = "";
        bool hasHost = false;

        if (!string.IsNullOrEmpty(roomCode))
        {
            hasHost =
                RoomHosts.TryGetValue(roomCode, out hostId);
        }

        bool isValidHost =
            user != null &&
            hasHost &&
            hostId == user.UniqueId &&
            ActiveRooms.ContainsKey(roomCode);

        if (!isValidHost ||
            !IsValidHandsCount(newHandsCount))
        {
            result["success"].asBool = false;
            response.Echo(result);
            return;
        }

        RoomHands[roomCode] = newHandsCount;

        result["success"].asBool = true;
        result["handsCount"].asInt = newHandsCount;

        response.Echo(result);
    }
}
}