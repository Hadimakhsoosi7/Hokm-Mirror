using TMPro;
using UnityEngine;
using UnityEngine.Localization;

namespace Avrin.Localization
{
    public interface ILocalizedTextRenderer { void Render(TMP_Text target, string text, string language, bool rtl); }

    [DisallowMultipleComponent, RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("Avrin/Localization/Localized Label")]
    public sealed class LocalizedLabel : MonoBehaviour
    {
        public LocalizedString reference = new LocalizedString();
        public LabelAlignment alignment = LabelAlignment.Preserve;
        public bool useLanguageDigits;
        [TextArea] public string sourceText;
        private TMP_Text target;
        private TMP_FontAsset originalFont;
        private float originalSize, originalMin, originalMax;
        private TextAlignmentOptions originalAlignment;
        private bool captured;

        private void OnEnable()
        {
            Capture();
            reference.StringChanged += Render;
        }
        private void OnDisable() => reference.StringChanged -= Render;
        private void Capture()
        {
            if (captured) return;
            target = GetComponent<TMP_Text>();
            originalFont = target.font;
            originalSize = target.fontSize;
            originalMin = target.fontSizeMin;
            originalMax = target.fontSizeMax;
            originalAlignment = target.alignment;
            captured = true;
        }
        public void SetKey(string key, params object[] arguments)
        {
            reference.Arguments = arguments;
            reference.SetReference(Localization.Profile ? Localization.Profile.table : "Game", key);
            reference.RefreshString();
        }
        public void SetArguments(params object[] arguments)
        {
            reference.Arguments = arguments;
            reference.RefreshString();
        }
        private void Render(string value) => RenderPreview(value, Localization.Language);
        /// <summary>Recapture authored style after an editor preview has been restored.</summary>
        public void ResetPreviewBaseline() => captured = false;
        public void RenderPreview(string value, string language)
        {
            Capture();
            var style = Localization.Profile ? Localization.Profile.Find(language) : null;
            bool rtl = style != null && style.rightToLeft;
            target.font = style != null && style.font ? style.font : originalFont;
            float scale = style == null ? 1 : style.fontScale;
            target.fontSize = originalSize * scale;
            target.fontSizeMin = originalMin * scale;
            target.fontSizeMax = originalMax * scale;
            // Preserve vertical alignment while changing only the horizontal bits.
            int horizontal = alignment == LabelAlignment.Center ? 2 : alignment == LabelAlignment.Left ? 1 :
                alignment == LabelAlignment.Right ? 4 : rtl ? 4 : 1;
            target.alignment = alignment == LabelAlignment.Preserve ? originalAlignment :
                (TextAlignmentOptions)(((int)originalAlignment & ~255) | horizontal);
            if (useLanguageDigits && style != null) value = Localization.FormatDigits(value, style.digits);
            foreach (var component in GetComponents<MonoBehaviour>())
                if (component is ILocalizedTextRenderer renderer) { renderer.Render(target, value, language, rtl); return; }
            target.text = value;
        }
    }
}
