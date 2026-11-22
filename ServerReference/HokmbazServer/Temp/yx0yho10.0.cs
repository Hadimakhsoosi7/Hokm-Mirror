using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>QuickChat"
public class EntityCode
{
    [RPC]
    public void BuyChatPack(RPCResponse response, User user, FlexData request)
    {
        string packId = request["PackId"].asString;

        bool isPremium = user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt == 1;

        if (isPremium)
        {
            try
            {
                DateTime expiryDate = DateTime.UtcNow.AddMonths(1);
                string expiryDateStr = expiryDate.ToString("O");

                string[] allPacks = { "GeneralMessages", "KalKalMessages", "FriendlyMessages", "HokmBazMessages", "Emojis", "Fromg", "Skeleton", "Banana", "Pepe", "MrBean", "Friends", "Zombie" };

                foreach (string pack in allPacks)
                {
                    user.ClientFlexData["Inventory"]["ChatPacks"][pack].asString = expiryDateStr;
                }

                var premiumResponse = new Newtonsoft.Json.Linq.JObject();
                premiumResponse["Status"] = "Success";
                premiumResponse["PackId"] = "AllPacks_Premium";
                premiumResponse["ExpiryDate"] = expiryDateStr;
                
                response.Echo(premiumResponse);
                return;
            }
            catch (Exception ex)
            {
                SendError(response, "Error unlocking premium chat packs: " + ex.Message);
                return;
            }
        }

        if (string.IsNullOrEmpty(packId))
        {
            SendError(response, "Invalid pack ID.");
            return;
        }

        string currentExpiryStr = user.ClientFlexData["Inventory"]["ChatPacks"][packId].asStringDef("");
        
        if (!string.IsNullOrEmpty(currentExpiryStr))
        {
            try
            {
                DateTime currentExpiry = DateTime.Parse(currentExpiryStr, null, System.Globalization.DateTimeStyles.RoundtripKind);
                
                if (currentExpiry > DateTime.UtcNow)
                {
                    SendError(response, "You already have an active subscription for this pack.");
                    return;
                }
            }
            catch
            {
            }
        }

        int costCoins = 0;
        int costCash = 0;

        switch (packId)
        {
            case "GeneralMessages":
            case "KalKalMessages":
            case "FriendlyMessages":
            case "HokmBazMessages":
                costCash = 5;
                break;
                
            case "Emojis":
            case "Fromg":
            case "Skeleton":
            case "Banana":
            case "Pepe":
            case "MrBean":
            case "Friends":
            case "Zombie":
                costCash = 10;
                break;
                
            default:
                SendError(response, "Requested pack not found in the store.");
                return;
        }

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (currentCoins < costCoins)
        {
            SendError(response, "Insufficient coins.");
            return;
        }

        if (currentCash < costCash)
        {
            SendError(response, "اسکناس نا کافی است، برای خرید به فروشگاه مراجعه کنید!");
            return;
        }

        try
        {
            if (costCoins > 0) DeductCoinInternal(user, costCoins, "Chat Pack_" + packId);
            if (costCash > 0) DeductCashInternal(user, costCash, "Chat Pack_" + packId);

            DateTime expiryDate = DateTime.UtcNow.AddMonths(1);
            string expiryDateStr = expiryDate.ToString("O"); 

            user.ClientFlexData["Inventory"]["ChatPacks"][packId].asString = expiryDateStr;

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["PackId"] = packId;
            successResponse["ExpiryDate"] = expiryDateStr;
            
            response.Echo(successResponse);
        }
        catch (Exception ex)
        {
            SendError(response, ex.Message);
        }
    }

    private void SendError(RPCResponse response, string message)
    {
        var errorResponse = new Newtonsoft.Json.Linq.JObject();
        errorResponse["Status"] = "Error";
        errorResponse["Message"] = message;
        response.Echo(errorResponse);
    }

    private void DeductCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;
        
        user.Analytics("drain_resource", amount, "coin_" + reason);
        
        int current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current < amount) throw new Exception("Insufficient coins");
        user.ClientFlexData["Resource"]["Coin"].asInt = current - amount;
    }

    private void DeductCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;
        
        user.Analytics("drain_resource", amount, "cash_" + reason);
        
        int current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current < amount) throw new Exception("Insufficient cash");
        user.ClientFlexData["Resource"]["Cash"].asInt = current - amount;
    }
}
}