using UnityEngine;

namespace Hokm
{
    /// <summary>Centralized match settings — Singleton access via HokmMatchConfig.I</summary>
    public class HokmMatchConfig
    {
        public const string ActiveModePrefKey = "ActiveTableModeName";
        public const string ActiveWinsNeededPrefKey = "ActiveMatchWinsNeeded";
        public const string CoupOnCutInputKey = "CoupOnCut";
        public const string CoupOnJackInputKey = "CoupOnJack";
        public const string UpsideRevolutionInputKey = "UpsideRevolution";
        public const string UpsideBlindHakemInputKey = "UpsideBlindHakem";
        public const string UpsideFlameInputKey = "UpsideFlame";
        public const string TreasureStarsInputKey = "TreasureStars";
        public const string TreasureBombInputKey = "TreasureBomb";
        public const string TreasureGoldenInputKey = "TreasureGolden";
        public const string ThunderTenCardInputKey = "ThunderTenCard";
        public const string ThunderSpeedRumbleInputKey = "ThunderSpeedRumble";
        public const string LiarsDevilCardInputKey = "LiarsDevilCard";
        public const string LiarsJokerCountInputKey = "LiarsJokerCount";
        public const string LiarsHandSizeInputKey = "LiarsHandSize";
        public const string LiarsChamberCountInputKey = "LiarsChamberCount";
        public const string LiarsTurnSecondsInputKey = "LiarsTurnSeconds";

        private static HokmMatchConfig _instance;
        public static HokmMatchConfig I => _instance ??= new HokmMatchConfig();

        public int TargetScore { get; set; } = 7;
        public float RoundEndDelay { get; set; } = 2.5f;

        public int WinsNeeded { get; set; } = 3;
        public int HandsPerRound { get; set; } = 3;

        public void ApplyRules(string modeName, int winsNeeded, bool persist)
        {
            if (winsNeeded <= 0) return;

            WinsNeeded = winsNeeded;

            if (!persist) return;

            if (!string.IsNullOrEmpty(modeName))
            {
                PlayerPrefs.SetString(ActiveModePrefKey, modeName);
            }

            PlayerPrefs.SetInt(ActiveWinsNeededPrefKey, winsNeeded);
            PlayerPrefs.Save();
        }

        public static bool TryGetWinsNeededForMode(string modeName, out int winsNeeded)
        {
            switch (modeName)
            {
                case "Table_1":
                case "Table_1_v2":
                    winsNeeded = 1;
                    return true;

                case "Table_2_v2":
                case "Table_2":
                    winsNeeded = 3;
                    return true;

                case "Table_3":
                    winsNeeded = 5;
                    return true;

                case "Table_4":
                    winsNeeded = 7;
                    return true;

                case TarneebRules.ModeName:
                    winsNeeded = TarneebRules.MatchTargetScore;
                    return true;

                case ShelemRules.ModeName:
                    winsNeeded = ShelemRules.MatchTargetScore;
                    return true;

                case CoupRules.ModeName:
                    winsNeeded = CoupRules.MatchWinsNeeded;
                    return true;

                case UpsideRules.ModeName:
                    winsNeeded = UpsideRules.DefaultMatchWinsNeeded;
                    return true;

                case TreasureRules.ModeName:
                    winsNeeded = TreasureRules.DefaultMatchWinsNeeded;
                    return true;

                case ThunderRules.ModeName:
                    winsNeeded = ThunderRules.DefaultMatchWinsNeeded;
                    return true;

                case LiarsGame.ModeName:
                    // Last player standing; the match has no score target.
                    winsNeeded = 1;
                    return true;

                default:
                    winsNeeded = 0;
                    return false;
            }
        }
    }
}
