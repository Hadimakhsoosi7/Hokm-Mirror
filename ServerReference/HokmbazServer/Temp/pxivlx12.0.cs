using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>ThrowableManager"
public class EntityCode
{
    private System.Collections.Generic.Dictionary<string, int[]> throwablePrices = new System.Collections.Generic.Dictionary<string, int[]>
    {
        { "Tomato", new int[] { 150, 0 } },  
        { "Egg",    new int[] { 150, 0 } }, 
        { "Cola",    new int[] { 150, 0 } },
        { "Flower",    new int[] { 150, 0 } },
        { "Heart",  new int[] { 200, 0 } },
        { "Kiss",   new int[] { 200, 0 } },    
        { "Hammer",   new int[] { 150, 0 } }
    };

    [RPC]
    public void GetThrowablePrices(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string jsonPrices = Newtonsoft.Json.JsonConvert.SerializeObject(throwablePrices);
            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Prices"] = jsonPrices;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در دریافت قیمت آیتم‌ها: " + ex.Message);
        }
    }

    [RPC]
    public void ThrowItemRequest(RPCResponse response, User user, FlexData request)
    {
        string itemId = request["ItemId"].asStringDef("");
        int targetSeatIndex = request["TargetSeatIndex"].asIntDef(-1);

        if (!throwablePrices.ContainsKey(itemId))
        {
            SendError(response, "آیتم درخواستی نامعتبر است.");
            return;
        }

        int costCoins = throwablePrices[itemId][0];
        int costCash = throwablePrices[itemId][1];

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (costCoins > 0 && currentCoins < costCoins)
        {
            SendError(response, "سکه کافی برای پرتاب این آیتم ندارید!");
            return;
        }

        if (costCash > 0 && currentCash < costCash)
        {
            SendError(response, "اسکناس کافی برای پرتاب این آیتم ندارید!");
            return;
        }

        try
        {
            if (costCoins > 0) DeductCoinInternal(user, costCoins, "Throwable");
            if (costCash > 0) DeductCashInternal(user, costCash, "Throwable");
            
            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش پرتاب آیتم: " + ex.Message);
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