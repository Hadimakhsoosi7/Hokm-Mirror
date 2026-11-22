using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>Promo"
public class EntityCode
{
    [RPC]
    public void RedeemPromoCode(RPCResponse response, User user, FlexData request)
    {
        string activeCode = "شیشلی0907755ک";
        int rewardCoins   = 1000;
        int rewardCash    = 0;

        string inputCode = request["Code"].asString.ToUpper();

        if (string.IsNullOrEmpty(inputCode))
        {
            var err = new JObject();
            err["Status"] = "Error";
            err["Message"] = "لطفا یک کد وارد کنید.";
            response.Echo(err);
            return;
        }

        if (inputCode != activeCode)
        {
            var err = new JObject();
            err["Status"] = "Error";
            err["Message"] = "کد وارد شده اشتباه یا منقضی شده است.";
            response.Echo(err);
            return;
        }

        string lastClaimed = user.ClientFlexData["Meta"]["LastPromoCode"].asStringDef("");
        if (lastClaimed == activeCode)
        {
            var err = new JObject();
            err["Status"] = "Error";
            err["Message"] = "شما قبلاً این جایزه را دریافت کرده‌اید.";
            response.Echo(err);
            return;
        }

        try
        {
            if (rewardCoins > 0) AddCoinInternal(user, rewardCoins, "Promo Code");
            if (rewardCash > 0) AddCashInternal(user, rewardCash, "Promo Code");

            user.ClientFlexData["Meta"]["LastPromoCode"].asString = activeCode;

            var success = new JObject();
            success["Status"] = "Success";
            success["CoinsAdded"] = rewardCoins;
            success["CashAdded"] = rewardCash;
            response.Echo(success);
        }
        catch (Exception ex)
        {
            var err = new JObject();
            err["Status"] = "Error";
            err["Message"] = ex.Message;
            response.Echo(err);
        }
    }

    #region Internal Methods (Server Authoritative)
    
    private void AddCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "coin_" + reason);

        long current = user.ClientFlexData["Resource"]["Coin"].asInt;
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Coin"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Coin"].asInt = (int)(current + amount);
    }

    private void AddCashInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "cash_" + reason);

        long current = user.ClientFlexData["Resource"]["Cash"].asInt;
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Cash"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Cash"].asInt = (int)(current + amount);
    }
    
    #endregion
}
}