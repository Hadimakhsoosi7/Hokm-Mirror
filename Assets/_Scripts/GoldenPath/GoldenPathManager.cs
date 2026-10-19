using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public class GoldenPathManager : MonoBehaviour
{
    public static GoldenPathManager Instance { get; private set; }

    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "GoldenPath";
    private const string CATEGORY = "GoldenPath";
    private const int MAX_LEVEL = 30;
    private const int WINS_PER_LEVEL = 2;

    public event Action OnDataUpdated;

    public string CurrentSeason => (string)GachaService.StateSnapshot?[CATEGORY]?["SeasonId"]
        ?? TetraServer.ClientFlexData[CATEGORY]["SeasonId"].asStringDef("");
    public int HandsWon => (int?)GachaService.StateSnapshot?[CATEGORY]?["HandsWon"]
        ?? TetraServer.ClientFlexData[CATEGORY]["HandsWon"].asIntDef(0);
    public bool IsPremium => TetraServer.ProfileFlexData[CATEGORY]["IsPremium"].asInt == 1;

    private string ClaimedFreeStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedFree"].asStringDef(",");
    private string ClaimedPremiumStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedPremium"].asStringDef(",");

    public int CurrentLevel => Mathf.Clamp(HandsWon / WINS_PER_LEVEL, 0, MAX_LEVEL);

    public int ProgressToNextLevel =>
    CurrentLevel >= MAX_LEVEL
        ? WINS_PER_LEVEL
        : HandsWon % WINS_PER_LEVEL;

    private bool _isProcessing;

    private void OnEnable() { GachaService.StateChanged += OnGachaStateChanged; }
    private void OnDisable() { GachaService.StateChanged -= OnGachaStateChanged; }
    private void OnGachaStateChanged() { OnDataUpdated?.Invoke(); }

    public void Refresh()
    {
        if (!TetraServer.IsOnline) return;
        // The match can settle after the first end-game refresh. Read the
        // authoritative pass projection whenever its screen is opened as well.
        if (GachaService.IsReady)
            GachaService.Refresh(_ => SyncLegacyData(), error =>
                Debug.LogWarning("[GoldenPath] Progress refresh failed: " + error));
        else SyncLegacyData();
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
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void Initialize()
    {
        TetraServer.ClientFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ClientFlexData[CATEGORY].OnChange += OnFlexDataChanged;

        TetraServer.ProfileFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ProfileFlexData[CATEGORY].OnChange += OnFlexDataChanged;

        OnDataUpdated?.Invoke();
        Debug.Log($"[GoldenPath] Initialized. Season: {CurrentSeason}, Hands Won: {HandsWon}, Level: {CurrentLevel}, Premium: {IsPremium}");
    }

    private void OnFlexDataChanged(string key, object value, FlexData fd)
    {
        OnDataUpdated?.Invoke();
    }

    public bool IsRewardClaimed(int level, bool checkPremium)
    {
        string list = checkPremium ? ClaimedPremiumStr : ClaimedFreeStr;
        return list.Contains($",{level},");
    }

    // اضافه کردن اکشن‌های موفقیت و خطا
    public void ClaimReward(int level, bool isPremium, Action onSuccess = null, Action onError = null)
    {
        Debug.Log($"<color=cyan>[STEP 1]</color> Clicked Level: {level}, isPremium: {isPremium}");

        if (_isProcessing)
        {
            Debug.LogWarning("<color=yellow>[STOP]</color> Already processing another request!");
            return;
        }

        if (level > CurrentLevel)
        {
            Debug.LogError($"<color=red>[LOGIC ERROR]</color> Level {level} is higher than CurrentLevel {CurrentLevel}!");
            return;
        }

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null)
        {
            Debug.LogError($"<color=red>[ENTITY ERROR]</color> Could not find entity.");
            onError?.Invoke();
            return;
        }

        _isProcessing = true;

        FlexData requestData = new FlexData();
        requestData["Level"].asInt = level;
        requestData["IsPremium"].asBool = isPremium;

        try
        {
            entity.RPC("ClaimGoldenPathReward", (Action<RPCCallBack>)((cb) =>
            {
                _isProcessing = false;
                if (cb.Success && cb.Value == "Success")
                {
                    Debug.Log("<color=lime>[SUCCESS]</color> Reward claimed successfully!");

                    // سرور تایید کرد! حالا به UI خبر بده انیمیشن رو پخش کنه
                    onSuccess?.Invoke();

                    if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                }
                else
                {
                    Debug.LogError("<color=red>[SERVER ERROR]</color> Reward claim failed.");
                    onError?.Invoke();
                }
            }), requestData);
        }
        catch (Exception e)
        {
            _isProcessing = false;
            Debug.LogError($"<color=red>[CRASH]</color> RPC failed: {e.Message}");
            onError?.Invoke();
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
                Debug.Log("[GoldenPath] Golden Pass Activated Successfully!");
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
