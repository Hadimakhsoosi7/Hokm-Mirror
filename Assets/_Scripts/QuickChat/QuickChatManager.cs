using System;
using UnityEngine;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class QuickChatManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "QuickChat";
    private const string CATEGORY_INVENTORY = "Inventory";
    private const string SUB_CATEGORY_PACKS = "ChatPacks";
    private static readonly HashSet<string> pendingPurchases = new HashSet<string>();
    public static bool IsPurchasePending(string packId) => pendingPurchases.Contains(TetraServer.AccountId + ":" + packId);

    /// <summary>
    /// بررسی می‌کند که آیا کاربر در حال حاضر اشتراک طلایی دارد یا خیر
    /// </summary>
    public static bool IsUserPremium()
    {
        // فقط چک می‌کنیم که کلاً دیتای پروفایل لود شده باشه
        if (TetraServer.ProfileFlexData == null)
            return false;

        // مستقیم مقدار رو می‌خونیم. اگر کلید وجود نداشته باشه، asIntDef صفر برمی‌گردونه
        return TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;
    }

    /// <summary>
    /// بررسی می‌کند که آیا بازیکن حق استفاده از این بسته را دارد یا خیر
    /// </summary>
    public static bool IsPackActive(string packId, bool isPremiumPack)
    {
        string expiryString = TetraServer.ClientFlexData == null ? "" :
            TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][packId].asStringDef("");
        return QuickChatAccessPolicy.IsActive(isPremiumPack, IsUserPremium(), expiryString, TetraServer.ServerTime_utc);
    }

    public static string GetRemainingTimeMinimal(string packId)
    {
        string expiryString = TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][packId].asStringDef("");
        if (string.IsNullOrEmpty(expiryString)) return "";

        if (QuickChatAccessPolicy.TryExpiry(expiryString, out DateTime expiryDate))
        {
            TimeSpan diff = expiryDate - TetraServer.ServerTime_utc;

            if (diff.TotalSeconds <= 0) return "0m";

            // اگر بیشتر از یک روز بود
            if (diff.TotalDays >= 1)
                return $"{(int)diff.TotalDays}d";

            // اگر کمتر از یک روز ولی بیشتر از یک ساعت بود
            if (diff.TotalHours >= 1)
                return $"{(int)diff.TotalHours}h";

            // اگر کمتر از یک ساعت بود (نمایش بر اساس دقیقه)
            return $"{(int)diff.TotalMinutes}m";
        }
        return "";
    }

    public static void BuyChatPack(string packId, Action onSuccess = null, Action<string> onError = null)
    {
        string account = TetraServer.AccountId;
        string purchaseKey = account + ":" + packId;
        if (pendingPurchases.Contains(purchaseKey))
        { onError?.Invoke("درخواست خرید این بسته در حال بررسی است."); return; }
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"<color=red>[ENTITY ERROR]</color> Could not find entity '{ENTITY_NAME}'.");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["PackId"].asString = packId;
        pendingPurchases.Add(purchaseKey);

        try
        {
            entity.RPC("BuyChatPack", (Action<RPCCallBack>)((cb) =>
            {
                if (account != TetraServer.AccountId)
                {
                    pendingPurchases.Remove(purchaseKey);
                    onError?.Invoke("حساب کاربری تغییر کرده است؛ نتیجهٔ خرید را در حساب قبلی بررسی کنید.");
                    return;
                }
                if (cb.Success)
                {
                    try
                    {
                        JObject response = JObject.Parse(cb.Value);
                        string status = response["Status"]?.ToString();

                        if (status == "Success")
                        {
                            string boughtPackId = response["PackId"]?.ToString();
                            string newExpiry = response["ExpiryDate"]?.ToString();

                            if (!string.IsNullOrEmpty(boughtPackId) && !string.IsNullOrEmpty(newExpiry))
                            {
                                if (boughtPackId == "AllPacks_Premium")
                                {
                                    string[] allPacks = { "GeneralMessages", "KalKalMessages", "FriendlyMessages", "HokmBazMessages" };
                                    foreach (string p in allPacks)
                                    {
                                        TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][p].asString = newExpiry;
                                    }
                                }
                                else
                                {
                                    TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][boughtPackId].asString = newExpiry;
                                }
                            }

                            TetraServer.CheckSyncClientFlexData(() =>
                            {
                                pendingPurchases.Remove(purchaseKey);
                                if (account != TetraServer.AccountId)
                                { onError?.Invoke("حساب کاربری تغییر کرده است؛ خرید را در حساب قبلی بررسی کنید."); return; }
                                GameLog.Log("<color=lime>[SUCCESS]</color> Chat Pack bought successfully!");
                                if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                                onSuccess?.Invoke();
                            });
                        }
                        else
                        {
                            pendingPurchases.Remove(purchaseKey);
                            string errorMsg = response["Message"]?.ToString() ?? "خطای نامشخص از سمت سرور.";
                            Debug.LogError($"<color=red>[SERVER ERROR]</color> {errorMsg}");
                            onError?.Invoke(errorMsg);
                        }
                    }
                    catch (Exception ex)
                    {
                        pendingPurchases.Remove(purchaseKey);
                        Debug.LogError($"<color=red>[CRASH]</color> Parse error: {ex.Message}");
                        onError?.Invoke("خطا در پردازش اطلاعات سرور.");
                    }
                }
                else
                {
                    pendingPurchases.Remove(purchaseKey);
                    Debug.LogError($"<color=red>[SERVER ERROR]</color> Connection failed.");
                    onError?.Invoke("قطعی ارتباط با سرور.");
                }
            }), request);
        }
        catch (Exception e)
        {
            pendingPurchases.Remove(purchaseKey);
            Debug.LogError($"<color=red>[CRASH]</color> RPC failed: {e.Message}");
            onError?.Invoke("خطا در ارسال درخواست به سرور.");
        }
    }
}
