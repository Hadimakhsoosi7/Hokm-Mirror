using System;
using UnityEngine;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

public class GoldenPathManager : MonoBehaviour
{
    public static GoldenPathManager Instance { get; private set; }

    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "GoldenPath";
    private const string REWARDS_ENTITY = "GoldenPathV2";
    private const string CATEGORY = "GoldenPath";
    private const int MAX_LEVEL = GoldenPathRewardTable.LevelCount;
    private const int WINS_PER_LEVEL = 2;

    public event Action OnDataUpdated;

    public string CurrentSeason => TetraServer.ClientFlexData[CATEGORY]["SeasonId"].asStringDef("");
    public int HandsWon => TetraServer.ClientFlexData[CATEGORY]["HandsWon"].asIntDef(0);
    public bool IsPremium => TetraServer.ProfileFlexData[CATEGORY]["IsPremium"].asInt == 1;

    private string ClaimedFreeStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedFree"].asStringDef(",");
    private string ClaimedPremiumStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedPremium"].asStringDef(",");

    public int CurrentLevel => Mathf.Clamp(HandsWon / WINS_PER_LEVEL, 0, MAX_LEVEL);

    public int ProgressToNextLevel =>
    CurrentLevel >= MAX_LEVEL
        ? WINS_PER_LEVEL
        : HandsWon % WINS_PER_LEVEL;

    private bool _isProcessing;
    private bool _loadingRewards;
    private bool _legacyRewards;
    private string _rewardsSeason;
    private int _connectionGeneration;
    private readonly HashSet<int> _confirmedClaims = new HashSet<int>();
    private string _confirmedSeason;
    internal GoldenPathRewardTable RewardTable { get; private set; }
    internal bool RewardsReady => TetraServer.IsOnline && !_loadingRewards &&
        (_legacyRewards || (RewardTable != null && RewardTable.SeasonId == CurrentSeason));
    internal bool CanClaim => RewardsReady && !_isProcessing;
    internal string RewardStatus => _loadingRewards ? "در حال بارگیری" :
        RewardTable != null ? "همگام‌سازی فصل" : "جوایز در دسترس نیست";

    public void Refresh()
    {
        if (!TetraServer.IsOnline) return;
        // GoldenPath remains independent of gacha availability and errors.
        SyncLegacyData();
    }

    private void SyncLegacyData()
    {
        TetraServer.CheckSyncClientFlexData(() =>
            TetraServer.CheckSyncProfileFlexData(() => OnDataUpdated?.Invoke()));
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            TetraServer.OnLoginToServer += OnLogin;
            TetraServer.OnDisconnect += OnDisconnect;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        TetraServer.OnLoginToServer -= OnLogin;
        TetraServer.OnDisconnect -= OnDisconnect;
        TetraServer.ClientFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ProfileFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        Instance = null;
    }

    private void OnLogin()
    {
        ResetRewardState();
        Initialize();
    }

    private void OnDisconnect(DisconnectReason reason)
    {
        ResetRewardState();
        OnDataUpdated?.Invoke();
    }

    private void ResetRewardState()
    {
        _connectionGeneration++;
        _isProcessing = false;
        _loadingRewards = false;
        _legacyRewards = false;
        _rewardsSeason = null;
        RewardTable = null;
        _confirmedClaims.Clear();
        _confirmedSeason = null;
    }

    public void Initialize()
    {
        TetraServer.ClientFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ClientFlexData[CATEGORY].OnChange += OnFlexDataChanged;

        TetraServer.ProfileFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ProfileFlexData[CATEGORY].OnChange += OnFlexDataChanged;

        if (_rewardsSeason == null) FetchRewards();
        OnDataUpdated?.Invoke();
        AnalyticsManager.Track("golden_progress", new { level = CurrentLevel, premium = IsPremium });
        GameLog.Log($"[GoldenPath] Initialized. Season: {CurrentSeason}, Hands Won: {HandsWon}, Level: {CurrentLevel}, Premium: {IsPremium}");
    }

    private void OnFlexDataChanged(string key, object value, FlexData fd)
    {
        OnDataUpdated?.Invoke();
    }

    internal void CheckRewardSeason(DateTime utcNow)
    {
        if (_loadingRewards || string.IsNullOrEmpty(_rewardsSeason) || !TetraServer.IsOnline)
            return;
        string season;
        if (utcNow < new DateTime(2026, 10, 22, 19, 30, 0, DateTimeKind.Utc))
        {
            season = utcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }
        else
        {
            var iran = utcNow.AddMinutes(270);
            var calendar = new PersianCalendar();
            season = string.Format(CultureInfo.InvariantCulture, "IR-{0:0000}-{1:00}",
                calendar.GetYear(iran), calendar.GetMonth(iran));
        }
        if (_rewardsSeason != season) FetchRewards();
    }

    internal void FetchRewards()
    {
        if (!TetraServer.IsOnline || _loadingRewards) return;
        RewardTable = null;
        var entity = TetraServer.EntityManager.GetEntity(REWARDS_ENTITY, ENTITY_GROUP);
        _legacyRewards = entity == null;
        if (_legacyRewards)
        {
            _rewardsSeason = null;
            OnDataUpdated?.Invoke();
            return;
        }

        _loadingRewards = true;
        _rewardsSeason = null;
        OnDataUpdated?.Invoke();
        SendRewardRequest(entity, "GetRewards", null, value =>
        {
            _loadingRewards = false;
            try
            {
                var response = value == null ? null : JObject.Parse(value);
                string status = (string)response?["Status"];
                _legacyRewards = status == "Legacy";
                RewardTable = status == "Success" ? GoldenPathRewardTable.Parse(response) : null;
                if (_legacyRewards || RewardTable != null)
                    _rewardsSeason = (string)response["SeasonId"];
            }
            catch (Exception error)
            {
                Debug.LogWarning("[GoldenPath] Invalid reward table: " + error.Message);
            }
            OnDataUpdated?.Invoke();
        });
    }

