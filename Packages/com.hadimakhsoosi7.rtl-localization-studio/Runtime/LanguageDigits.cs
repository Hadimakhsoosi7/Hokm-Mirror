using TMPro;

namespace RTLLocalizationStudio
{
    /// <summary>
    /// Draws every digit in the script of the selected language, however the text was written.
    /// Latin, Persian and Arabic digits of the profile fonts all point to one set of glyphs, so texts,
    /// input fields and game code need no conversion. The font assets themselves are not changed.
    /// </summary>
    internal static class LanguageDigits
    {
        private const char Latin = '0', Persian = '\u06f0', Arabic = '\u0660';
        private static readonly char[] Scripts = { Latin, Persian, Arabic };

        public static void Apply(LocalizationProfile profile, string language)
        {
            var style = profile.Find(language);
            if (style == null || profile.digitFonts == null) return;
            foreach (var font in profile.digitFonts)
                if (font) Apply(font, style.digits);
        }

        private static void Apply(TMP_FontAsset font, DigitStyle style)
        {
            // Rebuilds the lookup from the font's own characters, which drops earlier redirects.
            font.ReadFontAssetDefinition();
            if (style != DigitStyle.Preserve)
            {
                char start = style == DigitStyle.Persian ? Persian : style == DigitStyle.Arabic ? Arabic : Latin;
#if UNITY_EDITOR
                if (start != Latin && HasOutdatedDigits(font, start)) font.ClearFontAssetData();
#endif
                for (int digit = 0; digit < 10; digit++)
                    foreach (char script in Scripts)
                        Redirect(font, (char)(script + digit), (char)(start + digit));
                if (style == DigitStyle.Latin)
                {
                    Redirect(font, '\u066c', ',');
                    Redirect(font, '\u066b', '.');
                    Redirect(font, '\u066a', '%');
                }
            }
            TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, font);
        }

        private static void Redirect(TMP_FontAsset font, char from, char to)
        {
            if (from != to && font.HasCharacter(to, false, true))
                font.characterLookupTable[from] = font.characterLookupTable[to];
        }

#if UNITY_EDITOR
        // Dynamic font assets keep glyphs cached in the Editor, also after their font file was replaced.
        private static bool HasOutdatedDigits(TMP_FontAsset font, char start)
        {
            if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic) return false;
            for (int digit = 0; digit < 10; digit++)
            {
                char latin = (char)(Latin + digit), local = (char)(start + digit);
                if (font.HasCharacter(local) && font.HasCharacter(latin, false, true) &&
                    font.characterLookupTable[local].glyphIndex == font.characterLookupTable[latin].glyphIndex) return true;
            }
            return false;
        }
#endif
    }
}
