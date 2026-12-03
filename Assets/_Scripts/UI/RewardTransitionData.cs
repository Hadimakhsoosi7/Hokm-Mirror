public static class RewardTransitionData
{
    public static bool HasPendingRewards = false;
    public static bool IsWin = false;
    public static int Coins = 0;
    public static int XP = 0;
    public static int Trophies = 0;
    internal static int? AccountXpBeforeMatch;
    internal static bool MatchXpConfirmed;
    internal static bool DeferMatchChestAnimation;
    internal static string MatchChestSessionId;
    internal static string MatchChestAccountId;
}
