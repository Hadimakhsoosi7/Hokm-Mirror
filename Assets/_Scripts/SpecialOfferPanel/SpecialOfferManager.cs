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
    public DateTime startTimeUtc;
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
    private static int preloadRequest;

    public static bool UsesCampaigns
    {
        get
        {
#if HOKMBAZ_SPECIAL_OFFERS_V2
            return true;
#else
            return false;
#endif
        }
    }

    public static SpecialOfferData CachedData { get; private set; }
    public static string OfferId => CachedData?.offerId;
    public static string ProductId => CachedData?.productId;
    public static Sprite CachedSprite { get; private set; }
    public static bool IsPreloaded { get; private set; }

    public static void CancelPendingCampaignPreload()
    {
        if (UsesCampaigns) ++preloadRequest;
    }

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
                   (!UsesCampaigns || CachedData.startTimeUtc <= ServerUtcNow) &&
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

    private static bool HasPurchasedOffer(string offerId)
    {
        if (CachedData != null && CachedData.offerId == offerId && CachedData.isPurchased) return true;
        try { return TetraServer.ClientFlexData["SpecialOffer"][PurchasedOffersKey][offerId].asIntDef(0) == 1; }
        catch { return true; }
    }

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
        int request = ++preloadRequest;
        var previousData = CachedData;
        var previousSprite = CachedSprite;
        IsPreloaded = false;
        if (!UsesCampaigns) { CachedData = null; CachedSprite = null; }

        FetchSpecialOfferConfig(data =>
        {
            if (request != preloadRequest || coroutineRunner == null) { onComplete?.Invoke(); return; }
            if (data == null || !data.isActive || data.endTimeUtc <= ServerUtcNow ||
                string.IsNullOrWhiteSpace(data.imageUrl))
            {
                CachedData = data;
                CachedSprite = null;
                if (UsesCampaigns && previousSprite != null)
                {
                    UnityEngine.Object.Destroy(previousSprite.texture);
                    UnityEngine.Object.Destroy(previousSprite);
                }
                FinishPreload(onComplete);
                return;
            }

            if (UsesCampaigns && previousSprite != null && previousData?.imageUrl == data.imageUrl)
            {
                CachedData = data;
                CachedSprite = previousSprite;
                FinishPreload(onComplete);
                return;
            }

            if (!UsesCampaigns) CachedData = data;
            coroutineRunner.StartCoroutine(DownloadImageCoroutine(data, request, previousSprite, onComplete));
        });
    }

    public static void FetchSpecialOfferConfig(Action<SpecialOfferData> onConfigLoaded)
    {
        if (UsesCampaigns) { FetchCampaign(onConfigLoaded); return; }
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

    private static void FetchCampaign(Action<SpecialOfferData> onConfigLoaded)
    {
        var entity = TetraServer.EntityManager.GetEntity("SpecialOffersV2", EntityGroup);
        if (entity == null) { onConfigLoaded?.Invoke(null); return; }
        entity.Update(() =>
        {
            try
            {
                if (!entity["IsPanelActive"].AsBoolDef(false)) { onConfigLoaded?.Invoke(null); return; }
                var names = entity["OfferEntities"].AsString.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var offers = new List<SpecialOfferCampaign>();
                var entities = new List<Entity>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string raw in names)
                {
                    string name = raw.Trim();
                    if (name.Length == 0 || !seen.Add(name)) continue;
                    if (entities.Count >= 32) throw new InvalidOperationException("Maximum 32 offer entities supported.");
                    var offerEntity = TetraServer.EntityManager.GetEntity(name, "SpecialOffersV2");
                    if (offerEntity != null) entities.Add(offerEntity);
                    else Debug.LogWarning("[SpecialOffersV2] Missing offer entity: " + name);
                }
                if (entities.Count == 0) { onConfigLoaded?.Invoke(null); return; }
                int pending = entities.Count;
                foreach (var offerEntity in entities)
                {
                    int catalogIndex = entities.IndexOf(offerEntity);
                    // Each offer is independently editable in Tetra's Properties UI.
                    offerEntity.Update(() =>
                    {
                        try
                        {
                            var offer = ReadCampaignProperties(offerEntity);
                            offer.CatalogIndex = catalogIndex;
                            offers.Add(offer);
                        }
                        catch (Exception e) { Debug.LogError("[SpecialOffersV2] Invalid offer properties: " + e.Message); }
                        if (--pending == 0)
                        {
                            // Restore catalog order for deterministic equal-priority selection,
                            // regardless of the order network responses arrived.
                            offers.Sort((a, b) => a.CatalogIndex.CompareTo(b.CatalogIndex));
                            onConfigLoaded?.Invoke(SpecialOfferCampaign.Select(offers, ServerUtcNow,
                                HasPurchasedOffer, ShopManager.IsOneTimeProductOwned,
                                sku => TetraServer.Market.ShopProducts?.Exists(p => p.ProductId == sku) == true));
                        }
                    });
                }
            }
            catch (Exception e) { Debug.LogError("[SpecialOffersV2] Invalid configuration: " + e.Message); onConfigLoaded?.Invoke(null); }
        });
    }

    private static SpecialOfferCampaign ReadCampaignProperties(Entity entity)
    {
        string button = "";
        if (entity.HasProperty("btnText"))
        {
            // Preserve Tetra's real LString language selection, not a Fa-only JSON field.
            var localized = Tetra.Data.LString.Parse(entity["btnText"].AsString);
            button = localized.Value;
            if (string.IsNullOrWhiteSpace(button)) button = localized.Farsi;
        }
        return new SpecialOfferCampaign
        {
            OfferId = ReadString(entity, "OfferId", "offerId").Trim(),
            SKU = ReadString(entity, "SKU", "sku").Trim(),
            Image = ReadString(entity, "Image", "image").Trim(),
            ButtonText = button,
            IsActive = ReadBool(entity, false, "IsPanelActive", "isPanelActive"),
            IsOneTimePurchase = ReadBool(entity, true, "IsOneTimePurchase"),
            Priority = ReadInt(entity, 0, "Priority"),
            ScheduleMode = ReadString(entity, "ScheduleMode", "scheduleMode"),
            StartTime = ReadString(entity, "StartTime", "startTime"),
            EndTime = ReadString(entity, "EndTime", "endTime"),
            ActiveHours = ReadInt(entity, 48, "ActiveHours"),
            InactiveHours = ReadInt(entity, 48, "InactiveHours"),
            RepeatCount = ReadInt(entity, 0, "RepeatCount"),
            RewardCoins = ReadInt(entity, DefaultRewardCoins, "RewardCoins"),
            RewardCash = ReadInt(entity, DefaultRewardCash, "RewardCash")
        };
    }

    private static IEnumerator DownloadImageCoroutine(SpecialOfferData data, int requestId, Sprite previousSprite, Action onComplete)
    {
        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(data.imageUrl))
        {
            if (UsesCampaigns) request.timeout = 10;
            yield return request.SendWebRequest();
            if (requestId != preloadRequest) { onComplete?.Invoke(); yield break; }
            CachedData = data;
            CachedSprite = null;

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
            if (UsesCampaigns && previousSprite != null)
            {
                UnityEngine.Object.Destroy(previousSprite.texture);
                UnityEngine.Object.Destroy(previousSprite);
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
