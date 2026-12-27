using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using UnityEngine;

public static class BoosterEconomyManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Booster";

    public static void FetchBoosterConfig(Action<Dictionary<string, float[]>> onConfigLoaded)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[BoosterEconomy] Entity not found.");
            onConfigLoaded?.Invoke(new Dictionary<string, float[]>());
            return;
        }

        entity.RPC("GetBoosterConfig", (Action<RPCCallBack>)((cb) =>
        {
            Dictionary<string, float[]> configDict = new Dictionary<string, float[]>();

            if (cb.Success)
            {
                try
                {
                    JObject response = JObject.Parse(cb.Value);
                    if (response["Status"]?.ToString() == "Success")
                    {
                        string jsonConfig = response["Config"]?.ToString();
                        if (!string.IsNullOrEmpty(jsonConfig))
                        {
                            configDict = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, float[]>>(jsonConfig);
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[BoosterEconomy] Error parsing JSON: {e.Message}");
                }
            }
            onConfigLoaded?.Invoke(configDict);
        }), new FlexData());
    }

    public static void BuyBoosterWithCash(string boosterId, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["BoosterId"].asString = boosterId;

        try
        {
            entity.RPC("BuyBoosterWithCash", (Action<RPCCallBack>)((cb) =>
            {
                if (cb.Success)
                {
                    try
                    {
                        JObject response = JObject.Parse(cb.Value);
                        if (response["Status"]?.ToString() == "Success")
                        {
                            AnalyticsManager.Track("booster_bought", new { schema_v = 2, action = "buy", kind = boosterId, package = boosterId });
                            TetraServer.CheckSyncClientFlexData(() =>
                            {
                                if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                                onSuccess?.Invoke();
                            });
                        }
                        else
                        {
                            onError?.Invoke(response["Message"]?.ToString() ?? "خطای سرور.");
                        }
                    }
                    catch (Exception)
                    {
                        onError?.Invoke("خطا در پردازش اطلاعات سرور.");
                    }
                }
                else
                {
                    onError?.Invoke("قطعی ارتباط با سرور.");
                }
            }), request);
        }
        catch (Exception)
        {
            onError?.Invoke("خطا در ارسال درخواست.");
        }
    }
}
