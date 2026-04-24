using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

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

    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "DailyReward";
    private const string CATEGORY = "DailyReward";

    public event Action OnRewardAvailable;
    public event Action<DayReward> OnRewardClaimed;
    public event Action OnAllRewardsClaimed;

    public bool IsRewardAvailable { get; private set; }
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
        TetraServer.CheckSyncClientFlexData(() =>
        {
            UpdateAvailability();
            
            if (IsRewardAvailable)
                OnRewardAvailable?.Invoke();
        });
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
        UpdateAvailability();

        if (!IsRewardAvailable || IsCompleted)
        {
            return;
        }

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_GROUP, ENTITY_NAME);
        if (entity == null)
        {
            Debug.LogError("[DailyReward] Entity not found");
            return;
        }

        int dayAtRequest = CurrentDay;

        entity.RPC("ClaimDailyReward", (RPCCallBack cb) =>
        {
            if (cb.Success && cb.Value == "Success")
            {
                IsRewardAvailable = false;
                DayReward reward = GetRewardForDay(dayAtRequest);
                
                OnRewardClaimed?.Invoke(reward);

                if (dayAtRequest >= 7)
                    OnAllRewardsClaimed?.Invoke();
            }
            else
            {
                Debug.LogError($"[DailyReward] Claim failed: {cb.Value}");
            }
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

    public DayReward[] GetAllRewards() => rewards;

    public enum DayStatus { Claimed, Current, Locked }

    public DayStatus GetDayStatus(int day)
    {
        if (day < CurrentDay || IsCompleted && day == CurrentDay) return DayStatus.Claimed;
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