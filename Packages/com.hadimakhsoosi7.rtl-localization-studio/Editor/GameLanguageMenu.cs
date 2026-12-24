using UnityEditor;
using UnityEngine;

namespace RTLLocalizationStudio.Editor
{
    /// <summary>Selects the language used in Play Mode; it applies immediately while playing.</summary>
    public static class GameLanguageMenu
    {
        private const string Root = "Tools/RTL Localization Studio/Game Language (Play Mode)/";
        [MenuItem(Root + "Persian (fa)")] private static void Persian() => Select("fa");
        [MenuItem(Root + "English (en)")] private static void English() => Select("en");
        [MenuItem(Root + "Persian (fa)", true)] private static bool CanPersian() => Check("fa");
        [MenuItem(Root + "English (en)", true)] private static bool CanEnglish() => Check("en");

        private static bool Check(string code)
        {
            var profile = Localization.Profile;
            if (!profile) return false;
            string current = PlayerPrefs.GetString(profile.preferenceKey, profile.defaultLanguage);
            Menu.SetChecked(Root + (code == "fa" ? "Persian (fa)" : "English (en)"), current == code);
            return profile.Find(code) != null;
        }
        private static void Select(string code)
        {
            PlayerPrefs.SetString(Localization.Profile.preferenceKey, code);
            PlayerPrefs.Save();
            if (Application.isPlaying) Localization.SetLanguage(code);
        }
    }
}
