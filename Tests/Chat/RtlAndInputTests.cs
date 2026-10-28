using System;
using System.Linq;
using RTLTMPro;
using TMPro;
using UnityEngine.TextCore;

public static class RtlAndInputTests
{
    private sealed class Label : RTLTextMeshPro
    {
        public void Seed(string source, string visible)
        {
            originalText=source; SimulateSerializedText(visible);
            Farsi=true; FixTags=true; ForceFix=true;
        }
        public void Enable() => OnEnable();
    }
    public static void Run()
    {
        const string source="ایموجی‌های اخیر";
        var label=new Label(); label.Seed(source,source); label.Enable();
        if (label.text==source || !label.isRightToLeftText) throw new Exception("Initial label was not shaped before rendering");
        if (label.OriginalText!=source) throw new Exception("Source text changed on enable");
        string shaped=label.text;
        label.Enable();
        if (label.text!=shaped || label.OriginalText!=source) throw new Exception("Repeated enable double-shaped text");
        var stale=new Label(); stale.Seed(source,"ﺑﺎﺯﯼ"); stale.Enable();
        if (stale.OriginalText!=source || stale.text!=shaped) throw new Exception("Stale rendered text overwrote the serialized source");
        var inactive=new Label(); inactive.Seed("ایموجی","استیکر"); inactive.Enable();
        if (inactive.OriginalText!="استیکر" || inactive.text=="استیکر") throw new Exception("Inherited inactive text write was lost");
        inactive.SimulateSerializedText("خرید بسته"); inactive.Enable();
        if (inactive.OriginalText!="خرید بسته") throw new Exception("Inherited text update after first activation was lost");

        var font=new TMP_FontAsset();
        var oldGlyph=new Glyph(7,new GlyphMetrics(20,20,0,20,20),GlyphRect.zero,1,0);
        font.glyphTable.Add(oldGlyph);
        font.characterTable.Add(new TMP_Character(0xFE0F,font,oldGlyph));
        font.characterTable.Add(new TMP_Character(0x0628,font,oldGlyph));
        ChatEmojiInputGlyphs.AddVariationSelectors(font);
        foreach (uint code in new uint[]{0xFE0E,0xFE0F})
        {
            var character=font.characterTable.Single(c=>c.unicode==code);
            if (character.glyph.index<=7 || character.glyph.metrics.width!=0 || character.glyph.metrics.height!=0 ||
                character.glyph.metrics.horizontalAdvance!=0 || character.scale!=0) throw new Exception("Variation selector still has visible ink or spacing");
        }
        if (!font.characterTable.Any(c=>c.unicode==0x0628)) throw new Exception("Ordinary Persian character removed");
        Console.WriteLine("PASS: RTL first activation/re-enable/source preservation and invisible FE0E/FE0F glyph data (no GPU simulation)");
    }
}
