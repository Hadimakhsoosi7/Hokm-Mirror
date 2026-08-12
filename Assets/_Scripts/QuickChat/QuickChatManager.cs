using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class QuickChatManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "QuickChat";
    private const string CATEGORY_INVENTORY = "Inventory";
    private const string SUB_CATEGORY_PACKS = "ChatPacks";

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
        if (!isPremiumPack) return true;

        if (IsUserPremium()) return true;

        string expiryString = TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][packId].asStringDef("");

        if (string.IsNullOrEmpty(expiryString)) return false;

        try
        {
            DateTime expiryDate = DateTime.Parse(expiryString, null, System.Globalization.DateTimeStyles.RoundtripKind);
            return expiryDate > TetraServer.ServerTime_utc;
        }
        catch (Exception e)
        {
            Debug.LogError($"[QuickChatManager] Error parsing expiry date for {packId}: {e.Message}");
            return false;
        }
    }

    public static string GetRemainingTimeMinimal(string packId)
    {
        string expiryString = TetraServer.ClientFlexData[CATEGORY_INVENTORY][SUB_CATEGORY_PACKS][packId].asStringDef("");
        if (string.IsNullOrEmpty(expiryString)) return "";

        if (DateTime.TryParse(expiryString, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime expiryDate))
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
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"<color=red>[ENTITY ERROR]</color> Could not find entity '{ENTITY_NAME}'.");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["PackId"].asString = packId;

        try
        {
            entity.RPC("BuyChatPack", (Action<RPCCallBack>)((cb) =>
            {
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
                                Debug.Log("<color=lime>[SUCCESS]</color> Chat Pack bought successfully!");
                                if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                                onSuccess?.Invoke();
                            });
                        }
                        else
                        {
                            string errorMsg = response["Message"]?.ToString() ?? "خطای نامشخص از سمت سرور.";
                            Debug.LogError($"<color=red>[SERVER ERROR]</color> {errorMsg}");
                            onError?.Invoke(errorMsg);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"<color=red>[CRASH]</color> Parse error: {ex.Message}");
                        onError?.Invoke("خطا در پردازش اطلاعات سرور.");
                    }
                }
                else
                {
                    Debug.LogError($"<color=red>[SERVER ERROR]</color> Connection failed.");
                    onError?.Invoke("قطعی ارتباط با سرور.");
                }
            }), request);
        }
        catch (Exception e)
        {
            Debug.LogError($"<color=red>[CRASH]</color> RPC failed: {e.Message}");
            onError?.Invoke("خطا در ارسال درخواست به سرور.");
        }
    }
}