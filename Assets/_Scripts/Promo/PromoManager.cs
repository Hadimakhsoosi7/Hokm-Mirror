using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class PromoManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Promo";

    public static void Redeem(string code, Action<int, int> onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[PromoManager] Entity '{ENTITY_NAME}' in group '{ENTITY_GROUP}' not found!");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData requestData = new FlexData();
        requestData["Code"].asString = code;

        Action<RPCCallBack> callback = (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    JObject responseJson = JObject.Parse(cb.Value);
                    string status = responseJson["Status"]?.ToString();

                    if (status == "Success")
                    {
                        int coinsAdded = responseJson["CoinsAdded"]?.ToObject<int>() ?? 0;
                        int cashAdded = responseJson["CashAdded"]?.ToObject<int>() ?? 0;

                        GameLog.Log($"[PromoManager] Code Redeemed: {coinsAdded} Coins, {cashAdded} Cash");

                        // رفرش کردن موجودی در CurrencyManager تا بالای صفحه آپدیت شود
                        CurrencyManager.Refresh(() => onSuccess?.Invoke(coinsAdded, cashAdded));
                    }
                    else
                    {
                        string errorMsg = responseJson["Message"]?.ToString() ?? "خطای نامشخص سرور.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PromoManager] Parse error: {ex.Message}");
                    onError?.Invoke("خطا در پردازش اطلاعات سرور.");
                }
            }
            else
            {
                onError?.Invoke("قطعی ارتباط با سرور.");
            }
        };

        entity.RPC("RedeemPromoCode", callback, requestData);
    }
}