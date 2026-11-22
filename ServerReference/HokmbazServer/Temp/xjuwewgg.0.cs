using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>SkinShop"
public class EntityCode
{
    [RPC]
    public void BuySkin(RPCResponse response, User user, FlexData request)
    {
        string skinName = request["SkinName"].asString;

        if (string.IsNullOrEmpty(skinName))
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "نام ست کارت نامعتبر است.";
            response.Echo(errorResponse);
            return;
        }

        string ownedSkins = user.ClientFlexData["Inventory"]["OwnedSkins"].asStringDef("[Skin_01]");

        if (ownedSkins.Contains("[" + skinName + "]"))
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "شما قبلاً این ست کارت را خریداری کرده‌اید.";
            response.Echo(errorResponse);
            return;
        }

        int costCoins = 0;
        int costCash = 0;

        switch (skinName)
        {
            case "Skin_02": 
            costCoins = 10000;
                break;
            case "Skin_03": 
                costCash = 20;
                break;
            case "Skin_04": 
                costCoins = 0;
                costCash  = 20;
                break;
            case "Skin_05": 
                costCoins = 0;
                costCash  = 20;
                break;
            case "Skin_06": 
                costCoins = 0;
                costCash  = 20;
                break;
            default:
                var invalidResponse = new Newtonsoft.Json.Linq.JObject();
                invalidResponse["Status"] = "Error";
                invalidResponse["Message"] = "ست کارت مورد نظر در فروشگاه یافت نشد.";
                response.Echo(invalidResponse);
                return;
        }

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (currentCoins < costCoins)
        {
            var noCoinResponse = new Newtonsoft.Json.Linq.JObject();
            noCoinResponse["Status"] = "Error";
            noCoinResponse["Message"] = "سکه کافی نیست.";
            response.Echo(noCoinResponse);
            return;
        }

        if (currentCash < costCash)
        {
            var noCashResponse = new Newtonsoft.Json.Linq.JObject();
            noCashResponse["Status"] = "Error";
            noCashResponse["Message"] = "اسکناس کافی نیست.";
            response.Echo(noCashResponse);
            return;
        }

        try
        {
            if (costCoins > 0) DeductCoinInternal(user, costCoins, "Card Skin");
            if (costCash > 0) DeductCashInternal(user, costCash, "Card Skin");

            user.ClientFlexData["Inventory"]["OwnedSkins"].asString = ownedSkins + "[" + skinName + "]";
            user.ClientFlexData["Inventory"]["SelectedSkin"].asString = skinName;

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["SkinName"] = skinName;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            var exceptionResponse = new Newtonsoft.Json.Linq.JObject();
            exceptionResponse["Status"] = "Error";
            exceptionResponse["Message"] = ex.Message;
            response.Echo(exceptionResponse);
        }
    }

    [RPC]
    public void SelectSkin(RPCResponse response, User user, FlexData request)
    {
        string skinName = request["SkinName"].asString;

        if (string.IsNullOrEmpty(skinName))
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "نام ست کارت نامعتبر است.";
            response.Echo(errorResponse);
            return;
        }

        string ownedSkins = user.ClientFlexData["Inventory"]["OwnedSkins"].asStringDef("[Skin_01]");

        if (!ownedSkins.Contains("[" + skinName + "]"))
        {
            var errorResponse = new Newtonsoft.Json.Linq.JObject();
            errorResponse["Status"] = "Error";
            errorResponse["Message"] = "شما هنوز این ست کارت را نخریده‌اید.";
            response.Echo(errorResponse);
            return;
        }

        try
        {
            user.ClientFlexData["Inventory"]["SelectedSkin"].asString = skinName;

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["SkinName"] = skinName;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            var exceptionResponse = new Newtonsoft.Json.Linq.JObject();
            exceptionResponse["Status"] = "Error";
            exceptionResponse["Message"] = ex.Message;
            response.Echo(exceptionResponse);
        }
    }

    #region Internal Methods (Server Authoritative)

    private void DeductCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "coin_" + reason);

        int current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current < amount)
            throw new Exception("Insufficient coins");

        user.ClientFlexData["Resource"]["Coin"].asInt = current - amount;
    }

    private void DeductCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("drain_resource", amount, "cash_" + reason);

        int current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current < amount)
            throw new Exception("Insufficient cash");

        user.ClientFlexData["Resource"]["Cash"].asInt = current - amount;
    }

    #endregion
}
}