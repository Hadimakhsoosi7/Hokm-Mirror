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
        return TryGetWindow(now, out windowStart, out windowEnd, out _);
    }

    public bool TryGetWindow(DateTime now, out DateTime windowStart, out DateTime windowEnd, out string reason)
    {
        windowStart = windowEnd = default;
        reason = "";
        if (!IsActive) { reason = "IsPanelActive is false or its property is missing"; return false; }
        if (string.IsNullOrWhiteSpace(OfferId)) { reason = "OfferId is empty"; return false; }
        if (string.IsNullOrWhiteSpace(SKU)) { reason = "SKU is empty"; return false; }
        if (string.IsNullOrWhiteSpace(Image)) { reason = "Image is empty"; return false; }
        if (!TryUtc(StartTime, out DateTime start)) { reason = "Invalid StartTime: [" + StartTime + "]"; return false; }
        if (now < start) { reason = "Not started; StartTime=" + start.ToString("o"); return false; }

        DateTime limit = DateTime.MaxValue;
        if (!string.IsNullOrWhiteSpace(EndTime) && (!TryUtc(EndTime, out limit) || limit <= start))
        { reason = "Invalid EndTime: [" + EndTime + "]"; return false; }
        if (now >= limit) { reason = "EndTime reached: " + limit.ToString("o"); return false; }

        if (string.Equals(ScheduleMode, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(EndTime)) { reason = "Fixed schedule requires EndTime"; return false; }
            windowStart = start;
            windowEnd = limit;
            return true;
        }

        if (!string.Equals(ScheduleMode, "Cycle", StringComparison.OrdinalIgnoreCase) ||
            ActiveHours <= 0 || InactiveHours < 0 || RepeatCount < 0 ||
            ActiveHours > 876000 || InactiveHours > 876000)
        { reason = "Invalid schedule: Mode=[" + ScheduleMode + "] ActiveHours=" + ActiveHours + " InactiveHours=" + InactiveHours + " RepeatCount=" + RepeatCount; return false; }

        long activeTicks = (long)ActiveHours * TimeSpan.TicksPerHour;
        long cycleTicks = ((long)ActiveHours + InactiveHours) * TimeSpan.TicksPerHour;
        long elapsedTicks = now.Ticks - start.Ticks;
        long cycle = elapsedTicks / cycleTicks;
        if (RepeatCount > 0 && cycle >= RepeatCount) { reason = "RepeatCount exhausted"; return false; }
        if (elapsedTicks % cycleTicks >= activeTicks) { reason = "Currently in inactive part of cycle"; return false; }
        long startTicks = start.Ticks + cycle * cycleTicks;
        long endTicks = startTicks + Math.Min(activeTicks, DateTime.MaxValue.Ticks - startTicks);
        windowStart = new DateTime(startTicks, DateTimeKind.Utc);
        windowEnd = new DateTime(Math.Min(endTicks, limit.Ticks), DateTimeKind.Utc);
        return true;
    }

    public static bool TryUtc(string text, out DateTime utc)
    {
        utc = default;
        // Older Tetra snapshots contain Json.NET's invariant date display
        // format after losing the original ISO zone. Interpret only those
        // exact legacy formats as server UTC, never the device's timezone.
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (DateTime.TryParseExact(text,
            new[] { "MM/dd/yyyy HH:mm:ss", "M/d/yyyy HH:mm:ss", "MM/dd/yyyy H:mm:ss", "M/d/yyyy H:mm:ss" },
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out utc)) return true;
        int timeIndex = text.IndexOf('T');
        if (timeIndex < 0 || (!text.EndsWith("Z", StringComparison.OrdinalIgnoreCase) &&
            text.IndexOf('+', timeIndex) < 0 && text.IndexOf('-', timeIndex) < 0)) return false;
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
        utc = parsed.UtcDateTime;
        return true;
    }

    public static SpecialOfferData Select(IEnumerable<SpecialOfferCampaign> offers, DateTime now,
        Func<string, bool> hasPurchased, Func<string, bool> ownsProduct, Func<string, bool> productExists,
        Action<string> report = null)
    {
        SpecialOfferData selected = null;
        int bestPriority = int.MinValue;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (offers == null) return null;
        foreach (var offer in offers)
        {
            if (offer == null) continue;
            if (string.IsNullOrWhiteSpace(offer.OfferId) || !ids.Add(offer.OfferId))
            { report?.Invoke("Missing or duplicate OfferId: " + offer.OfferId); continue; }
            if (!offer.TryGetWindow(now, out var start, out var end, out var reason))
            { report?.Invoke(offer.OfferId + ": " + reason + "; serverUTC=" + now.ToString("o")); continue; }
            if (selected != null && offer.Priority <= bestPriority) continue;
            if (offer.IsOneTimePurchase && hasPurchased(offer.OfferId))
            { report?.Invoke(offer.OfferId + " already purchased"); continue; }
            if (ownsProduct(offer.SKU))
            { report?.Invoke(offer.OfferId + " SKU already owned or ownership unavailable: " + offer.SKU); continue; }
            if (!productExists(offer.SKU))
            { report?.Invoke(offer.OfferId + " SKU missing from shop: " + offer.SKU); continue; }
            if (!Uri.TryCreate(offer.Image, UriKind.Absolute, out var imageUri) || imageUri.Scheme != "https")
            { report?.Invoke(offer.OfferId + " invalid HTTPS image URL"); continue; }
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
