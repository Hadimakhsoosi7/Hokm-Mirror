using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using UnityEngine;

public static class MatchEconomyManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "MatchEconomy";

    public static void FetchReDealPrices(Action<Dictionary<string, int[]>> onPricesLoaded)
    {
        Entity economyEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (economyEntity == null)
        {
            Debug.LogError("[MatchEconomy] Entity not found. Returning empty prices.");
            onPricesLoaded?.Invoke(new Dictionary<string, int[]>());
            return;
        }

        economyEntity.RPC("GetPrices", (Action<RPCCallBack>)((cb) =>
        {
            Dictionary<string, int[]> pricesDict = new Dictionary<string, int[]>();

            if (cb.Success)
            {
                try
                {
                    JObject response = JObject.Parse(cb.Value);
                    if (response["Status"]?.ToString() == "Success")
                    {
                        string jsonPrices = response["Prices"]?.ToString();
                        if (!string.IsNullOrEmpty(jsonPrices))
                        {
                            pricesDict = JsonConvert.DeserializeObject<Dictionary<string, int[]>>(jsonPrices);
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[MatchEconomy] Error parsing JSON: {e.Message}");
                }
            }
            else
            {
                Debug.LogError("[MatchEconomy] Failed to fetch prices from server.");
            }

            onPricesLoaded?.Invoke(pricesDict);
        }), new FlexData());
    }

    public static void BuyReDeal(string modeName, int currentRedealCount, Action onSuccess, Action<string> onError)
    {
        bool reported = false;
        void Report(string result)
        {
            if (reported) return;
            reported = result != "started";
            AnalyticsManager.Track("match_consumable", new { schema_v = 2, kind = "redeal", mode = modeName,
                use_index = currentRedealCount + 1, step = "pay", result });
        }
        Report("started");
        BuyReDealCore(modeName, currentRedealCount,
            () => { Report("success"); onSuccess?.Invoke(); },
            message => { Report("failed"); onError?.Invoke(message); });
    }

    private static void BuyReDealCore(string modeName, int currentRedealCount, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["ModeName"].asString = modeName;
        request["CurrentRedealCount"].asInt = currentRedealCount;

        try
        {
            entity.RPC("PayForReDeal", (Action<RPCCallBack>)((cb) =>
            {
                if (cb.Success)
                {
                    try
                    {
                        JObject response = JObject.Parse(cb.Value);
                        if (response["Status"]?.ToString() == "Success")
                        {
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
