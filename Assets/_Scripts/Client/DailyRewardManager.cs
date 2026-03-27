using System;
using UnityEngine;
using Tetra;

public class DailyRewardManager : MonoBehaviour
{
    public static DailyRewardManager Instance { get; private set; }

    // ─── ساختار جایزه هر روز (قابل تنظیم از Inspector) ───
    [Serializable]
    public class DayReward
    {
        public int day;        // شماره روز (1-7)
        public int coinAmount;
        public int cashAmount;
        [TextArea] public string description; // توضیح اختیاری برای UI
    }

    [Header("Rewards Config")]
    [SerializeField] private DayReward[] rewards = new DayReward[7];

    // ─── FlexData Keys ───
    private const string CATEGORY = "DailyReward";
    private const string KEY_LAST_CLAIM = "LastClaimDate";   // "yyyy-MM-dd"
    private const string KEY_CURRENT_DAY = "CurrentDay";     // 1 تا 7
    private const string KEY_COMPLETED = "Completed";        // 0 یا 1

    // ─── Events ───
    public event Action OnRewardAvailable;        // وقتی جایزه آماده‌ست
    public event Action<DayReward> OnRewardClaimed; // وقتی جایزه گرفته شد
    public event Action OnAllRewardsClaimed;       // وقتی همه ۷ روز تموم شد

    // ─── State ───
    public bool IsRewardAvailable { get; private set; }
    public int CurrentDay { get; private set; }    // روز فعلی (1-7)
    public bool IsCompleted { get; private set; }  // آیا همه ۷ روز تموم شده

    private bool isInitialized = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ─── مقداردهی اولیه (بعد از لاگین و آماده شدن FlexData صدا بزن) ───
    public void Initialize()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            LoadState();
            CheckAvailability();
            isInitialized = true;

            Debug.Log($"[DailyReward] Initialized — Day: {CurrentDay}, Available: {IsRewardAvailable}, Completed: {IsCompleted}");

            if (IsRewardAvailable)
                OnRewardAvailable?.Invoke();
        });
    }

    // ─── خواندن وضعیت از FlexData ───
    private void LoadState()
    {
        var data = TetraServer.ClientFlexData[CATEGORY];

        CurrentDay = data[KEY_CURRENT_DAY].asIntDef(1);
        IsCompleted = data[KEY_COMPLETED].asIntDef(0) == 1;
    }

    // ─── بررسی اینکه آیا جایزه امروز در دسترس هست ───
    private void CheckAvailability()
    {
        if (IsCompleted)
        {
            IsRewardAvailable = false;
            return;
        }

        string lastClaimStr = TetraServer.ClientFlexData[CATEGORY][KEY_LAST_CLAIM].asStringDef("");
        string todayStr = GetServerTodayUTC();

        if (string.IsNullOrEmpty(lastClaimStr))
        {
            // هنوز هیچ جایزه‌ای نگرفته → روز ۱ آماده
            IsRewardAvailable = true;
            return;
        }

        if (lastClaimStr == todayStr)
        {
            // امروز قبلاً گرفته
            IsRewardAvailable = false;
            return;
        }

        // تاریخ متفاوته → جایزه آماده
        IsRewardAvailable = true;

        // بررسی streak: آیا دیروز گرفته بود؟
        DateTime lastClaim = DateTime.ParseExact(lastClaimStr, "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);
        DateTime today = DateTime.ParseExact(todayStr, "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);

        double daysDiff = (today - lastClaim).TotalDays;

        if (daysDiff > 1)
        {
            // بیش از ۱ روز گذشته → ریست به روز ۱
            CurrentDay = 1;
            TetraServer.ClientFlexData[CATEGORY][KEY_CURRENT_DAY].asInt = 1;
            Debug.Log("[DailyReward] Streak broken — reset to Day 1");
        }
    }

    // ─── دریافت زمان سرور (UTC) ───
    private string GetServerTodayUTC()
    {
        DateTime serverTime = TetraServer.ServerTime_utc;  // ← اسم صحیح
        return serverTime.ToString("yyyy-MM-dd");           // ← خودش UTC هست
    }

    // ─── دریافت جایزه ───
    public void ClaimReward()
    {
        if (!IsRewardAvailable || IsCompleted)
        {
            Debug.LogWarning("[DailyReward] Cannot claim — not available or completed");
            return;
        }

        DayReward reward = GetRewardForDay(CurrentDay);
        if (reward == null)
        {
            Debug.LogError($"[DailyReward] No reward configured for day {CurrentDay}");
            return;
        }

        // اعطای جایزه
        if (reward.coinAmount > 0)
            CurrencyManager.AddCoin(reward.coinAmount);

        if (reward.cashAmount > 0)
            CurrencyManager.AddCash(reward.cashAmount);

        // ذخیره وضعیت
        string todayStr = GetServerTodayUTC();
        var data = TetraServer.ClientFlexData[CATEGORY];

        data[KEY_LAST_CLAIM].asString = todayStr;

        bool wasLastDay = (CurrentDay >= 7);

        if (wasLastDay)
        {
            // همه ۷ روز تموم شد
            data[KEY_COMPLETED].asInt = 1;
            IsCompleted = true;
            IsRewardAvailable = false;
        }
        else
        {
            // روز بعدی
            data[KEY_CURRENT_DAY].asInt = CurrentDay + 1;
            CurrentDay = CurrentDay + 1;
            IsRewardAvailable = false;
        }

        // سینک با سرور
        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log($"[DailyReward] Claimed Day {reward.day}: +{reward.coinAmount} Coin, +{reward.cashAmount} Cash");

            OnRewardClaimed?.Invoke(reward);

            if (wasLastDay)
                OnAllRewardsClaimed?.Invoke();
        });
    }

    // ─── گرفتن جایزه یک روز خاص ───
    public DayReward GetRewardForDay(int day)
    {
        foreach (var r in rewards)
        {
            if (r.day == day) return r;
        }
        return null;
    }

    // ─── گرفتن همه جوایز (برای UI) ───
    public DayReward[] GetAllRewards()
    {
        return rewards;
    }

    // ─── وضعیت هر روز برای UI ───
    public enum DayStatus { Claimed, Current, Locked }

    public DayStatus GetDayStatus(int day)
    {
        if (IsCompleted) return DayStatus.Claimed;
        if (day < CurrentDay) return DayStatus.Claimed;
        if (day == CurrentDay) return DayStatus.Current;
        return DayStatus.Locked;
    }

    // ─── زمان باقیمانده تا ریست ۰۰:۰۰ UTC ───
    public TimeSpan GetTimeUntilReset()
    {
        DateTime serverNow = TetraServer.ServerTime_utc;  // ← خودش UTC
        DateTime nextMidnight = serverNow.Date.AddDays(1);
        return nextMidnight - serverNow;
    }
}
