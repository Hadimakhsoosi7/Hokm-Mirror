using System.Globalization;
using Newtonsoft.Json.Linq;

internal sealed class GoldenPathRewardTable
{
    internal const int LevelCount = 30;

    internal string SeasonId { get; }
    internal string Revision { get; }
    private readonly Reward[,] rewards = new Reward[LevelCount, 2];

    internal readonly struct Reward
    {
        internal readonly string Kind;
        internal readonly int Amount;
        internal readonly string ChestType;

        internal Reward(JObject reward)
        {
            Kind = (string)reward["Kind"];
            Amount = (int?)reward["Amount"] ?? 0;
            ChestType = (string)reward["ChestType"];
        }

        internal bool IsValid => Kind == "Chest"
            ? ChestType is "Wooden" or "Silver" or "Golden" or "Magical"
            : (Kind == "Coin" || Kind == "Cash") && Amount > 0;

        internal string Text => Kind == "Chest" ? MenuChestFlow.Title(ChestType)
            : Amount.ToString("N0", CultureInfo.InvariantCulture);

        internal CurrencyVFXManager.CurrencyType CurrencyType => Kind == "Cash"
            ? CurrencyVFXManager.CurrencyType.Cash
            : CurrencyVFXManager.CurrencyType.Coin;
    }

    private GoldenPathRewardTable(string seasonId, string revision)
    {
        SeasonId = seasonId;
        Revision = revision;
    }

    internal Reward GetReward(int level, bool premium) => rewards[level - 1, premium ? 1 : 0];

    internal static GoldenPathRewardTable Parse(JObject response)
    {
        string season = (string)response["SeasonId"];
        string revision = (string)response["Revision"];
        if (string.IsNullOrEmpty(season) || string.IsNullOrEmpty(revision) ||
            response["Rewards"] is not JArray rows || rows.Count != LevelCount)
            return null;

        var table = new GoldenPathRewardTable(season, revision);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] is not JObject row || row["Free"] is not JObject free || row["Premium"] is not JObject premium)
                return null;
            var freeReward = new Reward(free);
            var premiumReward = new Reward(premium);
            if (!freeReward.IsValid || !premiumReward.IsValid)
                return null;
            table.rewards[i, 0] = freeReward;
            table.rewards[i, 1] = premiumReward;
        }
        return table;
    }
}
