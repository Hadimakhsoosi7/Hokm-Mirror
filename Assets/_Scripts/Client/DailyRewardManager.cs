using System;
using System.Collections.Generic;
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
    private bool _isProcessing;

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

            if (IsRewardAvailable && !IsCompleted)
            {
                OnRewardAvailable?.Invoke();
            }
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
        if (_isProcessing) return;
        if (IsCompleted) return;

        UpdateAvailability();

        if (!IsRewardAvailable || IsCompleted) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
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
