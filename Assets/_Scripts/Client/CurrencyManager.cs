using System;
using UnityEngine;
using Tetra;
using Newtonsoft.Json.Linq;

public static class CurrencyManager
{
    private const string ENTITY_GROUP = "Economy";
    private const string ENTITY_NAME = "Manager";

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData["Resource"]["Coin"].asInt;
    public static int Cash => TetraServer.ClientFlexData["Resource"]["Cash"].asInt;

    private static Entity economyEntity;

    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            IsInitialized = true;
            OnCoinChanged?.Invoke(Coin);
            OnCashChanged?.Invoke(Cash);
            onComplete?.Invoke();
        });
    }

    private static Entity GetEconomyEntity()
    {
        if (!TetraServer.IsOnline)
        {
            Debug.LogError("[CurrencyManager] Not connected to server.");
            return null;
        }

        if (economyEntity == null)
        {
            economyEntity = TetraServer.EntityManager.GetEntity(ENTITY_GROUP, ENTITY_NAME);
        }

        if (economyEntity == null)
        {
            Debug.LogError("[CurrencyManager] Economy Entity not found.");
        }

        return economyEntity;
    }

    public static void AddCoin(int amount, Action<bool> onComplete = null)
    {
        Entity entity = GetEconomyEntity();
        if (entity == null)
        {
            onComplete?.Invoke(false);
            return;
        }

        entity.RPC("AddCoin", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                UpdateFromResponse(cb.Value);
            }
            onComplete?.Invoke(cb.Success);
        }, amount);
    }

    public static void DeductCoin(int amount, Action<bool> onComplete = null)
    {
        Entity entity = GetEconomyEntity();
        if (entity == null)
        {
            onComplete?.Invoke(false);
            return;
        }

        entity.RPC("DeductCoin", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                UpdateFromResponse(cb.Value);
            }
            onComplete?.Invoke(cb.Success);
        }, amount);
    }

    public static void AddCash(int amount, Action<bool> onComplete = null)
    {
        Entity entity = GetEconomyEntity();
        if (entity == null)
        {
            onComplete?.Invoke(false);
            return;
        }

        entity.RPC("AddCash", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                UpdateFromResponse(cb.Value);
            }
            onComplete?.Invoke(cb.Success);
        }, amount);
    }

    public static void DeductCash(int amount, Action<bool> onComplete = null)
    {
        Entity entity = GetEconomyEntity();
        if (entity == null)
        {
            onComplete?.Invoke(false);
            return;
        }

        entity.RPC("DeductCash", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                UpdateFromResponse(cb.Value);
            }
            onComplete?.Invoke(cb.Success);
        }, amount);
    }

    public static bool HasEnoughCoin(int amount)
    {
        return Coin >= amount;
    }

    public static bool HasEnoughCash(int amount)
    {
        return Cash >= amount;
    }

    private static void UpdateFromResponse(string jsonValue)
    {
        try
        {
            JObject json = JObject.Parse(jsonValue);

            int newCoin = (int)json["Coin"];
            int newCash = (int)json["Cash"];

            int oldCoin = Coin;
            int oldCash = Cash;

            if (oldCoin != newCoin)
            {
                OnCoinChanged?.Invoke(newCoin);
            }

            if (oldCash != newCash)
            {
                OnCashChanged?.Invoke(newCash);
            }

            TetraServer.CheckSyncClientFlexData(() => { });
        }
        catch (Exception e)
        {
            Debug.LogError($"[CurrencyManager] Parse error: {e.Message}");
        }
    }
}