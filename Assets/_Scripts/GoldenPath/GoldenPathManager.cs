using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public class GoldenPathManager : MonoBehaviour
{
    public static GoldenPathManager Instance { get; private set; }

    // تنظیمات دقیق بر اساس عکسی که از تترا فرستادید
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "GoldenPath";
    private const string CATEGORY = "GoldenPath";

    public event Action OnDataUpdated;

    // خواندن مستقیم مقادیر از FlexData
    public string CurrentSeason => TetraServer.ClientFlexData[CATEGORY]["SeasonId"].asStringDef("");
    public int HandsWon => TetraServer.ClientFlexData[CATEGORY]["HandsWon"].asIntDef(0);
    public bool IsPremium => TetraServer.ClientFlexData[CATEGORY]["IsPremium"].asInt == 1;

    private string ClaimedFreeStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedFree"].asStringDef(",");
    private string ClaimedPremiumStr => TetraServer.ClientFlexData[CATEGORY]["ClaimedPremium"].asStringDef(",");

    // هر 5 برد مساوی است با یک لول
    public int CurrentLevel => Mathf.FloorToInt(HandsWon / 5f);

    // تعداد بردهای باقیمانده تا لول بعدی (از 0 تا 4)
    public int ProgressToNextLevel => HandsWon % 5;

    private bool _isProcessing;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // تا در زمان تغییر سین از بین نرود
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void Initialize()
    {
        // گوش دادن به تغییرات دیتابیس تترا
        TetraServer.ClientFlexData[CATEGORY].OnChange -= OnFlexDataChanged;
        TetraServer.ClientFlexData[CATEGORY].OnChange += OnFlexDataChanged;

        // آپدیت اولیه UI
        OnDataUpdated?.Invoke();
        Debug.Log($"[GoldenPath] Initialized. Season: {CurrentSeason}, Hands Won: {HandsWon}, Level: {CurrentLevel}");
    }

    private void OnFlexDataChanged(string key, object value, FlexData fd)
    {
        // وقتی هرکدام از مقادیر (برد، خرید پس، کلیم جایزه) در سرور تغییر کرد، UI را باخبر می‌کنیم
        OnDataUpdated?.Invoke();
    }

    // متد چک کردن وضعیت یک جایزه (آیا قبلا دریافت شده یا نه)
    public bool IsRewardClaimed(int level, bool checkPremium)
    {
        string list = checkPremium ? ClaimedPremiumStr : ClaimedFreeStr;
        return list.Contains($",{level},");
    }

    // متد برای دریافت (Claim) کردن جایزه
    public void ClaimReward(int level, bool isPremium)
    {
        // ۱. چک کردن اینکه آیا اصلاً متد صدا زده می‌شود؟
        Debug.Log($"<color=cyan>[STEP 1]</color> Clicked Level: {level}, isPremium: {isPremium}");

        if (_isProcessing)
        {
            Debug.LogWarning("<color=yellow>[STOP]</color> Already processing another request!");
            return;
        }

        // ۲. چک کردن مقادیر محلی
        Debug.Log($"<color=cyan>[STEP 2]</color> CurrentLevel: {CurrentLevel}, HandsWon: {HandsWon}");

        if (level > CurrentLevel)
        {
            Debug.LogError($"<color=red>[LOGIC ERROR]</color> Level {level} is higher than CurrentLevel {CurrentLevel}!");
            return;
        }

        // ۳. پیدا کردن انتیتی
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null)
        {
            Debug.LogError($"<color=red>[ENTITY ERROR]</color> Could not find entity: {ENTITY_NAME} in group: {ENTITY_GROUP}");
            return;
        }
        Debug.Log("<color=green>[STEP 3]</color> Entity found! Sending RPC...");

        _isProcessing = true;

        FlexData requestData = new FlexData();
        requestData["Level"].asInt = level;
        requestData["IsPremium"].asBool = isPremium;

        // ۴. ارسال RPC
        try
        {
            entity.RPC("ClaimGoldenPathReward", (Action<RPCCallBack>)((cb) =>
            {
                _isProcessing = false;
                if (cb.Success && cb.Value == "Success")
                {
                    Debug.Log("<color=lime>[SUCCESS]</color> Reward claimed successfully!");
                    if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                }
                else
                {
                    Debug.LogError($"<color=red>[SERVER ERROR]</color> cb.Value: {cb.Value}, cb.Success: {cb.Success}");
                }
            }), requestData);
        }
        catch (Exception e)
        {
            _isProcessing = false;
            Debug.LogError($"<color=red>[CRASH]</color> RPC failed: {e.Message}");
        }
    }

    // متد برای خرید اشتراک طلایی
    public void BuyGoldenPass()
    {
        if (_isProcessing || IsPremium) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) return;

        _isProcessing = true;

        // فراخوانی RPC
        entity.RPC("BuyGoldenPass", (RPCCallBack cb) =>
        {
            _isProcessing = false;
            if (cb.Success && cb.Value == "Success")
            {
                Debug.Log("[GoldenPath] Golden Pass Activated Successfully!");
                // چون OnChange فایر میشود، UI خودکار آپدیت خواهد شد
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

        // بررسی تمام لول‌هایی که کاربر باز کرده است
        for (int i = 1; i <= currentLevel; i++)
        {
            // اگر جایزه رایگان را نگرفته است
            if (!IsRewardClaimed(i, false)) return true;

            // اگر پس طلایی دارد و جایزه طلایی را نگرفته است
            if (hasPass && !IsRewardClaimed(i, true)) return true;
        }

        return false;
    }
}