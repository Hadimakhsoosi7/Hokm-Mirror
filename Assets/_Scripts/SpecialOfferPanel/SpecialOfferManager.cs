using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Tetra;
using UnityEngine;
using UnityEngine.Networking;

public sealed class SpecialOfferData
{
    public bool isActive;
    public string offerId;
    public string productId;
    public DateTime endTimeUtc;
    public string imageUrl;
    public string buttonText;
    public int rewardCoins;
    public int rewardCash;
    public bool isOneTimePurchase;
    public bool isPurchased;
}

public static class SpecialOfferManager
{
    public const int DefaultRewardCoins = 1000;
    public const int DefaultRewardCash = 2;
    public const bool DefaultIsOneTimePurchase = true;
    private const decimal MinimumAppVersion = 1.75m;

    private const string EntityName = "SpecialOffer";
    private const string EntityGroup = "Manager";
    private const string PurchasedOffersKey = "PurchasedOffers";

    public static SpecialOfferData CachedData { get; private set; }
    public static string OfferId => CachedData?.offerId;
    public static string ProductId => CachedData?.productId;
    public static Sprite CachedSprite { get; private set; }
    public static bool IsPreloaded { get; private set; }

    public static DateTime ServerUtcNow
    {
        get
        {
            DateTime serverTime = TetraServer.ServerTime_utc;
            return serverTime.Kind == DateTimeKind.Utc
                ? serverTime
                : DateTime.SpecifyKind(serverTime, DateTimeKind.Utc);
        }
    }

    public static bool HasActiveOffer
    {
        get
        {
            return CachedData != null &&
                   CachedData.isActive &&
                   !string.IsNullOrWhiteSpace(CachedData.offerId) &&
                   !string.IsNullOrWhiteSpace(CachedData.productId) &&
                   CachedData.endTimeUtc > ServerUtcNow &&
                   CachedSprite != null &&
                   TetraServer.Market.ShopProducts?.Exists(p => p.ProductId == CachedData.productId) == true;
        }
    }

