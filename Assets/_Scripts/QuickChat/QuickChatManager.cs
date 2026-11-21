using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Data;
using UnityEngine;

public static class QuickChatManager
{
    private const double SecureVersion = 1.81;
    private const string EntityGroup = "Manager";
    private const string EntityName = "QuickChat";
    private static readonly HashSet<string> pendingPurchases = new HashSet<string>();
    private static Dictionary<string, DateTime> packExpiries = new Dictionary<string, DateTime>();
    private static string loadedAccount;
    private static int loginGeneration;
    public static bool IsLoading { get; private set; }

    public static event Action OnPacksUpdated;

    public static bool UsesServerSnapshot { get; } =
        double.TryParse(Application.version, NumberStyles.Float, CultureInfo.InvariantCulture, out double version) &&
        version >= SecureVersion;

    public static bool IsLoaded => !UsesServerSnapshot ||
        (loadedAccount != null && loadedAccount == TetraServer.AccountId);

    public static bool IsPurchasePending(string packId) =>
        pendingPurchases.Contains(PurchaseKey(packId));

    private static string PurchaseKey(string packId) =>
        loginGeneration + ":" + TetraServer.AccountId + ":" + packId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterLogin()
    {
        if (!UsesServerSnapshot) return;
        TetraServer.OnLoginToServer -= OnLogin;
        TetraServer.OnLoginToServer += OnLogin;
    }

    private static void OnLogin()
    {
        loginGeneration++;
        loadedAccount = null;
        // Tetra initialized its clock from the login response before raising this event.
        ServerClock.Anchor(TetraServer.ServerTime_utc);
        LoadPacksAtLogin();
    }

    public static bool IsUserPremium() =>
        TetraServer.ProfileFlexData?["GoldenPath"]["IsPremium"].asIntDef(0) == 1;

    public static bool IsPackActive(string packId, bool isPremiumPack)
    {
        if (!isPremiumPack || IsUserPremium()) return true;
        return TryGetPackTime(packId, out DateTime expiry, out DateTime now) && expiry > now;
    }

    private static bool TryGetPackTime(string packId, out DateTime expiry, out DateTime now)
    {
        expiry = now = default;
        if (!UsesServerSnapshot)
        {
            if (!TetraServer.IsOnline) return false;
            now = TetraServer.ServerTime_utc;
            string value = TetraServer.ClientFlexData?["Inventory"]["ChatPacks"][packId].asStringDef("");
            return QuickChatAccessPolicy.TryExpiry(value, out expiry);
        }

        return IsLoaded && packExpiries.TryGetValue(packId, out expiry) &&
            ServerClock.TryGetUtcNow(out now);
    }

    public static string GetRemainingTimeMinimal(string packId)
    {
        if (!TryGetPackTime(packId, out DateTime expiry, out DateTime now)) return "";
        TimeSpan remaining = expiry - now;
        if (remaining.Days > 0) return $"{remaining.Days}d {remaining.Hours}h";
        if (remaining.Hours > 0) return $"{remaining.Hours}h {remaining.Minutes}m";
        return $"{Math.Max(0, remaining.Minutes)}m";
    }

    private static void LoadPacksAtLogin()
    {
        Entity entity = TetraServer.EntityManager.GetEntity(EntityName, EntityGroup);
        IsLoading = entity != null;
        if (entity == null)
        {
            OnPacksUpdated?.Invoke();
            return;
        }

        int generation = loginGeneration;
        string account = TetraServer.AccountId;
        try
        {
            entity.RPC("GetChatPacks", (RPCCallBack callback) =>
            {
                if (generation != loginGeneration || account != TetraServer.AccountId) return;
                IsLoading = false;
                if (callback.Success)
                {
                    try { ApplySnapshot(ParseResponse(callback.Value), account); }
                    catch (Exception ex) { Debug.LogWarning($"[QuickChat] Invalid pack state: {ex.Message}"); }
                }
                OnPacksUpdated?.Invoke();
            });
        }
        catch (Exception ex)
        {
            IsLoading = false;
            Debug.LogWarning($"[QuickChat] Could not request pack state: {ex.Message}");
            OnPacksUpdated?.Invoke();
        }
    }

    private static JObject ParseResponse(string value)
    {
        using var reader = new JsonTextReader(new System.IO.StringReader(value));
        reader.DateParseHandling = DateParseHandling.None;
        return JObject.Load(reader);
    }

