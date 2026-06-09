namespace Hokm
{
    /// <summary>Centralized match settings — Singleton access via HokmMatchConfig.I</summary>
    public class HokmMatchConfig
    {
        private static HokmMatchConfig _instance;
        public static HokmMatchConfig I => _instance ??= new HokmMatchConfig();

        public int TargetScore { get; set; } = 7;
        public int KoutBonusPoints { get; set; } = 2;
        public int HakemKoutBonusPoints { get; set; } = 3;
        public float RoundEndDelay { get; set; } = 2.5f;

        public int WinsNeeded { get; set; } = 3;
        public int HandsPerRound { get; set; } = 3;
    }
}