    public static bool HasBeenPurchased
    {
        get
        {
            if (CachedData == null || string.IsNullOrWhiteSpace(CachedData.offerId))
                return false;

            if (CachedData.isPurchased)
                return true;

            try
            {
                return TetraServer.ClientFlexData["SpecialOffer"][PurchasedOffersKey]
                    [CachedData.offerId].asIntDef(0) == 1;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SpecialOfferManager] Could not read offer purchase history: " + exception.Message);
                return true;
            }
        }
    }

    public static bool CanPurchase => HasActiveOffer &&
                                      !ShopManager.IsOneTimeProductOwned(ProductId) &&
                                      (!CachedData.isOneTimePurchase || !HasBeenPurchased);

    public static void MarkPurchasedLocally(string offerId)
    {
        if (string.IsNullOrWhiteSpace(offerId))
            return;

        if (CachedData != null && CachedData.offerId == offerId)
            CachedData.isPurchased = true;

        try
        {
            TetraServer.ClientFlexData["SpecialOffer"][PurchasedOffersKey][offerId].asInt = 1;
            TetraServer.CheckSyncClientFlexData(() =>
            {
                Debug.Log("[SpecialOfferManager] Purchase history synced for offer: " + offerId);
            });
        }
        catch (Exception exception)
        {
            Debug.LogError("[SpecialOfferManager] Could not save offer purchase history: " + exception.Message);
        }
    }

    public static void PreloadSpecialOffer(MonoBehaviour coroutineRunner, Action onComplete)
    {
        IsPreloaded = false;
        CachedData = null;
        CachedSprite = null;

        FetchSpecialOfferConfig(data =>
        {
            CachedData = data;

            if (data == null || !data.isActive || data.endTimeUtc <= ServerUtcNow ||
                string.IsNullOrWhiteSpace(data.imageUrl))
            {
                FinishPreload(onComplete);
                return;
            }

            coroutineRunner.StartCoroutine(DownloadImageCoroutine(data.imageUrl, onComplete));
        });
    }

    public static void FetchSpecialOfferConfig(Action<SpecialOfferData> onConfigLoaded)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(EntityName, EntityGroup);

        if (entity == null)
        {
            Debug.LogWarning($"[SpecialOfferManager] Entity '{EntityGroup}/{EntityName}' was not found.");
            onConfigLoaded?.Invoke(null);
            return;
        }

        entity.Update(() =>
        {
            try
            {
                bool isActive = entity["isPanelActive"].AsBoolDef(false);
                if (!isActive)
                {
                    onConfigLoaded?.Invoke(new SpecialOfferData { isActive = false });
                    return;
                }

                if (!IsAppVersionSupported())
                {
                    onConfigLoaded?.Invoke(new SpecialOfferData { isActive = false });
                    return;
                }

                string rawEndTime = ReadString(entity, "EndTime", "endTime");
                if (!TryParseUtcDateTime(rawEndTime, out DateTime endTimeUtc))
                {
                    Debug.LogError(
                        "[SpecialOfferManager] EndTime is invalid. Use an ISO-8601 UTC value, " +
                        "for example: 2026-09-15T20:30:00Z");
                    onConfigLoaded?.Invoke(null);
                    return;
                }

                string productId = ReadString(entity, "SKU", "sku")?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(productId))
                {
                    Debug.LogError("[SpecialOfferManager] Active offer requires a SKU matching a shop product ID.");
                    onConfigLoaded?.Invoke(null);
                    return;
                }

                string offerId = ReadString(entity, "OfferId", "offerId")?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(offerId))
                {
                    Debug.LogError("[SpecialOfferManager] Active offer requires a unique OfferId.");
                    onConfigLoaded?.Invoke(null);
                    return;
                }

                SpecialOfferData data = new SpecialOfferData
                {
                    isActive = true,
                    offerId = offerId,
                    productId = productId,
                    endTimeUtc = endTimeUtc,
                    imageUrl = ReadString(entity, "Image", "image"),
                    buttonText = ReadPersianLString(entity, "btnText"),
                    rewardCoins = ReadInt(entity, DefaultRewardCoins, "RewardCoins", "rewardCoins", "CoinReward"),
                    rewardCash = ReadInt(entity, DefaultRewardCash, "RewardCash", "rewardCash", "CashReward"),
                    isOneTimePurchase = ReadBool(entity, DefaultIsOneTimePurchase,
                        "IsOneTimePurchase", "isOneTimePurchase", "OneTimePurchase"),
                    isPurchased = false
                };

                onConfigLoaded?.Invoke(data);
            }
            catch (Exception exception)
            {
                Debug.LogError("[SpecialOfferManager] Error reading properties: " + exception.Message);
                onConfigLoaded?.Invoke(null);
            }
        });
    }

    private static IEnumerator DownloadImageCoroutine(string url, Action onComplete)
    {
        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture != null && texture.width > 0 && texture.height > 0)
                {
                    CachedSprite = Sprite.Create(
                        texture,
                        new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f));
                }
            }
            else
            {
                Debug.LogError("[SpecialOfferManager] Image preload failed: " + request.error);
            }
        }

        FinishPreload(onComplete);
    }

    private static void FinishPreload(Action onComplete)
    {
        IsPreloaded = true;
        onComplete?.Invoke();
    }

    private static string ReadString(Entity entity, string primaryName, string fallbackName)
    {
        if (entity.HasProperty(primaryName))
            return entity[primaryName].AsString;

        return entity.HasProperty(fallbackName) ? entity[fallbackName].AsString : string.Empty;
    }

    private static bool IsAppVersionSupported()
    {
        if (!TryReadNumericVersion(Application.version, out decimal current))
        {
            Debug.LogError($"[SpecialOfferManager] Invalid app version '{Application.version}'.");
            return false;
        }

        return current >= MinimumAppVersion;
    }

    private static bool TryReadNumericVersion(string rawVersion, out decimal numericVersion)
    {
        numericVersion = 0m;
        if (string.IsNullOrWhiteSpace(rawVersion))
            return false;

        string[] parts = rawVersion.Trim().Split('.');
        if (parts.Length < 2 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out _))
            return false;

        for (int i = 2; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                return false;
        }

        return decimal.TryParse(
            parts[0] + "." + parts[1],
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out numericVersion);
    }

    private static string ReadPersianLString(Entity entity, string propertyName)
    {
        if (!entity.HasProperty(propertyName))
            return string.Empty;

        string rawValue = entity[propertyName].AsString;
        if (string.IsNullOrWhiteSpace(rawValue))
            return string.Empty;

        try
        {
            Dictionary<string, string> values =
                JsonConvert.DeserializeObject<Dictionary<string, string>>(rawValue);

            return values != null && values.TryGetValue("Fa", out string persianText)
                ? persianText ?? string.Empty
                : string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogError($"[SpecialOfferManager] Invalid LString in {propertyName}: {exception.Message}");
            return string.Empty;
        }
    }

    private static int ReadInt(Entity entity, int fallback, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (!entity.HasProperty(propertyName))
                continue;

            try
            {
                return entity[propertyName].AsInt;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SpecialOfferManager] Invalid integer in {propertyName}: {exception.Message}");
                return fallback;
            }
        }

        return fallback;
    }

    private static bool ReadBool(Entity entity, bool fallback, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (!entity.HasProperty(propertyName))
                continue;

            try
            {
                return entity[propertyName].AsBool;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SpecialOfferManager] Invalid boolean in {propertyName}: {exception.Message}");
                return fallback;
            }
        }

        return fallback;
    }

    private static bool TryParseUtcDateTime(string rawValue, out DateTime utcDateTime)
    {
        return DateTime.TryParse(
            rawValue,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out utcDateTime);
    }
}
