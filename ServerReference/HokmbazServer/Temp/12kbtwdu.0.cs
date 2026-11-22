using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>Avatar"
public class EntityCode
{
    private readonly Dictionary<string, int> AvatarPrices = new Dictionary<string, int>
    {
        { "Avatar01", 0 },
        { "Avatar02", 0 },
        { "Avatar03", 0 },
        { "Avatar04", 0 },
        { "Avatar05", 25 },
        { "Avatar06", 25 },
        { "Avatar07", 25 },
        { "Avatar08", 25 },
        { "Avatar09", 25 },
        { "Avatar10", 25 },
        { "Avatar11", 25 },
        { "Avatar12", 25 },
        { "Avatar13", 25 },
        { "Avatar14", 40 },
        { "Avatar15", 25 },
        { "Avatar16", 25 },
        { "Avatar17", 40 },
        { "Avatar18", 25 },
        { "Avatar19", 25 },
        { "Avatar20", 25 },
        { "Avatar21", 40 },
        { "Avatar22", 25 },
        { "Avatar23", 25 },
        { "Avatar24", 25 },
        { "Avatar25", 25 },
        { "Avatar26", 25 },
        { "Avatar27", 25 },
    };
    
    [RPC]
    public void InitializeDefaultAvatars(RPCResponse response, User user)
    {
        string ownedAvatars = user.ClientFlexData["Inventory"]["Owned"].asStringDef("");
        
        if (string.IsNullOrEmpty(ownedAvatars))
        {
            user.ClientFlexData["Inventory"]["Owned"].asString = "Avatar01,Avatar02,Avatar03,Avatar04";
            response.Echo("Success");
        }
        else
        {
            response.Echo("AlreadyInitialized");
        }
    }
    
    [RPC]
    public void BuyAvatar(RPCResponse response, User user, string avatarId)
    {
        if (!AvatarPrices.ContainsKey(avatarId))
        {
            response.Echo("Error: Invalid Avatar ID");
            return;
        }

        int price = AvatarPrices[avatarId];

        string ownedAvatars = user.ClientFlexData["Inventory"]["Owned"].asStringDef("");
        List<string> ownedList = ownedAvatars.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();

        if (ownedList.Contains(avatarId))
        {
            response.Echo("Error: Already owned");
            return;
        }

        int currentCash = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (currentCash < price)
        {
            response.Echo("Error: Insufficient cash"); 
            return;
        }

        DeductCashInternal(user, price, "Buy Avatar");

        if (string.IsNullOrEmpty(ownedAvatars))
            user.ClientFlexData["Inventory"]["Owned"].asString = avatarId;
        else
            user.ClientFlexData["Inventory"]["Owned"].asString += "," + avatarId;

        response.Echo("Success");
    }

    #region Internal Methods (Server Authoritative)

    public void DeductCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "cash_" + reason);

        int current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current < amount)
            throw new Exception("Insufficient cash");

        user.ClientFlexData["Resource"]["Cash"].asInt = current - amount;
    }

    public void AddCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;
        
        user.Analytics("source_resource", amount, "cash_" + reason);

        long current = user.ClientFlexData["Resource"]["Cash"].asInt;
        user.ClientFlexData["Resource"]["Cash"].asInt = (int)Math.Min(int.MaxValue, current + amount);
    }
    #endregion
}
}