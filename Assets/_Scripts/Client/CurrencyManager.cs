using System;
using UnityEngine;
using Tetra;

public static class CurrencyManager
{
    private const string KEY_COIN = "Coin";
    private const string KEY_CASH = "Cash";
    private const string CATEGORY = "Resource";
    private const string KEY_INITIALIZED = "CurrencyInitialized";

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt;
    public static int Cash => TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt;

    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            bool isFirstTime = TetraServer.ClientFlexData[CATEGORY][KEY_INITIALIZED].asInt == 0;

            if (isFirstTime)
            {
                TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt = 1000;
                TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt = 10;
                TetraServer.ClientFlexData[CATEGORY][KEY_INITIALIZED].asInt = 1;

                TetraServer.CheckSyncClientFlexData(() =>
                {
                    IsInitialized = true;
                    OnCoinChanged?.Invoke(Coin);
                    OnCashChanged?.Invoke(Cash);
                    onComplete?.Invoke();
                });
            }
            else
            {
                IsInitialized = true;
                OnCoinChanged?.Invoke(Coin);
                OnCashChanged?.Invoke(Cash);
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

    public static void SpendCoinAsync(int amount, Action onSuccess)
    {
        if (Coin < amount) return;

        int newAmount = Coin - amount;
        TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt = newAmount;

        TetraServer.CheckSyncClientFlexData(() =>
        {
            OnCoinChanged?.Invoke(newAmount);
            onSuccess?.Invoke();
        });
    }

    public static void SpendCashAsync(int amount, Action onSuccess)
    {
        if (Cash < amount) return;

        int newAmount = Cash - amount;
        TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt = newAmount;

        TetraServer.CheckSyncClientFlexData(() =>
        {
            OnCashChanged?.Invoke(newAmount);
            onSuccess?.Invoke();
        });
    }

    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;

    private static void SyncToServer()
    {
        TetraServer.CheckSyncClientFlexData(() => { });
    }
}
