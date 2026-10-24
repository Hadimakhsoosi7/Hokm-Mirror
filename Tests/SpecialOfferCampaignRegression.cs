using System;

// Standalone scheduling test; Unity supplies this DTO in SpecialOfferManager.cs.
public sealed class SpecialOfferData
{
    public bool isActive, isOneTimePurchase;
    public string offerId, productId, imageUrl, buttonText;
    public DateTime startTimeUtc, endTimeUtc;
    public int rewardCoins, rewardCash;
}

public static class SpecialOfferCampaignRegression
{
    private static void Check(bool valid, string name) { if (!valid) throw new Exception(name); }
    public static void Main()
    {
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var offer = new SpecialOfferCampaign { OfferId = "a", SKU = "bundle2", Image = "https://example.com/starter.png", StartTime = "2026-11-01T00:00:00Z" };
        Check(!offer.TryGetWindow(start.AddTicks(-1), out _, out _), "Before start");
        Check(offer.TryGetWindow(start, out var from, out var end) && from == start && end == start.AddHours(48), "Active start inclusive");
        Check(offer.TryGetWindow(start.AddHours(48).AddTicks(-1), out _, out _), "Last active tick");
        Check(!offer.TryGetWindow(start.AddHours(48), out _, out _), "Active end exclusive");
        Check(!offer.TryGetWindow(start.AddHours(95), out _, out _), "Inactive period");
        Check(offer.TryGetWindow(start.AddHours(96), out from, out end) && from == start.AddHours(96) && end == start.AddHours(144), "Next period correct countdown");
        offer.RepeatCount = 1;
        Check(!offer.TryGetWindow(start.AddHours(96), out _, out _), "Finite repeats");
        offer.RepeatCount = 0; offer.EndTime = "2026-11-02T00:00:00Z";
        Check(offer.TryGetWindow(start, out _, out end) && end == start.AddHours(24), "Global end caps current window");
        Check(!offer.TryGetWindow(start.AddHours(24), out _, out _), "Global end exclusive");
        offer.ScheduleMode = "Fixed";
        Check(offer.TryGetWindow(start.AddHours(20), out _, out _), "Fixed schedule");
        offer.EndTime = null;
        Check(!offer.TryGetWindow(start, out _, out _), "Fixed requires end");
        offer.ScheduleMode = "Cycle"; offer.ActiveHours = 0;
        Check(!offer.TryGetWindow(start, out _, out _), "Invalid duration");
        Check(!SpecialOfferCampaign.TryUtc("2026-11-01T00:00:00", out _), "No device timezone inference");
        Check(SpecialOfferCampaign.TryUtc("10/24/2026 00:00:00", out var legacyUtc) &&
            legacyUtc == new DateTime(2026, 10, 24, 0, 0, 0, DateTimeKind.Utc) && legacyUtc.Kind == DateTimeKind.Utc,
            "Reported Tetra date format must be interpreted as server UTC");
        Check(SpecialOfferCampaign.TryUtc("2026-11-01T03:30:00+03:30", out var utc) && utc == start, "UTC offset conversion");
        offer.ActiveHours = 48;
        var higher = new SpecialOfferCampaign { OfferId = "b", SKU = "coinpack", Image = "https://example.com/coins.png", StartTime = offer.StartTime, Priority = 10 };
        var offers = new[] { offer, higher };
        var selected = SpecialOfferCampaign.Select(offers, start, id => false, sku => false, sku => true);
        Check(selected.offerId == "b" && selected.imageUrl.EndsWith("coins.png"), "Priority and independent image");
        selected = SpecialOfferCampaign.Select(offers, start, id => id == "b", sku => false, sku => true);
        Check(selected.offerId == "a", "Skip purchased, select next");
        selected = SpecialOfferCampaign.Select(offers, start, id => id == "b", sku => sku == "bundle2", sku => true);
        Check(selected == null, "Existing starter ownership respected");
        selected = SpecialOfferCampaign.Select(offers, start, id => false, sku => false, sku => false);
        Check(selected == null, "Unknown SKU excluded");
        higher.IsOneTimePurchase = false;
        higher.ButtonText = "29000 تومان";
        selected = SpecialOfferCampaign.Select(offers, start, id => true, sku => false, sku => true);
        Check(selected != null && selected.offerId == "b" && !selected.isOneTimePurchase &&
            selected.buttonText == "29000 تومان", "Property purchase flag and localized button text preserved");
        higher.SKU = "goldenpath2";
        higher.IsOneTimePurchase = true;
        selected = SpecialOfferCampaign.Select(offers, start, id => false,
            sku => SpecialOfferOwnership.IsOwned(sku, false, 1), sku => true);
        Check(selected != null && selected.offerId == "a", "Premium owner skips Gold Pass and sees eligible starter");
        selected = SpecialOfferCampaign.Select(offers, start, id => false,
            sku => SpecialOfferOwnership.IsOwned(sku, false, 0), sku => true);
        Check(selected != null && selected.offerId == "b", "Nonpremium user sees Gold Pass offer");
        selected = SpecialOfferCampaign.Select(offers, start, id => false,
            sku => SpecialOfferOwnership.IsOwned(sku, sku == "bundle2", 1), sku => true);
        Check(selected == null, "Both products owned hides both offers");
        Check(SpecialOfferOwnership.IsOwned("goldenpath2", false, -1), "Unknown premium state blocks pass offer");
        Check(!SpecialOfferOwnership.IsOwned("coinpack", false, 1), "Premium flag does not hide currency offers");
        Check(!SpecialOfferOwnership.IsOwned("goldenpath2", false, 0), "Inactive premium allows a future season's offer");
        offer.Image = higher.Image = null;
        selected = SpecialOfferCampaign.Select(offers, start, id => false, sku => false, sku => true);
        Check(selected == null, "Missing image excluded");
        Console.WriteLine("PASS: cycle/fixed scheduling, exact boundaries, repeat count, UTC, priority, image selection, purchase history, starter ownership, SKU checks.");
    }
}
