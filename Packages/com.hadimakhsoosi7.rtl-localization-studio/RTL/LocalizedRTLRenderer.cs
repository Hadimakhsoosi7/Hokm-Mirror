using RTLLocalizationStudio;
using RTLTMPro;
using TMPro;
using UnityEngine;

namespace RTLLocalizationStudio.RTL
{
    [DisallowMultipleComponent]
    public sealed class LocalizedRTLRenderer : MonoBehaviour, ILocalizedTextRenderer, ILocalizedTextSource
    {
        [SerializeField, Tooltip("Keep the RTL text component's shaping settings instead of overriding them for localization.")]
        private bool preserveShapingSettings;

        // Texts connected at runtime get their own shaping settings back in the source language.
        private bool keepAuthored, authoredFarsi, authoredForceFix, authoredPreserveNumbers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            UnboundTextTranslator.ReadSource = text => text is RTLTextMeshPro native ? native.OriginalText : text.text;
            UnboundTextTranslator.AttachRenderer = Attach;
        }
        private static void Attach(TMP_Text text)
        {
            if (text.GetComponent<LocalizedRTLRenderer>()) return;
            var renderer = text.gameObject.AddComponent<LocalizedRTLRenderer>();
            if (!(text is RTLTextMeshPro native)) return;
            renderer.keepAuthored = true;
            renderer.authoredFarsi = native.Farsi;
            renderer.authoredForceFix = native.ForceFix;
            renderer.authoredPreserveNumbers = native.PreserveNumbers;
        }

        public string ReadSource(TMP_Text target) => target is RTLTextMeshPro native ? native.OriginalText : target.text;
        public void Render(TMP_Text target, string text, string language, bool rtl)
        {
            // Persian fallback must still be shaped when English is selected.
            if (!rtl && !string.IsNullOrEmpty(text))
                foreach (char c in text) if (c >= '\u0600' && c <= '\u06ff') { rtl = true; language = "fa"; break; }
            if (target is RTLTextMeshPro native)
            {
                if (!preserveShapingSettings)
                {
                    // Only Arabic disables Persian shaping; English labels may still receive Persian script text.
                    native.Farsi = language != "ar";
                    native.ForceFix = rtl;
                    native.PreserveNumbers = true;
                    if (keepAuthored && Localization.Language == Localization.Profile.defaultLanguage)
                    {
                        native.Farsi = authoredFarsi;
                        native.ForceFix = authoredForceFix;
                        native.PreserveNumbers = authoredPreserveNumbers;
                    }
                }
                native.text = text;
                native.UpdateText();
                return;
            }
            target.isRightToLeftText = rtl;
            if (!rtl) { target.text = text; return; }
            var buffer = new FastStringBuilder(RTLSupport.DefaultBufferSize);
            RTLSupport.FixRTL(text ?? "", buffer, language == "fa" || language == "ckb", true, true);
            buffer.Reverse();
            target.text = buffer.ToString();
        }
    }
}