    private static void ApplySnapshot(JObject state, string account)
    {
        if (string.IsNullOrEmpty(account) || state["Status"]?.ToString() != "Success" ||
            state["Packs"] is not JObject packs)
            return;

        var expiries = new Dictionary<string, DateTime>();
        foreach (var pack in packs)
        {
            if (QuickChatAccessPolicy.TryExpiry(pack.Value.ToString(), out DateTime expiry))
                expiries[pack.Key] = expiry;
        }

        packExpiries = expiries;
        loadedAccount = account;
    }

    public static void BuyChatPack(string packId, Action onSuccess = null, Action<string> onError = null)
    {
        string account = TetraServer.AccountId;
        string purchaseKey = PurchaseKey(packId);
        if (!IsLoaded)
        {
            onError?.Invoke("وضعیت پک‌ها در این ورود دریافت نشده است.");
            return;
        }

        Entity entity = TetraServer.EntityManager.GetEntity(EntityName, EntityGroup);
        if (entity == null || !TetraServer.IsOnline)
        {
            onError?.Invoke("ارتباط با سرور برقرار نیست.");
            return;
        }
        if (!pendingPurchases.Add(purchaseKey))
        {
            onError?.Invoke("درخواست خرید این پک در حال بررسی است.");
            return;
        }

        bool secure = UsesServerSnapshot;
        int generation = loginGeneration;
        var request = new FlexData();
        request["PackId"].asString = packId;

        try
        {
            entity.RPC("BuyChatPack", (RPCCallBack callback) =>
            {
                pendingPurchases.Remove(purchaseKey);
                if (generation != loginGeneration || account != TetraServer.AccountId)
                {
                    onError?.Invoke("حساب یا نشست شما تغییر کرده است. وضعیت خرید را دوباره بررسی کنید.");
                    return;
                }

                if (!callback.Success)
                {
                    onError?.Invoke("ارتباط با سرور قطع شد. وضعیت خرید را دوباره بررسی کنید.");
                    return;
                }

                JObject response;
                try { response = ParseResponse(callback.Value); }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[QuickChat] Invalid purchase response: {ex.Message}");
                    onError?.Invoke("پاسخ خرید قابل خواندن نیست. وضعیت خرید را دوباره بررسی کنید.");
                    return;
                }

                if (response["Status"]?.ToString() != "Success")
                {
                    onError?.Invoke(response["Message"]?.ToString() ?? "خرید پک انجام نشد.");
                    return;
                }

                void CompletePurchase()
                {
                    if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                    onSuccess?.Invoke();
                }

                if (secure)
                {
                    string boughtPackId = response["PackId"]?.ToString();
                    if (!QuickChatAccessPolicy.TryExpiry(response["ExpiryDate"]?.ToString(), out DateTime expiry))
                    {
                        onError?.Invoke("وضعیت خرید در ورود بعدی به‌روز می‌شود.");
                        return;
                    }
                    if (boughtPackId == packId)
                        packExpiries[packId] = expiry;
                    else if (boughtPackId == "AllPacks_Premium" && response["GrantedPacks"] is JArray granted)
                    {
                        foreach (string id in granted.Values<string>())
                        {
                            if (!string.IsNullOrEmpty(id) &&
                                (!packExpiries.TryGetValue(id, out DateTime current) || expiry > current))
                                packExpiries[id] = expiry;
                        }
                    }
                    else
                    {
                        onError?.Invoke("وضعیت خرید در ورود بعدی به‌روز می‌شود.");
                        return;
                    }
                    OnPacksUpdated?.Invoke();
                    onSuccess?.Invoke();
                }
                else
                {
                    string boughtPackId = response["PackId"]?.ToString();
                    string expiry = response["ExpiryDate"]?.ToString();
                    if (!string.IsNullOrEmpty(expiry))
                    {
                        var packs = TetraServer.ClientFlexData["Inventory"]["ChatPacks"];
                        if (boughtPackId == "AllPacks_Premium")
                        {
                            foreach (string id in new[] { "GeneralMessages", "KalKalMessages", "FriendlyMessages", "HokmBazMessages" })
                                packs[id].asString = expiry;
                        }
                        else if (!string.IsNullOrEmpty(boughtPackId))
                            packs[boughtPackId].asString = expiry;
                    }
                    TetraServer.CheckSyncClientFlexData(CompletePurchase);
                }
            }, request);
        }
        catch (Exception ex)
        {
            pendingPurchases.Remove(purchaseKey);
            Debug.LogWarning($"[QuickChat] Could not buy pack: {ex.Message}");
            onError?.Invoke("ارتباط با سرور برقرار نیست.");
        }
    }
}
