using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class SkinManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "SkinShop"; // دقیقاً هم‌نام با فایل سمت سرور

    // دریافت نام اسکینی که در حال حاضر فعال است
    public static string CurrentSkin => TetraServer.ClientFlexData["Inventory"]["SelectedSkin"].asStringDef("Skin_01");

    // چک کردن اینکه آیا کاربر یک اسکین خاص را قبلاً خریده است یا خیر
    public static bool HasSkin(string skinName)
    {
        string ownedSkins = TetraServer.ClientFlexData["Inventory"]["OwnedSkins"].asStringDef("[Skin_01]");
        return ownedSkins.Contains($"[{skinName}]");
    }

    public static void BuySkin(string skinName, Action onSuccess, Action<string> onError)
        => BuySkin(skinName, onSuccess, onError, null, null);

    internal static void BuySkin(string skinName, Action onSuccess, Action<string> onError, int? price, string currency)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[SkinManager] Entity '{ENTITY_NAME}' not found!");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["SkinName"].asString = skinName;

        entity.RPC("BuySkin", (cb) =>
        {
            if (cb.Success)
                ParseResponse(cb.Value, skinName, onSuccess, onError, true, price, currency);
            else
                onError?.Invoke("قطعی ارتباط با سرور.");
        }, request);
    }

    public static void SelectSkin(string skinName, Action onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[SkinManager] Entity '{ENTITY_NAME}' not found!");
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        FlexData request = new FlexData();
        request["SkinName"].asString = skinName;

        entity.RPC("SelectSkin", (cb) =>
        {
            if (cb.Success)
                ParseResponse(cb.Value, skinName, onSuccess, onError, isPurchase: false);
            else
                onError?.Invoke("قطعی ارتباط با سرور.");
        }, request);
    }

    private static void ParseResponse(string jsonResult, string skinName, Action onSuccess, Action<string> onError,
        bool isPurchase, int? price = null, string currency = null)
    {
        try
        {
            JObject response = JObject.Parse(jsonResult);
            string status = response["Status"]?.ToString();

            if (status == "Success")
            {
                AnalyticsManager.Track(isPurchase ? "skin_bought" : "skin_equipped",
                    new { schema_v = 2, category = "skin", item = skinName, price, currency });
                // سینک کردن فلکس‌دیتا برای اطمینان از اعمال تغییرات در کلاینت
                TetraServer.CheckSyncClientFlexData(() =>
                {
                    if (isPurchase)
                    {
                        // اگر خرید بوده، باید موجودی بالای صفحه (سکه و کش) آپدیت شود
                        CurrencyManager.Refresh();
                    }

                    onSuccess?.Invoke();
                });
            }
            else
            {
                string errorMsg = response["Message"]?.ToString() ?? "خطای نامشخص.";
                onError?.Invoke(errorMsg);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SkinManager] Parse error: {ex.Message}");
            onError?.Invoke("خطا در پردازش اطلاعات سرور.");
        }
    }
}
