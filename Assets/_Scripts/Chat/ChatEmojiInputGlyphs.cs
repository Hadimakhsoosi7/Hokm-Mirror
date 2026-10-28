using System;
using TMPro;
using UnityEngine.TextCore;

public static class ChatEmojiInputGlyphs
{
    // TMP consumes variation selectors after font glyphs, but not after sprite
    // glyphs. Keep the selectors in the input string and give them no ink/advance.
    public static void AddVariationSelectors(TMP_FontAsset font)
    {
        uint index = 1;
        foreach (var glyph in font.glyphTable) index = Math.Max(index, glyph.index + 1);
        var invisible = new Glyph(index, new GlyphMetrics(0, 0, 0, 0, 0), GlyphRect.zero, 0, 0);
        font.glyphTable.Add(invisible);
        font.characterTable.RemoveAll(character => character.unicode == 0xFE0E || character.unicode == 0xFE0F);
        font.characterTable.Add(new TMP_Character(0xFE0E, font, invisible) { scale = 0 });
        font.characterTable.Add(new TMP_Character(0xFE0F, font, invisible) { scale = 0 });
    }
}
