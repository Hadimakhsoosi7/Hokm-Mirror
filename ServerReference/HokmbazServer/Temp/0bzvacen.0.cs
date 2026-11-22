using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>MatchEconomy"
public class EntityCode
{
    private System.Collections.Generic.Dictionary<string, int[]> redealPrices = new System.Collections.Generic.Dictionary<string, int[]>
    {
        { "Table_1", new int[] { 50, 0 } },
        { "Table_2", new int[] { 0, 1 } },
        { "Table_3", new int[] { 0, 1 } },
        { "Table_4", new int[] { 0, 5 } },
        { "Table_1_v2", new int[] { 50, 0 } },
        { "Table_2_v2", new int[] { 0, 1 } },
        { "Friendly", new int[] { 100, 0 } },
        { "Default", new int[] { 0, 500 } }
    };

    [RPC]
    public void GetPrices(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string jsonPrices = Newtonsoft.Json.JsonConvert.SerializeObject(redealPrices);
            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Prices"] = jsonPrices;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در دریافت قیمت: " + ex.Message);
        }
    }

    [RPC]
    public void PayForReDeal(RPCResponse response, User user, FlexData request)
    {
        string modeName = request["ModeName"].asStringDef("Table_1");
        int currentRedealCount = request["CurrentRedealCount"].asIntDef(0);

        if (currentRedealCount >= 3)
        {
            SendError(response, "شما حداکثر ۳ بار مجاز به بر زدن مجدد در هر دست هستید.");
            return;
        }

        int costCoins = 0;
        int costCash = 0;

        if (redealPrices.ContainsKey(modeName))
        {
            costCoins = redealPrices[modeName][0]; 
            costCash  = redealPrices[modeName][1];  
        }
        else
        {
            costCoins = redealPrices["Default"][0];
            costCash = redealPrices["Default"][1];
        }

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (costCoins > 0 && currentCoins < costCoins)
        {
            SendError(response, "سکه کافی برای بر زدن مجدد ندارید!");
            return;
        }

        if (costCash > 0 && currentCash < costCash)
        {
            SendError(response, "اسکناس کافی برای بر زدن مجدد ندارید!");
            return;
        }

        try
        {
            if (costCoins > 0) DeductCoinInternal(user, costCoins, "ReDeal_" + modeName);
            if (costCash > 0) DeductCashInternal(user, costCash, "ReDeal_" + modeName);

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش: " + ex.Message);
        }
    }
    
    [RPC]
    public void PayForVoiceChat(RPCResponse response, User user, FlexData request)
    {
        int costCoins = 500;

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);

        if (currentCoins < costCoins)
        {
            SendError(response, "سکه کافی برای تمدید گفتگوی صوتی ندارید!");
            return;
        }

        try
        {
            DeductCoinInternal(user, costCoins, "VoiceChatExtension");

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Message"] = "پرداخت با موفقیت انجام شد";
            
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در تراکنش: " + ex.Message);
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