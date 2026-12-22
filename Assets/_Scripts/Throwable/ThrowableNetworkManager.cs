using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using UnityEngine;

public static class ThrowableNetworkManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "ThrowableManager";

    public sealed class Offer
    {
        public int coinCost;
        public int cashCost;
        public bool available;
        public bool unlocked;
        public int palaceItemId;
        public int requiredLevel;
        public int currentLevel;
    }

    public static bool IsLegacyItem(string itemId)
    {
        return itemId == "Tomato" || itemId == "Egg" || itemId == "Heart" || itemId == "Kiss" ||
            itemId == "Hammer" || itemId == "Cola" || itemId == "Flower";
    }

    public static void FetchThrowableCatalog(Action<Dictionary<string, Offer>> onLoaded, Action<string> onError)
    {
        var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) { onError?.Invoke("خطا در ارتباط با سرور."); return; }
        try
        {
            entity.RPC("GetThrowablePrices", (Action<RPCCallBack>)(cb =>
            {
                Dictionary<string, Offer> offers;
                try
                {
                    if (!cb.Success) throw new InvalidOperationException("خطا در دریافت پرتاب‌کردنی‌ها.");
                    var response = JObject.Parse(cb.Value);
                    if ((string)response["Status"] != "Success")
                        throw new InvalidOperationException((string)response["Message"] ?? "خطا در دریافت پرتاب‌کردنی‌ها.");
                    offers = ParseCatalog(response);
                }
                catch (Exception error) { onError?.Invoke(error.Message); return; }
                onLoaded?.Invoke(offers);
            }), new FlexData());
        }
        catch (Exception) { onError?.Invoke("خطا در دریافت پرتاب‌کردنی‌ها."); }
    }

    internal static Dictionary<string, Offer> ParseCatalog(JObject response)
    {
        var prices = JObject.Parse((string)response["Prices"] ?? "{}");
        var availability = response["Availability"] as JObject;
        var result = new Dictionary<string, Offer>();
        foreach (var price in prices)
        {
            var costs = price.Value as JArray;
            if (costs == null || costs.Count != 2 || (int)costs[0] < 0 || (int)costs[1] < 0) continue;
            var state = availability?[price.Key] as JObject;
            bool legacy = IsLegacyItem(price.Key);
            result[price.Key] = new Offer {
                coinCost = (int)costs[0], cashCost = (int)costs[1],
                available = (bool?)state?["Available"] ?? legacy,
                unlocked = (bool?)state?["Unlocked"] ?? legacy,
                palaceItemId = (int?)state?["PalaceItemId"] ?? 0,
                requiredLevel = (int?)state?["RequiredLevel"] ?? 0,
                currentLevel = (int?)state?["CurrentLevel"] ?? 0
            };
        }
        return result;
    }

    public static void BuyAndThrowItem(string itemId, int targetSeatIndex, string sessionId,
        int targetPlayerIndex, string requestId, Action<string> onApproved, Action<string, bool> onError, string contentId = "")
    {
        var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) { onError?.Invoke("خطا در ارتباط با سرور.", true); return; }
        var request = new FlexData();
        request["ItemId"].asString = itemId;
        request["TargetSeatIndex"].asInt = targetSeatIndex;
        request["SessionId"].asString = sessionId;
        request["TargetPlayerIndex"].asInt = targetPlayerIndex;
        request["RequestId"].asString = requestId;
        request["ContentId"].asString = contentId ?? "";
        try
        {
            entity.RPC("ThrowItemRequest", (Action<RPCCallBack>)(cb =>
            {
                string receipt;
                try
                {
                    if (!cb.Success)
                    {
                        onError?.Invoke("قطعی ارتباط با سرور؛ می‌توانید دوباره امتحان کنید.", true);
                        return;
                    }
                    var response = JObject.Parse(cb.Value);
                    if ((string)response["Status"] != "Success")
                    {
                        onError?.Invoke((string)response["Message"] ?? "پرتاب تأیید نشد.", false);
                        return;
                    }
                    receipt = (string)response["ReceiptId"];
                    if (string.IsNullOrEmpty(receipt) || receipt != requestId)
                        throw new InvalidOperationException("سرور پرتاب‌کردنی‌ها نیاز به به‌روزرسانی دارد.");
                    if (!string.IsNullOrEmpty(contentId) && (string)response["ContentId"] != contentId)
                        throw new InvalidOperationException("سرور پرتاب‌کردنی‌ها نیاز به به‌روزرسانی دارد.");
                }
                catch (Exception error) { onError?.Invoke(error.Message, true); return; }

                onApproved?.Invoke(receipt);
                // Approval must not wait for a separate wallet synchronization callback.
                try
                {
                    TetraServer.CheckSyncClientFlexData(() =>
                    {
                        if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
                    });
                }
                catch (Exception error) { Debug.LogWarning("Throwable wallet refresh: " + error.Message); }
            }), request);
        }
        catch (Exception) { onError?.Invoke("خطا در ارسال درخواست پرتاب.", true); }
    }

    public static void VerifyThrowable(string senderAccountId, string sessionId, int targetPlayerIndex,
        string itemId, string receiptId, Action<bool> onVerified)
    {
        VerifyThrowableContent(senderAccountId, sessionId, targetPlayerIndex, itemId, receiptId,
            (approved, contentId) => onVerified?.Invoke(approved));
    }

    public static void VerifyThrowableContent(string senderAccountId, string sessionId, int targetPlayerIndex,
        string itemId, string receiptId, Action<bool, string> onVerified)
    {
        var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null) { onVerified?.Invoke(false, ""); return; }
        var request = new FlexData();
        request["SenderAccountId"].asString = senderAccountId;
        request["SessionId"].asString = sessionId;
        request["TargetPlayerIndex"].asInt = targetPlayerIndex;
        request["ItemId"].asString = itemId;
        request["ReceiptId"].asString = receiptId;
        try
        {
            entity.RPC("VerifyThrowable", (Action<RPCCallBack>)(cb =>
            {
                bool approved = false;
                string contentId = "";
                if (cb.Success)
                {
                    try
                    {
                        var result = JObject.Parse(cb.Value);
                        approved = (string)result["Status"] == "Success" && (string)result["ReceiptId"] == receiptId;
                        if (approved) contentId = (string)result["ContentId"] ?? "";
                    }
                    catch (Exception) { }
                }
                onVerified?.Invoke(approved, contentId);
            }), request);
        }
        catch (Exception) { onVerified?.Invoke(false, ""); }
    }
}
