using System;
using System.Collections;
using System.Collections.Generic;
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

    private const string EntityGroup = "Manager";
    private const string PurchasedOffersKey = "PurchasedOffers";
    private static int preloadRequest;

    public static SpecialOfferData CachedData { get; private set; }
    public static string OfferId => CachedData?.offerId;
    public static string ProductId => CachedData?.productId;
    public static Sprite CachedSprite { get; private set; }
    public static bool IsPreloaded { get; private set; }

    public static void CancelPendingCampaignPreload()
    {
        ++preloadRequest;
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
                   CachedData.startTimeUtc <= ServerUtcNow &&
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
                GameLog.LogWarning("[SpecialOfferManager] Could not read offer purchase history: " + exception.Message);
                return true;
            }
        }
    }

    public static bool CanPurchase => HasActiveOffer &&
                                      !IsOfferProductOwned(ProductId) &&
                                      (!CachedData.isOneTimePurchase || !HasBeenPurchased);

    private static bool IsOfferProductOwned(string productId)
    {
        bool existingOwned = ShopManager.IsOneTimeProductOwned(productId);
        if (productId != SpecialOfferOwnership.GoldenPassProductId)
            return existingOwned;

        try
        {
            int premium = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(-1);
            return SpecialOfferOwnership.IsOwned(productId, existingOwned, premium);
        }
        catch (Exception e)
        {
            GameLog.LogWarning("[SpecialOffersV2] Golden Pass ownership unavailable; hiding offer: " + e.Message);
            return true;
        }
    }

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
                GameLog.Log("[SpecialOfferManager] Purchase history synced for offer: " + offerId);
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

        FetchSpecialOfferConfig(data =>
        {
            if (request != preloadRequest) { onComplete?.Invoke(); return; }
            if (data == null || !data.isActive || data.endTimeUtc <= ServerUtcNow ||
                string.IsNullOrWhiteSpace(data.imageUrl))
            {
                CachedData = data;
                CachedSprite = null;
                if (previousSprite != null)
                {
                    UnityEngine.Object.Destroy(previousSprite.texture);
                    UnityEngine.Object.Destroy(previousSprite);
                }
                FinishPreload(onComplete);
                return;
            }

            if (previousSprite != null && previousData?.imageUrl == data.imageUrl)
            {
                CachedData = data;
                CachedSprite = previousSprite;
                FinishPreload(onComplete);
                return;
            }

            AnnouncementManager.RunDownload(DownloadImageCoroutine(data, request, previousSprite, onComplete));
        });
    }

    public static void FetchSpecialOfferConfig(Action<SpecialOfferData> onConfigLoaded)
    {
        var entity = TetraServer.EntityManager.GetEntity("SpecialOffersV2", EntityGroup);
        if (entity == null)
        {
            GameLog.LogWarning("[SpecialOffersV2] Catalog absent from login snapshot; requesting Manager/SpecialOffersV2 directly.");
            entity = new Entity { name = "SpecialOffersV2", group = EntityGroup, properties = Array.Empty<Property>() };
        }
        entity.Update(() =>
        {
            try
            {
                if (!entity["IsPanelActive"].AsBoolDef(false))
                {
                    GameLog.Log("[SpecialOffersV2] Catalog disabled or unavailable on server.");
                    onConfigLoaded?.Invoke(null); return;
                }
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
                    if (offerEntity == null)
                    {
                        GameLog.LogWarning("[SpecialOffersV2] Fetching offer absent from login snapshot: " + name);
                        offerEntity = new Entity { name = name, group = "SpecialOffersV2", properties = Array.Empty<Property>() };
                    }
                    entities.Add(offerEntity);
                }
                if (entities.Count == 0)
                {
                    GameLog.LogWarning("[SpecialOffersV2] OfferEntities contains no offer names.");
                    onConfigLoaded?.Invoke(null); return;
                }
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
                                HasPurchasedOffer, IsOfferProductOwned,
                                sku => TetraServer.Market.ShopProducts?.Exists(p => p.ProductId == sku) == true,
                                reason => GameLog.Log("[SpecialOffersV2] " + reason)));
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
            IsActive = ReadBool(entity, false, "IsPanelActive", "isPanelActive", "IsPanleActive", "isPanleActive"),
            IsOneTimePurchase = ReadBool(entity, true, "IsOneTimePurchase"),
            Priority = ReadInt(entity, 0, "Priority"),
            ScheduleMode = ReadString(entity, "ScheduleMode", "scheduleMode").Trim(),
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
            Texture2D texture = null;
            yield return AnnouncementManager.DownloadPanelTexture(data.imageUrl, result => texture = result);
            if (requestId != preloadRequest)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                onComplete?.Invoke(); yield break;
            }
            CachedData = data;
            CachedSprite = null;
            if (texture != null && texture.width > 0 && texture.height > 0)
            {
                    CachedSprite = Sprite.Create(
                        texture,
                        new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f));
            }
            if (previousSprite != null)
            {
                UnityEngine.Object.Destroy(previousSprite.texture);
                UnityEngine.Object.Destroy(previousSprite);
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
                GameLog.LogWarning($"[SpecialOfferManager] Invalid integer in {propertyName}: {exception.Message}");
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
                GameLog.LogWarning($"[SpecialOfferManager] Invalid boolean in {propertyName}: {exception.Message}");
                return fallback;
            }
        }

        return fallback;
    }

}
