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
            return modeName == ShelemRules.ModeName && serverValue > 0 ? serverValue : clientValue;
        }

        public static IGameRules CreateRules(string modeName)
        {
            switch (modeName)
            {
                case TarneebRules.ModeName: return new TarneebRules();
                case ShelemRules.ModeName: return new ShelemRules();
                case CoupRules.ModeName: return new CoupRules();
                default: return new HokmRules();
            }
        }

        public static IBotPolicy CreateBotPolicy(string modeName)
        {
            switch (modeName)
            {
                case TarneebRules.ModeName: return new TarneebBotPolicy();
                case ShelemRules.ModeName: return new ShelemBotPolicy();
                default: return new HokmBotPolicy();
            }
        }
    }
}
