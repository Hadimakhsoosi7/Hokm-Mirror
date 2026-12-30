using UnityEngine;

namespace Hokm.Shaders
{
    [CreateAssetMenu(fileName = "ColorVariation", menuName = "Hokm/UI/Hue Saturation Color Variation")]
    public sealed class SelectiveHueSaturationVariation : ScriptableObject
    {
        [Header("Color Range")]
        [SerializeField, ColorUsage(false)] private Color targetColor = Color.red;
        [SerializeField, Range(0f, 360f)] private float fullStrengthWidth = 30f;
        [SerializeField, Range(0f, 360f)] private float fadeIn = 30f;
        [SerializeField, Range(0f, 360f)] private float fadeOut = 30f;
        [SerializeField, Tooltip("Smooth Blend reduces color bands at the edges of the selection.")]
        private HueRangeFeather featherMode = HueRangeFeather.SmoothBlend;

        [Header("Adjustment")]
        [SerializeField, Range(-180f, 180f)] private float hueShift = 0f;
        [SerializeField, Range(-100f, 100f)] private float saturationShift = 0f;
        [SerializeField, Range(-100f, 100f)] private float lightness = 0f;

        public Color TargetColor => targetColor;
        public float FullStrengthWidth => fullStrengthWidth;
        public float FadeIn => fadeIn;
        public float FadeOut => fadeOut;
        public HueRangeFeather FeatherMode => featherMode;
        public float HueShift => hueShift;
        public float SaturationShift => saturationShift;
        public float Lightness => lightness;

#if UNITY_EDITOR
        internal int PreviewRevision { get; private set; }

        private void OnValidate()
        {
            PreviewRevision++;
        }
#endif
    }
}
