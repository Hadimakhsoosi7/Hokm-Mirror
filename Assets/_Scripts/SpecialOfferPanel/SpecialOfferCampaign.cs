using System;
using System.Collections.Generic;
using System.Globalization;

// Pure scheduling logic, using server UTC exclusively. No local device clock.
public sealed class SpecialOfferCampaign
{
    public int CatalogIndex;
    public string OfferId;
    public string SKU;
    public string Image;
    public string ButtonText;
    public bool IsOneTimePurchase = true;
    public bool IsActive = true;
    public int Priority;
    public string ScheduleMode = "Cycle";
    public string StartTime;
    public string EndTime;
    public int ActiveHours = 48;
    public int InactiveHours = 48;
    public int RepeatCount; // 0 = indefinitely; 1 = only the first active window.
    public int RewardCoins;
    public int RewardCash;

    public bool TryGetWindow(DateTime now, out DateTime windowStart, out DateTime windowEnd)
    {
        windowStart = windowEnd = default;
        if (!IsActive || string.IsNullOrWhiteSpace(OfferId) || string.IsNullOrWhiteSpace(SKU) ||
            string.IsNullOrWhiteSpace(Image) || !TryUtc(StartTime, out DateTime start) || now < start)
            return false;

        DateTime limit = DateTime.MaxValue;
        if (!string.IsNullOrWhiteSpace(EndTime) && (!TryUtc(EndTime, out limit) || limit <= start))
            return false;
        if (now >= limit) return false;

        if (string.Equals(ScheduleMode, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(EndTime)) return false;
            windowStart = start;
            windowEnd = limit;
            return true;
        }

        if (!string.Equals(ScheduleMode, "Cycle", StringComparison.OrdinalIgnoreCase) ||
            ActiveHours <= 0 || InactiveHours < 0 || RepeatCount < 0 ||
            ActiveHours > 876000 || InactiveHours > 876000) return false;

        long activeTicks = (long)ActiveHours * TimeSpan.TicksPerHour;
        long cycleTicks = ((long)ActiveHours + InactiveHours) * TimeSpan.TicksPerHour;
        long elapsedTicks = now.Ticks - start.Ticks;
        long cycle = elapsedTicks / cycleTicks;
        if ((RepeatCount > 0 && cycle >= RepeatCount) || elapsedTicks % cycleTicks >= activeTicks)
            return false;
        long startTicks = start.Ticks + cycle * cycleTicks;
        long endTicks = startTicks + Math.Min(activeTicks, DateTime.MaxValue.Ticks - startTicks);
        windowStart = new DateTime(startTicks, DateTimeKind.Utc);
        windowEnd = new DateTime(Math.Min(endTicks, limit.Ticks), DateTimeKind.Utc);
        return true;
    }

    public static bool TryUtc(string text, out DateTime utc)
    {
        utc = default;
        // Require an explicit zone, preventing editor/device timezone differences.
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        int timeIndex = text.IndexOf('T');
        if (timeIndex < 0 || (!text.EndsWith("Z", StringComparison.OrdinalIgnoreCase) &&
            text.IndexOf('+', timeIndex) < 0 && text.IndexOf('-', timeIndex) < 0)) return false;
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
        utc = parsed.UtcDateTime;
        return true;
    }

    public static SpecialOfferData Select(IEnumerable<SpecialOfferCampaign> offers, DateTime now,
        Func<string, bool> hasPurchased, Func<string, bool> ownsProduct, Func<string, bool> productExists)
    {
        SpecialOfferData selected = null;
        int bestPriority = int.MinValue;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (offers == null) return null;
        foreach (var offer in offers)
        {
            if (offer == null || string.IsNullOrWhiteSpace(offer.OfferId) || !ids.Add(offer.OfferId) ||
                !offer.TryGetWindow(now, out var start, out var end) ||
                (selected != null && offer.Priority <= bestPriority) ||
                (offer.IsOneTimePurchase && hasPurchased(offer.OfferId)) || ownsProduct(offer.SKU) || !productExists(offer.SKU) ||
                !Uri.TryCreate(offer.Image, UriKind.Absolute, out var imageUri) || imageUri.Scheme != "https") continue;
            selected = new SpecialOfferData
            {
                isActive = true, offerId = offer.OfferId, productId = offer.SKU,
                startTimeUtc = start, endTimeUtc = end, imageUrl = offer.Image,
                buttonText = offer.ButtonText, rewardCoins = offer.RewardCoins, rewardCash = offer.RewardCash,
                isOneTimePurchase = offer.IsOneTimePurchase
            };
            bestPriority = offer.Priority;
        }
        return selected;
    }
}
