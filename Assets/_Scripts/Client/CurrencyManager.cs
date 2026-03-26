using System;
using UnityEngine;
using Tetra;

public static class CurrencyManager
{
    private const string KEY_COIN = "Coin";
    private const string KEY_CASH = "Cash";
    private const string CATEGORY = "Resource";

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt;
    public static int Cash => TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt;

    // ── هر بار ورود به سین صدا بزن ──
    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            bool coinExists = TetraServer.ClientFlexData.Exist($"{CATEGORY}.{KEY_COIN}");
            bool cashExists = TetraServer.ClientFlexData.Exist($"{CATEGORY}.{KEY_CASH}");

            if (!coinExists) TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt = 1000;
            if (!cashExists) TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt = 10;

            if (!coinExists || !cashExists)
            {
                TetraServer.CheckSyncClientFlexData(() =>
                {
                    IsInitialized = true;
                    OnCoinChanged?.Invoke(Coin);
                    OnCashChanged?.Invoke(Cash);
                    Debug.Log($"[Currency] ✅ Refreshed → Coin: {Coin}, Cash: {Cash}");
                    onComplete?.Invoke();
                });
            }
            else
            {
                IsInitialized = true;
                OnCoinChanged?.Invoke(Coin);
                OnCashChanged?.Invoke(Cash);
                Debug.Log($"[Currency] ✅ Refreshed → Coin: {Coin}, Cash: {Cash}");
                onComplete?.Invoke();
            }
        });
    }

    public static void SetCoin(int amount)
    {
        TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt = amount;
        OnCoinChanged?.Invoke(amount);
        SyncToServer();
    }

    public static void SetCash(int amount)
    {
        TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt = amount;
        OnCashChanged?.Invoke(amount);
        SyncToServer();
    }

    public static void AddCoin(int amount) => SetCoin(Coin + amount);
    public static void AddCash(int amount) => SetCash(Cash + amount);

    public static bool SpendCoin(int amount)
    {
        if (Coin < amount) return false;
        SetCoin(Coin - amount);
        return true;
    }

    public static bool SpendCash(int amount)
    {
        if (Cash < amount) return false;
        SetCash(Cash - amount);
        return true;
    }

    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;

    private static void SyncToServer()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log($"[Currency] 🔄 Synced → Coin: {Coin}, Cash: {Cash}");
        });
    }
}
