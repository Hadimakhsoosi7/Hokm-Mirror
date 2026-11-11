using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProgressManager
{
    public static event Action<int> OnXpChanged;
    public static event Action<int> OnTrophyChanged;

    public static bool IsInitialized { get; private set; }

    private static FlexData observedProgress;
    private static string cachedAccountId;
    private static int cachedXp;
    private static int cachedTrophy;

    private static FlexData BindProgress()
    {
        string account = TetraServer.AccountId;
        if (!string.IsNullOrEmpty(account) && account != cachedAccountId)
        {
            cachedAccountId = account;
            cachedXp = cachedTrophy = 0;
        }
        var progress = TetraServer.ProfileFlexData["Progress"];
        if (!ReferenceEquals(progress, observedProgress))
        {
            if (observedProgress != null) observedProgress.OnChange -= HandleProgressChange;
            observedProgress = progress;
            observedProgress.OnChange += HandleProgressChange;
        }
        return progress;
    }

    public static int XP
    {
        get { int value = BindProgress()["XP"].asIntDef(-1); if (value >= 0) cachedXp = value; return cachedXp; }
    }
    public static int Trophy
    {
        get { int value = BindProgress()["Trophy"].asIntDef(-1); if (value >= 0) cachedTrophy = value; return cachedTrophy; }
    }

    // اضافه شدن دسترسی سریع به لول فعلی
    public static int CurrentLevel => GetLevelFromTotalXP(XP);

    public static void Init()
    {
        BindProgress();
        if (IsInitialized) return;
        TetraServer.OnLoginToServer += HandleLogin;

        IsInitialized = true;
        GameLog.Log("[ProgressManager] Initialized and listening to Progress changes.");
    }

    private static void HandleLogin() { BindProgress(); Refresh(); }

    private static void HandleProgressChange(string key, object value, FlexData fd)
    {
        if (key == "XP" && TetraServer.ProfileFlexData["Progress"]["XP"].asIntDef(-1) >= 0)
        {
            OnXpChanged?.Invoke(XP);
        }
        else if (key == "Trophy" && TetraServer.ProfileFlexData["Progress"]["Trophy"].asIntDef(-1) >= 0)
        {
            OnTrophyChanged?.Invoke(Trophy);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        BindProgress();
        // 🟢 تغییر یافت: سینک کردن ProfileFlexData
        TetraServer.CheckSyncProfileFlexData(() =>
        {
            OnXpChanged?.Invoke(XP);
            OnTrophyChanged?.Invoke(Trophy);
            onComplete?.Invoke();
        });
    }

    // متدهای انتقال یافته برای محاسبه لول و XP
    public static int GetTotalXpRequiredForLevel(int targetLevel)
    {
        if (targetLevel <= 1) return 0;

        long completedLevels = (long)targetLevel - 1L;
        long requiredXp = 50L * completedLevels * (completedLevels + 1L);
        return requiredXp >= int.MaxValue ? int.MaxValue : (int)requiredXp;
    }

    public static int GetLevelFromTotalXP(int totalXP)
    {
        if (totalXP <= 0) return 1;

        // totalXP = 50 * L * (L + 1), where level = L + 1.
        // The closed formula is constant-time and all intermediate values avoid int overflow.
        double completedLevels =
            (Math.Sqrt(1d + (totalXP / 12.5d)) - 1d) / 2d;

        return Math.Max(1, (int)Math.Floor(completedLevels) + 1);
    }
}
