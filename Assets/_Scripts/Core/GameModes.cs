namespace Hokm
{
    /// <summary>Maps a session ModeName to its rules and bots. Every table that is not listed plays Hokm.</summary>
    public static class GameModes
    {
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
