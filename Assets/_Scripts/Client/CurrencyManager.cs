using System;
using UnityEngine;
using Tetra;

public static class CurrencyManager
{
    // ── کلیدهای FlexData ──
    private const string KEY_COIN = "Coin";
    private const string KEY_CASH = "Cash";
    private const string CATEGORY = "Resource";

    // ── Events ──
    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    // ── آیا مقداردهی شده؟ ──
    public static bool IsInitialized { get; private set; } = false;

    // ── Getters ──
    public static int Coin
    {
        get => TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt;
    }

    public static int Cash
    {
        get => TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt;
    }

    // ── مقداردهی اولیه (بعد از لاگین صدا بزن) ──
    public static void Initialize(int defaultCoin = 1000, int defaultCash = 0)
    {
        // اول Sync کن تا آخرین داده‌ها از سرور بیاد
        TetraServer.CheckSyncClientFlexData(() =>
        {
            bool coinExists = TetraServer.ClientFlexData.Exist($"{CATEGORY}.{KEY_COIN}");
            bool cashExists = TetraServer.ClientFlexData.Exist($"{CATEGORY}.{KEY_CASH}");

            if (!coinExists)
            {
                TetraServer.ClientFlexData[CATEGORY][KEY_COIN].asInt = defaultCoin;
            }

            if (!cashExists)
            {
                TetraServer.ClientFlexData[CATEGORY][KEY_CASH].asInt = defaultCash;
            }

            // اگه مقدار پیش‌فرض ست شد، Sync کن
            if (!coinExists || !cashExists)
            {
                SyncToServer();
            }

            IsInitialized = true;

            // اطلاع‌رسانی اولیه به UI
            OnCoinChanged?.Invoke(Coin);
            OnCashChanged?.Invoke(Cash);

            Debug.Log($"[CurrencyManager] ✅ Initialized → Coin: {Coin}, Cash: {Cash}");
        });
    }

    // ── Set مستقیم ──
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

    // ── اضافه کردن ──
    public static void AddCoin(int amount)
    {
        int newVal = Coin + amount;
        SetCoin(newVal);
        Debug.Log($"[CurrencyManager] +{amount} Coin → Total: {newVal}");
    }

    public static void AddCash(int amount)
    {
        int newVal = Cash + amount;
        SetCash(newVal);
        Debug.Log($"[CurrencyManager] +{amount} Cash → Total: {newVal}");
    }

    // ── خرج کردن ──
    public static bool SpendCoin(int amount)
    {
        if (Coin < amount)
        {
            Debug.LogWarning($"[CurrencyManager] ❌ Not enough Coin! Have: {Coin}, Need: {amount}");
            return false;
        }

        int newVal = Coin - amount;
        SetCoin(newVal);
        Debug.Log($"[CurrencyManager] -{amount} Coin → Remaining: {newVal}");
        return true;
    }

    public static bool SpendCash(int amount)
    {
        if (Cash < amount)
        {
            Debug.LogWarning($"[CurrencyManager] ❌ Not enough Cash! Have: {Cash}, Need: {amount}");
            return false;
        }

        int newVal = Cash - amount;
        SetCash(newVal);
        Debug.Log($"[CurrencyManager] -{amount} Cash → Remaining: {newVal}");
        return true;
    }

    // ── بررسی موجودی ──
    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;

    // ── Sync با سرور ──
    private static void SyncToServer()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log($"[CurrencyManager] 🔄 Synced → Coin: {Coin}, Cash: {Cash}");
        });
    }
}
