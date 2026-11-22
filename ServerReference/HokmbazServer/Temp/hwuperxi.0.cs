using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>Booster"
public class EntityCode
{
    private System.Collections.Generic.Dictionary<string, float[]> boosterConfig = new System.Collections.Generic.Dictionary<string, float[]>
    {
        { "booster_bronze", new float[] { 8f, 1.5f, 7f } },
        { "booster_silver", new float[] { 15f, 1.5f, 13f } },
        { "booster_gold",   new float[] { 25f, 2.5f, 25f } }
    };

    [RPC]
    public void GetBoosterConfig(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string jsonConfig = Newtonsoft.Json.JsonConvert.SerializeObject(boosterConfig);
            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Config"] = jsonConfig;
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در دریافت اطلاعات بوستر: " + ex.Message);
        }
    }

    [RPC]
    public void BuyBoosterWithCash(RPCResponse response, User user, FlexData request)
    {
        string boosterId = request["BoosterId"].asStringDef("");
        System.DateTime now = System.DateTime.UtcNow;

        if (!boosterConfig.ContainsKey(boosterId))
        {
            SendError(response, "بوستر درخواستی نامعتبر است.");
            return;
        }

        if (boosterId == "booster_bronze")
        {
            System.DateTime lastBronze = user.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetimeDef(System.DateTime.MinValue);
            if ((now - lastBronze).TotalHours < 6)
            {
                SendError(response, "شما باید ۶ ساعت برای خرید مجدد این بوستر صبر کنید.");
                return;
            }
        }
        else if (boosterId == "booster_silver")
        {
            System.DateTime lastSilver = user.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetimeDef(System.DateTime.MinValue);
            if ((now - lastSilver).TotalHours < 12)
            {
                SendError(response, "شما باید ۱۲ ساعت برای خرید مجدد این بوستر صبر کنید.");
                return;
            }
        }
        else if (boosterId == "booster_gold")
        {
            System.DateTime lastGold = user.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetimeDef(System.DateTime.MinValue);
            if ((now - lastGold).TotalHours < 24)
            {
                SendError(response, "شما باید ۲۴ ساعت برای خرید مجدد این بوستر صبر کنید.");
                return;
            }
        }

        int costCash = (int)boosterConfig[boosterId][0];
        float multiplier = boosterConfig[boosterId][1];
        int durationHours = (int)boosterConfig[boosterId][2];

        int currentCash = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);

        if (currentCash < costCash)
        {
            SendError(response, "اسکناس کافی برای خرید این بوستر ندارید.");
            return;
        }

        try
        {
            DeductCashInternal(user, costCash, "Buy_" + boosterId);

            ApplyBooster(user, durationHours, multiplier, 0);

            if (boosterId == "booster_bronze")
            {
                user.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetime = now;
            }
            else if (boosterId == "booster_silver")
            {
                user.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetime = now;
            }
            else if (boosterId == "booster_gold")
            {
                user.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetime = now;
            }

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["Message"] = "بوستر با موفقیت فعال شد.";
            response.Echo(successResponse);
        }
        catch (System.Exception ex)
        {
            SendError(response, "خطا در پردازش خرید: " + ex.Message);
        }
    }

    private void ApplyBooster(User user, int durationHours, float multiplier, int cashGift)
    {
        if (cashGift > 0)
        {
            user.ClientFlexData["Resource"]["Cash"].asInt += cashGift;
        }

        System.DateTime now = System.DateTime.UtcNow;
        System.DateTime currentExpiry = user.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(now);

        System.DateTime baseTime = currentExpiry > now ? currentExpiry : now;
        System.DateTime newExpiry = baseTime.AddHours(durationHours);

        user.ClientFlexData["Booster"]["ExpiryTime"].asDatetime = newExpiry;
        
        float currentMultiplier = user.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1.0f);
        if (multiplier > currentMultiplier || currentExpiry <= now)
        {
            user.ClientFlexData["Booster"]["Multiplier"].asFloat = multiplier;
        }
    }

    private void SendError(RPCResponse response, string message)
    {
        var errorResponse = new Newtonsoft.Json.Linq.JObject();
        errorResponse["Status"] = "Error";
        errorResponse["Message"] = message;
        response.Echo(errorResponse);
    }

    private void DeductCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;
        
        user.Analytics("drain_resource", amount, "cash_" + reason);
        
        int current = user.ClientFlexData["Resource"]["Cash"].asInt;
        
        if (current < amount) throw new System.Exception("Insufficient cash");
        
        user.ClientFlexData["Resource"]["Cash"].asInt = current - amount;
    }
}
}