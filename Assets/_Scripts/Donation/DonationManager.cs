using System;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public static class DonationManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Donation";

    public const string RecipientDailyLimitReachedErrorCode = "RecipientDailyLimitReached";

    // متد اول: دریافت اطلاعات بسته‌ها و موجودی از سرور
    public static void GetDonationInfo(Action<JObject> onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        entity.RPC("GetDonationInfo", (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["Status"]?.ToString() == "Success")
                        onSuccess?.Invoke(json);
                    else
                        onError?.Invoke("خطا در دریافت اطلاعات سرور");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[DonationManager] Parse error: {ex.Message}");
                    onError?.Invoke("خطا در خواندن اطلاعات سرور.");
                }
            }
            else
            {
                onError?.Invoke("ارتباط با سرور قطع شد.");
            }
        });
    }

    // متد دوم: ارسال درخواست اهدای سکه
    public static void SendCoin(
        string targetAccountId,
        int packageId,
        Action<int, int> onSuccess,
        Action<string, string, int> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[DonationManager] Entity Donation not found!");
            onError?.Invoke(string.Empty, "خطا در ارتباط با سرور.", 0);
            return;
        }

        FlexData requestData = new FlexData();
        requestData["TargetAccountId"].asString = targetAccountId;
        requestData["PackageId"].asInt = packageId;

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
                        int newBalance = responseJson["NewBalance"]?.ToObject<int>() ?? 0;
                        int remainingQuota = responseJson["RemainingDailyQuota"]?.ToObject<int>() ?? 0;

                        CurrencyManager.Refresh(() =>
                        {
                            AnalyticsManager.Track("gift_action", new { schema_v = 2, action = "send", kind = "coin", result = "success" });
                            onSuccess?.Invoke(newBalance, remainingQuota);
                        });
                    }
                    else
                    {
                        string errorCode = responseJson["ErrorCode"]?.ToString() ?? string.Empty;
                        string errorMsg = responseJson["Message"]?.ToString() ?? "خطای نامشخص سرور.";
                        int remainingRecipientQuota = responseJson["RemainingRecipientQuota"]?.ToObject<int>() ?? 0;
                        onError?.Invoke(errorCode, errorMsg, remainingRecipientQuota);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[DonationManager] Parse error: {ex.Message}");
                    onError?.Invoke(string.Empty, "خطا در خواندن اطلاعات سرور.", 0);
                }
            }
            else
            {
                onError?.Invoke(string.Empty, "ارتباط با سرور قطع شد.", 0);
            }
        };

        entity.RPC("SendCoin", callback, requestData);
    }

    public static void ClaimGift(string giftId, Action<int> onSuccess, Action<string> onError)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Donation, ServerEntities.Manager);
        if (entity == null) return;

        FlexData req = new FlexData();
        req["GiftId"].asString = giftId;

        entity.RPC("ClaimGift", (cb) =>
        {
            if (cb.Success)
            {
                try
                {
                    JObject res = JObject.Parse(cb.Value);
                    if (res["Status"]?.ToString() == "Success")
                    {
                        int claimedAmount = res["Amount"].ToObject<int>();
                        if (claimedAmount > 0) PlayerEngagementAnalytics.ExpectWallet("gift", claimedAmount);
                        AnalyticsManager.Track("gift_action", new { schema_v = 2, action = "claim", kind = "coin", result = "success", quantity = claimedAmount });
                        CurrencyManager.Refresh(() => onSuccess?.Invoke(claimedAmount));
                    }
                    else
                    {
                        onError?.Invoke(res["Message"]?.ToString());
                    }
                }
                catch { onError?.Invoke("خطای سرور."); }
            }
            else onError?.Invoke("ارتباط قطع شد.");
        }, req);
    }
}
