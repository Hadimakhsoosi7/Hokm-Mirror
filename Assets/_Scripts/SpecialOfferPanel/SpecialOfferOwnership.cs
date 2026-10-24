public static class SpecialOfferOwnership
{
    public const string GoldenPassProductId = "goldenpath2";

    // -1 means premium status is unavailable: don't offer a duplicate purchase
    // until authoritative profile data arrives. A real zero means not owned.
    public static bool IsOwned(string productId, bool existingProductOwned, int premiumStatus)
    {
        return existingProductOwned ||
            (productId == GoldenPassProductId && premiumStatus != 0);
    }
}
