using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using UnityEngine;

public static class ThrowableNetworkManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "ThrowableManager";

    public static void FetchThrowablePrices(Action<Dictionary<string, int[]>> onPricesLoaded)
    {
        Entity throwableEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (throwableEntity == null)
        {
            Debug.LogError("[ThrowableNetworkManager] Entity not found. Returning empty prices.");
            onPricesLoaded?.Invoke(new Dictionary<string, int[]>());
            return;
        }

        throwableEntity.RPC("GetThrowablePrices", (Action<RPCCallBack>)((cb) =>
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
                    Debug.LogError($"[ThrowableNetworkManager] Error parsing Throwable Prices JSON: {e.Message}");
                }
            }
            else
            {
                Debug.LogError("[ThrowableNetworkManager] Failed to fetch throwable prices from server.");
            }

            onPricesLoaded?.Invoke(pricesDict);
        }), new FlexData());
    }

    /// <summary>
    /// درخواست خرید و پرتاب آیتم به سمت یک بازیکن خاص
    /// </summary>
    public static void BuyAndThrowItem(string itemId, int targetSeatIndex, Action onSuccess, Action<string> onError)
    {
        Entity throwableEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (throwableEntity == null)
        {
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["ItemId"].asString = itemId;
        request["TargetSeatIndex"].asInt = targetSeatIndex;

        try
        {
            throwableEntity.RPC("ThrowItemRequest", (Action<RPCCallBack>)((cb) =>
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
                                if (CurrencyManager.IsInitialized)
                                {
                                    CurrencyManager.Refresh();
                                }
                                onSuccess?.Invoke();
                            });
                        }
                        else
                        {
                            onError?.Invoke(response["Message"]?.ToString() ?? "خطای سرور در خرید آیتم.");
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
            onError?.Invoke("خطا در ارسال درخواست پرتاب.");
        }
    }
}