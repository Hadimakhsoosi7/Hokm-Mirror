using System;
using TMPro;
using UnityEngine;

namespace Avrin.Localization
{
    public enum LabelAlignment { Preserve, FollowLanguage, Center, Left, Right }
    public enum DigitStyle { Preserve, Latin, Persian, Arabic }

    [CreateAssetMenu(menuName = "Avrin/Localization Profile")]
    public sealed class LocalizationProfile : ScriptableObject
    {
        public string table = "Game";
        public string defaultLanguage = "fa";
        public string preferenceKey = "avrin.language";
        public LanguageStyle[] languages = {
            new LanguageStyle { code = "fa", rightToLeft = true },
            new LanguageStyle { code = "en" },
            new LanguageStyle { code = "ar", rightToLeft = true }
        };
        public LanguageStyle Find(string code) => Array.Find(languages, x => x.code == code);
    }

    [Serializable]
    public sealed class LanguageStyle
    {
        public string code;
        public bool rightToLeft;
        public TMP_FontAsset font;
        [Range(0.5f, 2f)] public float fontScale = 1;
        public DigitStyle digits;
    }
}
