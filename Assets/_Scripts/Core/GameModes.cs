namespace Hokm
{
    /// <summary>Maps a session ModeName to its rules and bots. Every table that is not listed plays Hokm.</summary>
    public static class GameModes
    {
        /// <summary>
        /// The match target of a table. A mode whose target comes from TablesData uses the server
        /// value when it is valid; every other mode always uses its value from the client.
        /// </summary>
        public static int ResolveWinsNeeded(string modeName, int serverValue, int clientValue)
        {
            bool usesServerTarget =
                modeName == ShelemRules.ModeName ||
                modeName == UpsideRules.ModeName ||
                modeName == TreasureRules.ModeName ||
                modeName == ThunderRules.ModeName;
            return usesServerTarget && serverValue > 0 ? serverValue : clientValue;
        }

        public static IGameRules CreateRules(string modeName)
        {
            switch (modeName)
            {
                case TarneebRules.ModeName: return new TarneebRules();
                case ShelemRules.ModeName: return new ShelemRules();
                case CoupRules.ModeName: return new CoupRules();
                case UpsideRules.ModeName: return new UpsideRules();
                case TreasureRules.ModeName: return new TreasureRules();
                case ThunderRules.ModeName: return new ThunderRules();
                default: return new HokmRules();
            }
        }

        /// <param name="rules">The session's rules, for a policy that must follow their state.</param>
        public static IBotPolicy CreateBotPolicy(string modeName, IGameRules rules = null)
        {
            switch (modeName)
            {
                case UpsideRules.ModeName: return new UpsideBotPolicy(rules as UpsideRules ?? new UpsideRules());
                case TreasureRules.ModeName: return new TreasureBotPolicy(rules as TreasureRules ?? new TreasureRules());
                case ThunderRules.ModeName: return new ThunderBotPolicy(rules as ThunderRules ?? new ThunderRules());
                case TarneebRules.ModeName: return new TarneebBotPolicy();
                case ShelemRules.ModeName: return new ShelemBotPolicy();
                default: return new HokmBotPolicy();
            }
        }
    }
}
