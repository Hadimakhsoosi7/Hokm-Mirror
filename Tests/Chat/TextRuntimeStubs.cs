// Minimal data/lifecycle stubs for exercising production RTL and input-glyph
// logic outside Unity. These do not simulate graphics rendering.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public sealed class ExecuteInEditMode : Attribute { }
    public sealed class SerializeField : Attribute { }
    public sealed class TextArea : Attribute { public TextArea(int min, int max) { } }
}
namespace UnityEngine.TextCore
{
    public struct GlyphMetrics
    {
        public float width, height, horizontalBearingX, horizontalBearingY, horizontalAdvance;
        public GlyphMetrics(float w, float h, float x, float y, float a)
        { width=w; height=h; horizontalBearingX=x; horizontalBearingY=y; horizontalAdvance=a; }
    }
    public struct GlyphRect { public static GlyphRect zero => new GlyphRect(); }
    public class Glyph
    {
        public uint index; public GlyphMetrics metrics;
        public Glyph(uint i, GlyphMetrics m, GlyphRect _, float scale, int atlas) { index=i; metrics=m; }
    }
}
namespace TMPro
{
    public class TextMeshProUGUI
    {
        private string backing;
        public bool havePropertiesChanged, isRightToLeftText;
        public virtual string text { get => backing; set { backing=value; havePropertiesChanged=true; } }
        public void SimulateSerializedText(string value) => backing=value;
        protected virtual void OnEnable() { havePropertiesChanged=false; }
    }
    public class TMP_FontAsset
    {
        public List<UnityEngine.TextCore.Glyph> glyphTable = new List<UnityEngine.TextCore.Glyph>();
        public List<TMP_Character> characterTable = new List<TMP_Character>();
    }
    public class TMP_Character
    {
        public uint unicode;
        public float scale;
        public UnityEngine.TextCore.Glyph glyph;
        public TMP_Character(uint code, TMP_FontAsset font, UnityEngine.TextCore.Glyph value) { unicode=code; glyph=value; }
    }
}
