using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProgressManager
{
    public static event Action<int> OnXpChanged;
    public static event Action<int> OnTrophyChanged;
    internal static event Action OnLevelUp;

    public static bool IsInitialized { get; private set; }

    private static FlexData observedProgress;
    private static string cachedAccountId;
    private static int cachedXp;
    private static int cachedTrophy;
    private static int observedLevel = -1;
    private static int observedXp = -1, observedTrophy = -1;

    private static void ObserveDelta(string kind, ref int previous, int value)
    {
        if (value < 0 || string.IsNullOrEmpty(cachedAccountId)) return;
        int old = previous;
        previous = value;
        if (old >= 0 && value != old)
            AnalyticsManager.Track("progress_delta", new { schema_v = 2, kind, delta = value - old, source = "unknown" });
    }
    private static int? pendingPreviousLevel;

    private static FlexData BindProgress()
    {
        string account = TetraServer.AccountId;
        if (!string.IsNullOrEmpty(account) && account != cachedAccountId)
        {
            cachedAccountId = account;
            cachedXp = cachedTrophy = 0;
            observedXp = observedTrophy = -1;
            observedLevel = -1;
            pendingPreviousLevel = null;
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
        get { int value = BindProgress()[XpField].asIntDef(-1); if (value >= 0) cachedXp = value; return cachedXp; }
    }
    public static int Trophy
    {
        get { int value = BindProgress()["Trophy"].asIntDef(-1); if (value >= 0) cachedTrophy = value; return cachedTrophy; }
    }

    // اضافه شدن دسترسی سریع به لول فعلی
    public static int CurrentLevel => GetLevelFromTotalXP(XP);

    public static void Init()
    {
        var progress = BindProgress();
        if (observedXp < 0) observedXp = progress[XpField].asIntDef(-1);
        if (observedTrophy < 0) observedTrophy = progress["Trophy"].asIntDef(-1);
        if (observedLevel < 0) TrackLevel(progress[XpField].asIntDef(-1));
        if (IsInitialized) return;
        TetraServer.OnLoginToServer += HandleLogin;

        IsInitialized = true;
        GameLog.Log("[ProgressManager] Initialized and listening to Progress changes.");
    }

    private static void HandleLogin() { BindProgress(); Refresh(); }

    private static void HandleProgressChange(string key, object value, FlexData fd)
    {
        if (key == XpField && TetraServer.ProfileFlexData["Progress"][XpField].asIntDef(-1) >= 0)
        {
            PublishXp();
        }
        else if ((key == "Trophy" || key == "MaxArenaUnlocked") && TetraServer.ProfileFlexData["Progress"]["Trophy"].asIntDef(-1) >= 0)
        {
            ObserveDelta("trophy", ref observedTrophy, observedProgress["Trophy"].asIntDef(-1));
            OnTrophyChanged?.Invoke(Trophy);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        BindProgress();
        // 🟢 تغییر یافت: سینک کردن ProfileFlexData
        TetraServer.CheckSyncProfileFlexData(() =>
        {
            PublishXp();
            ObserveDelta("trophy", ref observedTrophy, observedProgress["Trophy"].asIntDef(-1));
            OnTrophyChanged?.Invoke(Trophy);
            onComplete?.Invoke();
        });
    }

    private static void PublishXp()
    {
        int xp = XP;
        ObserveDelta("xp", ref observedXp, observedProgress[XpField].asIntDef(-1));
        if (observedProgress[XpField].asIntDef(-1) >= 0) TrackLevel(xp);
        OnXpChanged?.Invoke(xp);
    }

    private static void TrackLevel(int xp)
    {
        if (!UsesAccountProgression || xp < 0 || string.IsNullOrEmpty(cachedAccountId)) return;
        int level = GetLevelFromTotalXP(xp);
        if (level <= observedLevel) return;
        int previous = observedLevel;
        observedLevel = level;
        if (previous < 0) return;
        AnalyticsManager.LevelChanged(previous, level);
        pendingPreviousLevel ??= previous;
        OnLevelUp?.Invoke();
    }

    internal static bool TryTakeLevelUp(out int previousLevel, out int newLevel)
    {
        BindProgress();
        previousLevel = pendingPreviousLevel ?? observedLevel;
        newLevel = observedLevel;
        pendingPreviousLevel = null;
        return newLevel > previousLevel;
    }

    public const int MaxLevel = 21;
    public const int PalaceUnlockTrophy = 200;
    public static int MaxArenaUnlocked => BindProgress()["MaxArenaUnlocked"].asIntDef(0);
    public static bool IsPalaceUnlocked => UsesAccountProgression &&
        (MaxArenaUnlocked > 0 || Trophy >= PalaceUnlockTrophy || GachaService.CurrentArena > 0);
    public static int ChestRewardLevel => Math.Max(4, CurrentLevel);
    public static int PalacePrestige => BindProgress()["PalacePrestige"].asIntDef(0);
    public const int ClanCreateLevel = 5;
    public const int CoinDonationLevel = 7;

    public static string XpField => UsesAccountProgression ? "AccountXP" : "XP";

    public static bool IsRewardTable(string mode) => GetMatchAccountXp(mode) > 0;

    public static int GetMatchAccountXp(string mode)
    {
        var config = TableConfigManager.LoadedModes?.Find(table => table?.modeName == mode);
        if (config?.hasSettlementRewards == true) return config.xpReward;
        config = TableConfigManager.GetActiveMode();
        if (config?.hasSettlementRewards == true && config.modeName == mode) return config.xpReward;

        switch (mode)
        {
            case "Table_1_v2": return 1;
            case "Table_2_v2":
            case "Table_2": return 3;
            case "Table_3": return 5;
            case "Table_4": return 7;
            default: return 0;
        }
    }
    private static readonly Version MinimumAccountProgressionVersion = new Version(1, 81);
    public static bool UsesAccountProgression =>
        Version.TryParse(Application.version, out var version) && version >= MinimumAccountProgressionVersion;

    private static readonly int[] AccountXpThresholds =
        { 0, 3, 8, 15, 24, 38, 54, 74, 98, 128, 164, 209, 264, 333, 416, 519, 644, 798, 986, 1217, 1500 };

    public static int GetTotalXpRequiredForLevel(int targetLevel)
    {
        if (!UsesAccountProgression)
        {
            long completedLevels = Math.Max(0L, (long)targetLevel - 1L);
            return (int)Math.Min(int.MaxValue, 50d * completedLevels * (completedLevels + 1L));
        }
        return targetLevel <= 0 ? 0 : AccountXpThresholds[Math.Min(MaxLevel, targetLevel) - 1];
    }

    public static int GetLevelFromTotalXP(int totalXP)
    {
        if (!UsesAccountProgression) return GetLegacyLevelFromTotalXP(totalXP);
        int exact = Array.BinarySearch(AccountXpThresholds, Math.Max(0, totalXP));
        return exact >= 0 ? exact + 1 : ~exact;
    }

    public static int GetLegacyLevelFromTotalXP(int totalXP)
    {
        double completedLevels = (Math.Sqrt(1d + Math.Max(0, totalXP) / 12.5d) - 1d) / 2d;
        return (int)Math.Floor(completedLevels) + 1;
    }
}
