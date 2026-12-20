using System;
using System.Globalization;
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

    // Matches the supplied server reward arrays until GetDailyRewardConfig is available.
    private DayReward[] rewards = CreateRewards(
        new[] { 200, 400, 600, 1000, 0, 2000, 3000 },
        new[] { 0, 0, 0, 0, 1, 0, 3 });

    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "DailyReward";
    private const string CATEGORY = "DailyReward";

    public event Action OnRewardAvailable;
    public event Action<DayReward> OnRewardClaimed;
    public event Action OnAllRewardsClaimed;
    public event Action OnRewardsUpdated;

    public bool IsRewardAvailable { get; private set; }
    public bool IsInitialized { get; private set; }
    private bool _isProcessing;
    private bool _isInitializing;
    public bool IsInitializing => _isInitializing;

    public int CurrentDay => TetraServer.ClientFlexData[CATEGORY]["CurrentDay"].asIntDef(1);
    public bool IsCompleted => TetraServer.ClientFlexData[CATEGORY]["Completed"].asInt == 1;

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
        if (_isInitializing) return;
        _isInitializing = true;
        IsInitialized = false;

        TetraServer.CheckSyncClientFlexData(() =>
        {
            _isInitializing = false;
            UpdateAvailability();
            IsInitialized = true;
            FetchRewardConfig();
            AnalyticsManager.Track("daily_reward_status", new { day = CurrentDay, available = IsRewardAvailable, completed = IsCompleted });

            if (IsRewardAvailable && !IsCompleted)
                OnRewardAvailable?.Invoke();
        });
    }

    private void FetchRewardConfig()
    {
        try
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null)
            {
                GameLog.LogWarning("[DailyReward] Entity not found; keeping current reward values.");
                return;
            }

            entity.RPC("GetDailyRewardConfig", (RPCCallBack cb) =>
            {
                if (cb.Success && TryParseRewards(cb.Value, out DayReward[] serverRewards))
                {
                    rewards = serverRewards;
                    OnRewardsUpdated?.Invoke();
                }
                else
                {
                    GameLog.LogWarning("[DailyReward] Reward config unavailable; keeping current reward values.");
                }
            });
        }
        catch (Exception exception)
        {
            GameLog.LogWarning("[DailyReward] Reward config request failed: " + exception.Message);
        }
    }

    private static bool TryParseRewards(string value, out DayReward[] parsedRewards)
    {
        parsedRewards = null;
        if (string.IsNullOrWhiteSpace(value)) return false;

        string[] groups = value.Split('|');
        if (groups.Length != 2) return false;

        string[] coins = groups[0].Split(',');
        string[] cash = groups[1].Split(',');
        if (coins.Length != 7 || cash.Length != 7) return false;

        int[] coinAmounts = new int[7];
        int[] cashAmounts = new int[7];
        for (int i = 0; i < 7; i++)
        {
            if (!int.TryParse(coins[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out coinAmounts[i]) ||
                !int.TryParse(cash[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out cashAmounts[i]) ||
                coinAmounts[i] < 0 || cashAmounts[i] < 0)
                return false;
        }

        parsedRewards = CreateRewards(coinAmounts, cashAmounts);
        return true;
    }

    private static DayReward[] CreateRewards(int[] coins, int[] cash)
    {
        DayReward[] result = new DayReward[7];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = new DayReward
            {
                day = i + 1,
                coinAmount = coins[i],
                cashAmount = cash[i]
            };
        }

        return result;
    }

    private void UpdateAvailability()
    {
        if (IsCompleted)
        {
            IsRewardAvailable = false;
            return;
        }

        string lastClaimStr = TetraServer.ClientFlexData[CATEGORY]["LastClaimDate"].asStringDef("");
        string todayStr = TetraServer.ServerTime_utc.ToString("yyyy-MM-dd");

        IsRewardAvailable = (lastClaimStr != todayStr);
    }

    public void ClaimReward()
    {
        if (_isProcessing) return;
        if (IsCompleted) return;

        UpdateAvailability();

        if (!IsRewardAvailable || IsCompleted) return;
        AnalyticsManager.Track("daily_reward_attempt", new { day = CurrentDay });

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            AnalyticsManager.Track("daily_reward_failed", new { day = CurrentDay, stage = "entity" });
            Debug.LogError($"[DailyReward] Entity '{ENTITY_NAME}' not found in group '{ENTITY_GROUP}'");
            return;
        }

        ExecuteClaimRPC(entity);
    }

    private void ExecuteClaimRPC(Entity entity)
    {
        _isProcessing = true;
        int dayAtRequest = CurrentDay;

        entity.RPC("ClaimDailyReward", (RPCCallBack cb) =>
        {
            _isProcessing = false;

            if (cb.Success && cb.Value == "Success")
            {
                TetraServer.CheckSyncClientFlexData(() =>
                {
                    IsRewardAvailable = false;
                    AnalyticsManager.Track("daily_reward_claimed", new { day = dayAtRequest });

                    DayReward reward = GetRewardForDay(dayAtRequest);
                    OnRewardClaimed?.Invoke(reward);

                    if (IsCompleted || CurrentDay > 7)
                    {
                        OnAllRewardsClaimed?.Invoke();
                    }

                    CurrencyManager.Refresh();
                });
            }
            else
            {
                AnalyticsManager.Track("daily_reward_failed", new { day = dayAtRequest, stage = "rpc" });
                Debug.LogError("[DailyReward] RPC failed.");
            }
        });
    }

    public DayReward GetRewardForDay(int day)
    {
        return Array.Find(rewards, r => r.day == day);
    }

    public DayStatus GetDayStatus(int day)
    {
        if (day < CurrentDay || (IsCompleted && day == CurrentDay)) return DayStatus.Claimed;
        if (day == CurrentDay) return DayStatus.Current;
        return DayStatus.Locked;
    }

    public TimeSpan GetTimeUntilReset()
    {
        DateTime serverNow = TetraServer.ServerTime_utc;
        return serverNow.Date.AddDays(1) - serverNow;
    }

    public enum DayStatus { Claimed, Current, Locked }
    public DayReward[] GetAllRewards() => rewards;
}