    private void SendRewardRequest(Entity entity, string method, FlexData data, Action<string> complete)
    {
        int generation = _connectionGeneration;
        bool finished = false;
        void Finish(string value)
        {
            if (finished || generation != _connectionGeneration) return;
            finished = true;
            complete(value);
        }

        StartCoroutine(RewardRequestTimeout(() => finished || generation != _connectionGeneration, () => Finish(null)));
        try
        {
            Action<RPCCallBack> callback = reply => Finish(reply.Success ? reply.Value : null);
            if (data == null) entity.RPC(method, callback);
            else entity.RPC(method, callback, data);
        }
        catch (Exception error)
        {
            Debug.LogWarning("[GoldenPath] Reward request failed: " + error.Message);
            Finish(null);
        }
    }

    private static IEnumerator RewardRequestTimeout(Func<bool> finished, Action timeout)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 15;
        while (!finished() && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        if (!finished()) timeout();
    }

    public bool IsRewardClaimed(int level, bool checkPremium)
    {
        if (_confirmedSeason == CurrentSeason && _confirmedClaims.Contains(ClaimIndex(level, checkPremium)))
            return true;
        string list = checkPremium ? ClaimedPremiumStr : ClaimedFreeStr;
        return list.Contains($",{level},");
    }

    private static int ClaimIndex(int level, bool premium) => premium ? level + MAX_LEVEL : level;

    internal void ClaimReward(int level, bool isPremium, Action<JObject> onSuccess, Action<string> onError)
    {
        if (!CanClaim || level < 1 || level > CurrentLevel || (isPremium && !IsPremium) ||
            IsRewardClaimed(level, isPremium))
        {
            onError?.Invoke("ClaimUnavailable");
            return;
        }

        var table = RewardTable;
        string claimSeason = table?.SeasonId ?? CurrentSeason;
        var entity = TetraServer.EntityManager.GetEntity(table == null ? ENTITY_NAME : REWARDS_ENTITY, ENTITY_GROUP);
        if (entity == null)
        {
            onError?.Invoke("ClaimUnavailable");
            return;
        }

        var request = new FlexData();
        request["Level"].asInt = level;
        request["IsPremium"].asBool = isPremium;
        if (table != null)
        {
            request["SeasonId"].asString = table.SeasonId;
            request["Revision"].asString = table.Revision;
        }

        _isProcessing = true;
        OnDataUpdated?.Invoke();
        SendRewardRequest(entity, table == null ? "ClaimGoldenPathReward" : "ClaimReward", request, value =>
        {
            string error = GetClaimError(value, table != null, out var receipt);
            if (error == null || error == "AlreadyClaimed")
            {
                if (_confirmedSeason != claimSeason) _confirmedClaims.Clear();
                _confirmedSeason = claimSeason;
                _confirmedClaims.Add(ClaimIndex(level, isPremium));
            }
            _isProcessing = false;
            OnDataUpdated?.Invoke();
            if (error == null)
            {
                AnalyticsManager.Track("golden_reward_claimed", new { level, premium = isPremium });
                onSuccess?.Invoke(receipt);
                if (receipt?["ChestContents"]?["Cards"] is JObject cards && cards.Count > 0)
                    GachaService.Refresh();
                if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
            }
            else
            {
                onError?.Invoke(error);
            }

            if (error == "RewardsChanged") FetchRewards();
            Refresh();
        });
    }

    private static string GetClaimError(string value, bool usesV2, out JObject receipt)
    {
        receipt = null;
        if (value == null) return "ClaimUnavailable";
        if (!usesV2) return value == "Success" ? null : "ClaimUnavailable";
        try
        {
            receipt = JObject.Parse(value);
            return (string)receipt["Status"] == "Success" ? null : (string)receipt["Code"] ?? "ClaimUnavailable";
        }
        catch (Newtonsoft.Json.JsonException error)
        {
            Debug.LogWarning("[GoldenPath] Invalid claim response: " + error.Message);
            return "ClaimUnavailable";
        }
    }

    public void BuyGoldenPass()
    {
        if (_isProcessing || IsPremium) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) return;

        _isProcessing = true;

        entity.RPC("BuyGoldenPass", (RPCCallBack cb) =>
        {
            _isProcessing = false;
            if (cb.Success && cb.Value == "Success")
            {
                GameLog.Log("[GoldenPath] Golden Pass Activated Successfully!");
                AnalyticsManager.Track("golden_pass_activated");
            }
            else
            {
                Debug.LogError("[GoldenPath] Failed to buy pass.");
            }
        });
    }

    public bool HasAnyUnclaimedReward()
    {
        int unlockedLevel = Mathf.Min(CurrentLevel, MAX_LEVEL);

        if (unlockedLevel <= 0)
            return false;

        bool hasPass = IsPremium;

        for (int level = 1; level <= unlockedLevel; level++)
        {
            if (!IsRewardClaimed(level, false))
                return true;

            if (hasPass && !IsRewardClaimed(level, true))
                return true;
        }

        return false;
    }
}
