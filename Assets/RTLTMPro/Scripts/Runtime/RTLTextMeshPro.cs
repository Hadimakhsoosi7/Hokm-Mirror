using TMPro;
using UnityEngine;

namespace RTLTMPro
{
    [ExecuteInEditMode]
    public class RTLTextMeshPro : TextMeshProUGUI
    {
        // ReSharper disable once InconsistentNaming
#if TMP_VERSION_2_1_0_OR_NEWER || UNITY_6000_0_OR_NEWER
        public override string text
#else
        public new string text
#endif
        {
            get { return base.text; }
            set
            {
                if (originalText == value)
                    return;

                originalText = value;

                // A direct assignment supersedes any earlier inherited SetText write.
                lastProcessedText = base.text;

                UpdateText();
            }
        }

        public string OriginalText
        {
            get { return originalText; }
        }

        public bool PreserveNumbers
        {
            get { return preserveNumbers; }
            set
            {
                if (preserveNumbers == value)
                    return;

                preserveNumbers = value;
                havePropertiesChanged = true;
            }
        }

        public bool Farsi
        {
            get { return farsi; }
            set
            {
                if (farsi == value)
                    return;

                farsi = value;
                havePropertiesChanged = true;
            }
        }

        public bool FixTags
        {
            get { return fixTags; }
            set
            {
                if (fixTags == value)
                    return;

                fixTags = value;
                havePropertiesChanged = true;
            }
        }

        public bool ForceFix
        {
            get { return forceFix; }
            set
            {
                if (forceFix == value)
                    return;

                forceFix = value;
                havePropertiesChanged = true;
            }
        }

        [SerializeField] protected bool preserveNumbers;

        [SerializeField] protected bool farsi = true;

        [SerializeField] [TextArea(3, 10)] protected string originalText;

        [SerializeField] protected bool fixTags = true;

        [SerializeField] protected bool forceFix;

        protected readonly FastStringBuilder finalText = new FastStringBuilder(RTLSupport.DefaultBufferSize);
        private string lastProcessedText;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (lastProcessedText == null)
            {
                // Handles SetText written while an object was initially inactive.
                string visible = base.text;
                if (!string.IsNullOrEmpty(visible) && visible != originalText && visible != GetFixedText(originalText ?? "") &&
                    (string.IsNullOrEmpty(originalText) || !HasPresentationForms(visible)))
                    originalText = visible;
                lastProcessedText = visible;
            }
            // TMP may consume its dirty flag while enabling/rebuilding the
            // canvas. Shape serialized labels now, before the first render.
            UpdateText();
        }

        private static bool HasPresentationForms(string text)
        {
            foreach (char c in text)
                if ((c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF')) return true;
            return false;
        }

        public void ResetTextWriteTracking() => lastProcessedText = base.text;

        protected void Update()
        {
            if (havePropertiesChanged)
            {
                UpdateText();
            }
        }

        public void UpdateText()
        {
            // TMP.SetText is not virtual and writes the base backing string directly.
            // Preserve that source before the RTL update would otherwise overwrite it.
            if (lastProcessedText != null && base.text != lastProcessedText)
                originalText = base.text;
            if (originalText == null)
                originalText = "";

            if (ForceFix == false && TextUtils.IsRTLInput(originalText) == false)
            {
                isRightToLeftText = false;
                base.text = originalText;
            } else
            {
                isRightToLeftText = true;
                base.text = GetFixedText(originalText);
            }

            lastProcessedText = base.text;
            havePropertiesChanged = true;
        }

        private string GetFixedText(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            finalText.Clear();
            RTLSupport.FixRTL(input, finalText, farsi, fixTags, preserveNumbers);
            finalText.Reverse();
            return finalText.ToString();
        }
    }
}
