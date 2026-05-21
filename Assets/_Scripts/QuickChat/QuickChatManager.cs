using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class QuickChatManager
{
    // دقیقاً طبق عکسی که فرستادی تنظیم شد
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "QuickChat";

    /// <summary>
    /// بررسی می‌کند که آیا بازیکن حق استفاده از این بسته را دارد یا خیر
    /// </summary>
    public static bool IsPackActive(string packId, bool isPremium)
    {
        // اگر بسته رایگان است، همیشه فعال است
        if (!isPremium) return true;

        // خواندن تاریخ انقضا از فلکس دیتای کاربر
        string expiryString = TetraServer.ClientFlexData["Inventory"]["ChatPacks"][packId].asStringDef("");

        if (string.IsNullOrEmpty(expiryString)) return false;

        try
        {
            // پارس کردن تاریخ با فرمت ISO 8601
            DateTime expiryDate = DateTime.Parse(expiryString, null, System.Globalization.DateTimeStyles.RoundtripKind);

            // اگر تاریخ انقضا از زمان فعلی سرور بزرگتر باشد، یعنی هنوز فعال است
            return expiryDate > TetraServer.ServerTime_utc;
        }
        catch (Exception e)
        {
            Debug.LogError($"[QuickChatManager] Error parsing expiry date for {packId}: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// دریافت تعداد روزهای باقیمانده از اشتراک (برای نمایش روی دکمه‌های UI)
    /// </summary>
    public static int GetRemainingDays(string packId)
    {
        string expiryString = TetraServer.ClientFlexData["Inventory"]["ChatPacks"][packId].asStringDef("");
        if (string.IsNullOrEmpty(expiryString)) return 0;

        if (DateTime.TryParse(expiryString, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime expiryDate))
        {
            TimeSpan diff = expiryDate - TetraServer.ServerTime_utc;
            return diff.Days > 0 ? diff.Days : 0;
        }
        return 0;
    }

    /// <summary>
    /// ارسال درخواست خرید بسته به سرور
    /// </summary>
    public static void BuyChatPack(string packId, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[QuickChatManager] Entity '{ENTITY_NAME}' not found!");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["PackId"].asString = packId;

        // فراخوانی متد BuyChatPack در سرور (که در پیام قبلی نوشتیم)
        entity.RPC("BuyChatPack", (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    JObject response = JObject.Parse(cb.Value);
                    string status = response["Status"]?.ToString();

                    if (status == "Success")
                    {
                        // همگام‌سازی فلکس‌دیتا تا مطمئن شویم تاریخ انقضا و موجودی جدید به کلاینت رسیده است
                        TetraServer.CheckSyncClientFlexData(() =>
                        {
                            // رفرش کردن UI سکه‌ها (چون پول کسر شده)
                            CurrencyManager.Refresh();

                            // اجرای عملیات موفقیت‌آمیز (مثل باز کردن قفل دکمه‌ها در UI)
                            onSuccess?.Invoke();
                        });
                    }
                    else
                    {
                        string errorMsg = response["Message"]?.ToString() ?? "خطای نامشخص از سمت سرور.";
                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[QuickChatManager] Parse error: {ex.Message}");
                    onError?.Invoke("خطا در پردازش اطلاعات سرور.");
                }
            }
            else
            {
                onError?.Invoke("قطعی ارتباط با سرور.");
            }
        }, request);
    }
}