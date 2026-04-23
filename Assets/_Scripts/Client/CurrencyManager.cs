using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class CurrencyManager
{
    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData["Resource"]["Coin"].asInt;
    public static int Cash => TetraServer.ClientFlexData["Resource"]["Cash"].asInt;

    public static void Init()
    {
        if (IsInitialized) return;

        TetraServer.ClientFlexData["Resource"].OnChange += (key, value, fd) =>
        {
            if (key == "Coin")
            {
                OnCoinChanged?.Invoke(fd.asInt);
            }
            else if (key == "Cash")
            {
                OnCashChanged?.Invoke(fd.asInt);
            }
        };

        IsInitialized = true;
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

    public static bool HasEnoughCoin(int amount)
    {
        return Coin >= amount;
    }

    public static bool HasEnoughCash(int amount)
    {
        return Cash >= amount;
    }
}