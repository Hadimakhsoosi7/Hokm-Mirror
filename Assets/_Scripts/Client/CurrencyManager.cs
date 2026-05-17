using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class CurrencyManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Economy";

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData["Resource"]["Coin"].asIntDef(0);
    public static int Cash => TetraServer.ClientFlexData["Resource"]["Cash"].asIntDef(0);

    public static void Init()
    {
        if (IsInitialized) return;

        TetraServer.ClientFlexData["Resource"].OnChange -= HandleResourceChange;
        TetraServer.ClientFlexData["Resource"].OnChange += HandleResourceChange;

        IsInitialized = true;
        Debug.Log("[CurrencyManager] Initialized and listening to Resource changes.");

        CallLoginOrRegisterRPC();
    }

    private static void CallLoginOrRegisterRPC()
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[CurrencyManager] Entity '{ENTITY_NAME}' in group '{ENTITY_GROUP}' not found! Cannot call LoginOrRegister.");
            return;
        }

        entity.RPC("LoginOrRegister", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                Debug.Log("[CurrencyManager] LoginOrRegister RPC successful.");
                Refresh();
            }
            else
            {
                Debug.LogError($"[CurrencyManager] LoginOrRegister RPC failed: {cb.Value}");
            }
        });
    }

    private static void HandleResourceChange(string key, object value, FlexData fd)
    {
        if (key == "Coin")
        {
            OnCoinChanged?.Invoke(fd.asInt);
        }
        else if (key == "Cash")
        {
            OnCashChanged?.Invoke(fd.asInt);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            OnCoinChanged?.Invoke(Coin);
            OnCashChanged?.Invoke(Cash);
            onComplete?.Invoke();
        });
    }

    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;

    public static void ExchangeCashForCoin(int cashToSpend, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[CurrencyManager] Entity Economy not found!");
            onError?.Invoke("Server connection error.");
            return;
        }

        FlexData requestData = new FlexData();
        requestData["CashToSpend"].asInt = cashToSpend;

        Action<RPCCallBack> callback = (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    // ۱. تبدیل رشته JSON به JObject برای خواندن مقادیر
                    JObject responseJson = JObject.Parse(cb.Value);

                    // ۲. استخراج مقادیر با استفاده از JObject
                    string status = responseJson["Status"]?.ToString();

                    if (status == "Success")
                    {
                        // تبدیل توکن JSON به عدد صحیح
                        int coinsAdded = responseJson["CoinsAdded"]?.ToObject<int>() ?? 0;
                        Debug.Log($"[CurrencyManager] Exchange successful. Coins received: {coinsAdded}");

                        Refresh(() => onSuccess?.Invoke());
                    }
                    else
                    {
                        string errorMsg = responseJson["Message"]?.ToString() ?? "Unknown server error.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CurrencyManager] Error parsing server response: {ex.Message}");
                    onError?.Invoke("Data parse error.");
                }
            }
            else
            {
                onError?.Invoke("Server timeout or disconnect.");
            }
        };

        entity.RPC("ExchangeCashForCoin", callback, requestData);
    }

    public static void BuyCoinPackage(int packageId, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[CurrencyManager] Entity Economy not found!");
            onError?.Invoke("Server connection error.");
            return;
        }

        FlexData requestData = new FlexData();
        requestData["PackageId"].asInt = packageId;

        Action<RPCCallBack> callback = (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    Newtonsoft.Json.Linq.JObject responseJson = Newtonsoft.Json.Linq.JObject.Parse(cb.Value);
                    string status = responseJson["Status"]?.ToString();

                    if (status == "Success")
                    {
                        int coinsAdded = responseJson["CoinsAdded"]?.ToObject<int>() ?? 0;
                        Debug.Log($"[CurrencyManager] Package bought successfully. Coins received: {coinsAdded}");

                        Refresh(() => onSuccess?.Invoke());
                    }
                    else
                    {
                        string errorMsg = responseJson["Message"]?.ToString() ?? "Unknown server error.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CurrencyManager] Error parsing server response: {ex.Message}");
                    onError?.Invoke("Data parse error.");
                }
            }
            else
            {
                onError?.Invoke("Server timeout or disconnect.");
            }
        };

        entity.RPC("BuyCoinPackage", callback, requestData);
    }
}