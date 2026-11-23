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

    public const int MaxLevel = 15;
    private static readonly Version MinimumAccountProgressionVersion = new Version(1, 81);
    public static bool UsesAccountProgression =>
        Version.TryParse(Application.version, out var version) && version >= MinimumAccountProgressionVersion;

    private static readonly int[] AccountXpThresholds =
        { 0, 1, 3, 100, 125, 240, 400, 620, 970, 1490, 2700, 3510, 5120, 6970, 11560 };

    public static int GetTotalXpRequiredForLevel(int targetLevel)
    {
        if (!UsesAccountProgression)
        {
            long completedLevels = Math.Max(0L, (long)targetLevel - 1L);
            return (int)Math.Min(int.MaxValue, 50d * completedLevels * (completedLevels + 1L));
        }
        return AccountXpThresholds[Math.Min(MaxLevel, Math.Max(1, targetLevel)) - 1];
    }

    public static int GetLevelFromTotalXP(int totalXP)
    {
        if (!UsesAccountProgression)
        {
            double completedLevels = (Math.Sqrt(1d + Math.Max(0, totalXP) / 12.5d) - 1d) / 2d;
            return (int)Math.Floor(completedLevels) + 1;
        }
        int exact = Array.BinarySearch(AccountXpThresholds, Math.Max(0, totalXP));
        return exact >= 0 ? exact + 1 : ~exact;
    }
}
