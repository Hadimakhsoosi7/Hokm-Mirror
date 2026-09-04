using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProgressManager
{
    public static event Action<int> OnXpChanged;
    public static event Action<int> OnTrophyChanged;

    public static bool IsInitialized { get; private set; }

    // 🟢 تغییر یافت: خواندن از ProfileFlexData
    public static int XP => TetraServer.ProfileFlexData["Progress"]["XP"].asIntDef(0);
    public static int Trophy => TetraServer.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);

    // اضافه شدن دسترسی سریع به لول فعلی
    public static int CurrentLevel => GetLevelFromTotalXP(XP);

    public static void Init()
    {
        if (IsInitialized) return;

        // 🟢 تغییر یافت: ثبت رویداد روی ProfileFlexData
        TetraServer.ProfileFlexData["Progress"].OnChange -= HandleProgressChange;
        TetraServer.ProfileFlexData["Progress"].OnChange += HandleProgressChange;

        IsInitialized = true;
        Debug.Log("[ProgressManager] Initialized and listening to Progress changes.");
    }

    private static void HandleProgressChange(string key, object value, FlexData fd)
    {
        if (key == "XP")
        {
            OnXpChanged?.Invoke(fd.asInt);
        }
        else if (key == "Trophy")
        {
            OnTrophyChanged?.Invoke(fd.asInt);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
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
