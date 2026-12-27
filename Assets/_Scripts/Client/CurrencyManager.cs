using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class CurrencyManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Economy";

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    // 🔥 متغیرهای کَش برای محافظت در برابر باگ خالی شدن موقت دیتای سرور 🔥
    private static int _cachedCoin = 0;
    private static int _cachedCash = 0;
    private static FlexData observedResource;
    private static string cachedAccountId;

    private static FlexData BindResource()
    {
        string account = TetraServer.AccountId;
        if (!string.IsNullOrEmpty(account) && account != cachedAccountId)
        {
            cachedAccountId = account;
            _cachedCoin = _cachedCash = 0;
        }
        var resource = TetraServer.ClientFlexData["Resource"];
        if (!ReferenceEquals(resource, observedResource))
        {
            if (observedResource != null) observedResource.OnChange -= HandleResourceChange;
            observedResource = resource;
            observedResource.OnChange += HandleResourceChange;
        }
        return resource;
    }

    public static int Coin
    {
        get
        {
            // به جای 0 از 1- استفاده می‌کنیم. اگر دیتا موقتا در دسترس نبود 1- می‌دهد و ما متوجه قطعی موقت می‌شویم
            int val = BindResource()["Coin"].asIntDef(-1);

            // اگر عدد معتبر بود (صفر یا بیشتر) کَش را آپدیت کن
            if (val >= 0)
            {
                _cachedCoin = val;
            }

            return _cachedCoin; // همیشه آخرین عدد معتبر را برمی‌گرداند
        }
    }

    public static int Cash
    {
        get
        {
            int val = BindResource()["Cash"].asIntDef(-1);
            if (val >= 0)
            {
                _cachedCash = val;
            }
            return _cachedCash;
        }
    }

    public static void Init()
    {
        BindResource();
        if (IsInitialized) return;
        TetraServer.OnLoginToServer += HandleLogin;

        IsInitialized = true;
        WebPurchaseClaimer.Ensure();
        GameLog.Log("[CurrencyManager] Initialized and listening to Resource changes.");

        CallLoginOrRegisterRPC();
    }

    private static void HandleLogin()
    {
        BindResource();
        CallLoginOrRegisterRPC();
    }

    private static void CallLoginOrRegisterRPC()
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[CurrencyManager] Entity '{ENTITY_NAME}' in group '{ENTITY_GROUP}' not found! Cannot call LoginOrRegister.");
            return;
        }

        entity.RPC("LoginOrRegister", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                GameLog.Log("[CurrencyManager] LoginOrRegister RPC successful.");
                Refresh();
                WebPurchaseClaimer.ClaimAfterLogin();
                if (ProgressManager.UsesAccountProgression)
                    ProgressManager.Refresh(ProfileManager.SyncPublicProfile);
            }
            else
            {
                Debug.LogError("[CurrencyManager] LoginOrRegister RPC failed.");
            }
        });
    }

    private static void HandleResourceChange(string key, object value, FlexData fd)
    {
        if (fd == null) return;

        // در اینجا هم چک می‌کنیم که مقادیر نامعتبرِ حین سینک به UI ارسال نشوند
        if (key == "Coin")
        {
            // Tetra bubbles events with fd = Resource, not the changed leaf.
            int val = TetraServer.ClientFlexData["Resource"]["Coin"].asIntDef(-1);
            if (val >= 0)
            {
                _cachedCoin = val;
                OnCoinChanged?.Invoke(_cachedCoin);
            }
        }
        else if (key == "Cash")
        {
            int val = TetraServer.ClientFlexData["Resource"]["Cash"].asIntDef(-1);
            if (val >= 0)
            {
                _cachedCash = val;
                OnCashChanged?.Invoke(_cachedCash);
            }
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        BindResource();
        TetraServer.CheckSyncClientFlexData(() =>
        {
            BindResource();
            // حالا با خیال راحت این رویدادها صدا زده می‌شوند، چون پراپرتی‌های بالا از باگ صفر شدن جلوگیری می‌کنند
            OnCoinChanged?.Invoke(Coin);
            OnCashChanged?.Invoke(Cash);
            onComplete?.Invoke();
        });
    }

    private const float WEB_CLAIM_COOLDOWN = 5f;
    private static float _lastWebClaimTime = -999f;

    // Delivers website (webshop) purchases queued on the server in Shop.ToClaim.
    // LoginOrRegister also claims them; this covers returning to the app after paying in the browser.
    // Delivered rewards appear in ClientFlexData.Shop.Rewards; WebPurchaseClaimer shows them in the reward panel.
    public static void ClaimWebPurchases(bool force = false)
    {
        if (!force && Time.realtimeSinceStartup - _lastWebClaimTime < WEB_CLAIM_COOLDOWN) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) return;

        _lastWebClaimTime = Time.realtimeSinceStartup;
        entity.RPC("SyncWebPurchases", (RPCCallBack cb) =>
        {
            if (!cb.Success)
            {
                GameLog.LogWarning("[CurrencyManager] SyncWebPurchases failed.");
                return;
            }
            Refresh();
        });
    }

    // Re-renders the header, e.g. when rewards waiting in the reward panel change.
    public static void NotifyDisplayChanged()
    {
        OnCoinChanged?.Invoke(Coin);
        OnCashChanged?.Invoke(Cash);
    }

    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;

    public static void ExchangeCashForCoin(int cashToSpend, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[CurrencyManager] Entity Economy not found!");
            onError?.Invoke("Server connection error.");
            return;
        }

        FlexData requestData = new FlexData();
        requestData["CashToSpend"].asInt = cashToSpend;

        Action<RPCCallBack> callback = (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    JObject responseJson = JObject.Parse(cb.Value);
                    string status = responseJson["Status"]?.ToString();

                    if (status == "Success")
                    {
                        int coinsAdded = responseJson["CoinsAdded"]?.ToObject<int>() ?? 0;
                        if (coinsAdded > 0 && cashToSpend > 0)
                            PlayerEngagementAnalytics.ExpectWallet("exchange", coinsAdded, -cashToSpend);
                        GameLog.Log($"[CurrencyManager] Exchange successful. Coins received: {coinsAdded}");
                        AnalyticsManager.Track("currency_exchange", new { schema_v = 2, cash = cashToSpend, coins = coinsAdded,
                            origin = "unknown", trigger = "unknown" });

                        Refresh(() => onSuccess?.Invoke());
                    }
                    else
                    {
                        string errorMsg = responseJson["Message"]?.ToString() ?? "Unknown server error.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CurrencyManager] Error parsing server response: {ex.Message}");
                    onError?.Invoke("Data parse error.");
                }
            }
            else
            {
                onError?.Invoke("Server timeout or disconnect.");
            }
        };

        entity.RPC("ExchangeCashForCoin", callback, requestData);
    }

    public static void BuyCoinPackage(int packageId, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[CurrencyManager] Entity Economy not found!");
            onError?.Invoke("Server connection error.");
            return;
        }

        FlexData requestData = new FlexData();
        requestData["PackageId"].asInt = packageId;

        Action<RPCCallBack> callback = (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    Newtonsoft.Json.Linq.JObject responseJson = Newtonsoft.Json.Linq.JObject.Parse(cb.Value);
                    string status = responseJson["Status"]?.ToString();

                    if (status == "Success")
                    {
                        int coinsAdded = responseJson["CoinsAdded"]?.ToObject<int>() ?? 0;
                        if (coinsAdded > 0) PlayerEngagementAnalytics.ExpectWallet("purchase", coinsAdded);
                        GameLog.Log($"[CurrencyManager] Package bought successfully. Coins received: {coinsAdded}");
                        AnalyticsManager.Track("coin_package_bought", new { schema_v = 2, package = packageId, coins = coinsAdded,
                            origin = "shop", trigger = "manual" });

                        Refresh(() => onSuccess?.Invoke());
                    }
                    else
                    {
                        string errorMsg = responseJson["Message"]?.ToString() ?? "Unknown server error.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[CurrencyManager] Error parsing server response: {ex.Message}");
                    onError?.Invoke("Data parse error.");
                }
            }
            else
            {
                onError?.Invoke("Server timeout or disconnect.");
            }
        };

        entity.RPC("BuyCoinPackage", callback, requestData);
    }
}
