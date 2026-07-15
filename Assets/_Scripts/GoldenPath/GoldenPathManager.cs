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

    public event Action OnDataUpdated;

    public string CurrentSeason => TetraServer.ClientFlexData[CATEGORY]["SeasonId"].asStringDef("");
    public int HandsWon => TetraServer.ClientFlexData[CATEGORY]["HandsWon"].asIntDef(0);
    public bool IsPremium => TetraServer.ProfileFlexData[CATEGORY]["IsPremium"].asInt == 1;

    private string ClaimedFreeStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedFree"].asStringDef(",");
    private string ClaimedPremiumStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedPremium"].asStringDef(",");

    public int CurrentLevel => Mathf.FloorToInt(HandsWon / 2f);

    public int ProgressToNextLevel => HandsWon % 2;

    private bool _isProcessing;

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
                    Debug.LogError($"<color=red>[SERVER ERROR]</color> cb.Value: {cb.Value}");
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
                Debug.LogError($"[GoldenPath] Failed to buy pass: {cb.Value}");
            }
        });
    }

    public bool HasAnyUnclaimedReward()
    {
        int currentLevel = CurrentLevel;
        if (currentLevel == 0) return false;

        bool hasPass = IsPremium;

        for (int i = 1; i <= currentLevel; i++)
        {
            if (!IsRewardClaimed(i, false)) return true;

            if (hasPass && !IsRewardClaimed(i, true)) return true;
        }

        return false;
    }
}