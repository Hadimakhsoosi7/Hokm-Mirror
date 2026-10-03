namespace Avrin.Localization
{
    public static class LanguageCatalog
    {
        public static readonly string[] Codes = { "fa", "en", "ar", "zh-Hans", "ko", "ja", "fr", "de", "es", "it", "nl", "nb", "pt", "tr", "fi", "ru", "zh-Hant", "ms", "id", "th", "vi" };
        public static readonly string[] Names = { "Persian", "English", "Arabic", "Chinese (Simplified)", "Korean", "Japanese", "French", "German", "Spanish", "Italian", "Dutch", "Norwegian (Bokmal)", "Portuguese", "Turkish", "Finnish", "Russian", "Chinese (Traditional)", "Malay", "Indonesian", "Thai", "Vietnamese" };
        public static string Name(string code)
        {
            int index = System.Array.IndexOf(Codes, code);
            return index < 0 ? code : Names[index];
        }
    }
}
