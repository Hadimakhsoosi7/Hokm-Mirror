using System;
using UnityEngine;
using Tetra;

public class DailyRewardManager : MonoBehaviour
{
    public static DailyRewardManager Instance { get; private set; }

    [Serializable]
    public class DayReward
    {
        public int day;        
        public int coinAmount;
        public int cashAmount;
        [TextArea] public string description; 
    }

    [Header("Rewards Config")]
    [SerializeField] private DayReward[] rewards = new DayReward[7];

    // ─── FlexData Keys ───
    private const string CATEGORY = "DailyReward";
    private const string KEY_LAST_CLAIM = "LastClaimDate";   
    private const string KEY_CURRENT_DAY = "CurrentDay";     
    private const string KEY_COMPLETED = "Completed";        

    // ─── Events ───
    public event Action OnRewardAvailable;        
    public event Action<DayReward> OnRewardClaimed; 
    public event Action OnAllRewardsClaimed;       

    // ─── State ───
    public bool IsRewardAvailable { get; private set; }
    public int CurrentDay { get; private set; }
    public bool IsCompleted { get; private set; }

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

    private void LoadState()
    {
        var data = TetraServer.ClientFlexData[CATEGORY];

        CurrentDay = data[KEY_CURRENT_DAY].asIntDef(1);
        IsCompleted = data[KEY_COMPLETED].asIntDef(0) == 1;
    }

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
            IsRewardAvailable = true;
            return;
        }

        if (lastClaimStr == todayStr)
        {
            IsRewardAvailable = false;
            return;
        }

        IsRewardAvailable = true;

        DateTime lastClaim = DateTime.ParseExact(lastClaimStr, "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);
        DateTime today = DateTime.ParseExact(todayStr, "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);

        double daysDiff = (today - lastClaim).TotalDays;

        if (daysDiff > 1)
        {
            CurrentDay = 1;
            TetraServer.ClientFlexData[CATEGORY][KEY_CURRENT_DAY].asInt = 1;
            Debug.Log("[DailyReward] Streak broken — reset to Day 1");
        }
    }

    private string GetServerTodayUTC()
    {
        DateTime serverTime = TetraServer.ServerTime_utc; 
        return serverTime.ToString("yyyy-MM-dd");           
    }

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

        if (reward.coinAmount > 0)
            CurrencyManager.AddCoin(reward.coinAmount);

        if (reward.cashAmount > 0)
            CurrencyManager.AddCash(reward.cashAmount);

        string todayStr = GetServerTodayUTC();
        var data = TetraServer.ClientFlexData[CATEGORY];

        data[KEY_LAST_CLAIM].asString = todayStr;

        bool wasLastDay = (CurrentDay >= 7);

        if (wasLastDay)
        {
            data[KEY_COMPLETED].asInt = 1;
            IsCompleted = true;
            IsRewardAvailable = false;
        }
        else
        {
            data[KEY_CURRENT_DAY].asInt = CurrentDay + 1;
            CurrentDay = CurrentDay + 1;
            IsRewardAvailable = false;
        }

        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log($"[DailyReward] Claimed Day {reward.day}: +{reward.coinAmount} Coin, +{reward.cashAmount} Cash");

            OnRewardClaimed?.Invoke(reward);

            if (wasLastDay)
                OnAllRewardsClaimed?.Invoke();
        });
    }

    public DayReward GetRewardForDay(int day)
    {
        foreach (var r in rewards)
        {
            if (r.day == day) return r;
        }
        return null;
    }

    public DayReward[] GetAllRewards()
    {
        return rewards;
    }

    public enum DayStatus { Claimed, Current, Locked }

    public DayStatus GetDayStatus(int day)
    {
        if (IsCompleted) return DayStatus.Claimed;
        if (day < CurrentDay) return DayStatus.Claimed;
        if (day == CurrentDay) return DayStatus.Current;
        return DayStatus.Locked;
    }

    public TimeSpan GetTimeUntilReset()
    {
        DateTime serverNow = TetraServer.ServerTime_utc;  
        DateTime nextMidnight = serverNow.Date.AddDays(1);
        return nextMidnight - serverNow;
    }
}
