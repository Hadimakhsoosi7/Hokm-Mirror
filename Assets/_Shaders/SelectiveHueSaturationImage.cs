using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Shaders
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    [AddComponentMenu("Hokm/UI/Selective Hue Saturation Image")]
    public sealed class SelectiveHueSaturationImage : MonoBehaviour, IMaterialModifier
    {
        private const string ShaderName = "Hokm/UI/Selective Hue Saturation";
        private const string ExternalAlphaKeyword = "HOKM_UI_ETC1_ALPHA";
        private static readonly int HueRangeId = Shader.PropertyToID("_HueRange");
        private static readonly int HueShiftId = Shader.PropertyToID("_HueShift");
        private static readonly int SaturationShiftId = Shader.PropertyToID("_SaturationShift");
        private static readonly int LightnessShiftId = Shader.PropertyToID("_LightnessShift");
        private static readonly int HueFeatherId = Shader.PropertyToID("_HueFeather");
        private static readonly int AlphaTextureId = Shader.PropertyToID("_AlphaTex");

        [SerializeField, HideInInspector] private Shader effectShader;
        [SerializeField, Tooltip("Use a saved color variation. Clear it to use the local settings below.")]
        private SelectiveHueSaturationVariation colorVariation;

        [Header("Color Range")]
        [SerializeField, ColorUsage(false), Tooltip("Sample a color from the sprite to center the range on its hue.")]
        private Color targetColor = Color.red;
        [SerializeField, Range(0f, 360f), Tooltip("Width of the band at full strength, in degrees.")]
        private float fullStrengthWidth = 30f;
        [SerializeField, Range(0f, 360f), Tooltip("Degrees to fade in before the full-strength band.")]
        private float fadeIn = 30f;
        [SerializeField, Range(0f, 360f), Tooltip("Degrees to fade out after the full-strength band.")]
        private float fadeOut = 30f;
        [SerializeField, Tooltip("Smooth Blend reduces color bands at the edges of the selection.")]
        private HueRangeFeather featherMode = HueRangeFeather.SmoothBlend;

        [Header("Adjustment")]
        [SerializeField, Range(-180f, 180f), Tooltip("Hue rotation in degrees.")]
        private float hueShift;
        [SerializeField, Range(-100f, 100f), Tooltip("Change in saturation, as a percentage.")]
        private float saturationShift;
        [SerializeField, Range(-100f, 100f), Tooltip("Darken or brighten the selected hue range.")]
        private float lightness;

        private Image image;
        private Material effectMaterial;
        private bool refreshPending;

#if UNITY_EDITOR
        private int previewRevision;
#endif

        private Image Image => image ? image : image = GetComponent<Image>();

        private void Reset()
        {
            effectShader = Shader.Find(ShaderName);
        }

        private void OnEnable()
        {
            Image.SetMaterialDirty();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += RefreshVariationPreview;
#endif
        }

        private void OnValidate()
        {
            refreshPending = true;
        }

        private void Update()
        {
            if (!refreshPending)
                return;

            refreshPending = false;
            Image.SetMaterialDirty();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= RefreshVariationPreview;
#endif
            if (Image)
                Image.SetMaterialDirty();
            ReleaseEffectMaterial();
        }

#if UNITY_EDITOR
        private void RefreshVariationPreview()
        {
            if (!colorVariation || previewRevision == colorVariation.PreviewRevision)
                return;

            previewRevision = colorVariation.PreviewRevision;
            Image.SetMaterialDirty();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        public SelectiveHueSaturationVariation ColorVariation => colorVariation;

        public void SetColorVariation(SelectiveHueSaturationVariation variation)
        {
            colorVariation = variation;
            Image.SetMaterialDirty();
        }

        public void SetRange(Color color, float fullWidth = 30f, float leftFade = 30f, float rightFade = 30f)
        {
            CopyVariationToLocalSettings();
            targetColor = color;
            fullStrengthWidth = Mathf.Clamp(fullWidth, 0f, 360f);
            fadeIn = Mathf.Clamp(leftFade, 0f, 360f);
            fadeOut = Mathf.Clamp(rightFade, 0f, 360f);
            Image.SetMaterialDirty();
        }

        public void SetAdjustment(float hueDegrees, float saturationPercent)
        {
            CopyVariationToLocalSettings();
            hueShift = Mathf.Clamp(hueDegrees, -180f, 180f);
            saturationShift = Mathf.Clamp(saturationPercent, -100f, 100f);
            Image.SetMaterialDirty();
        }

        public void SetLightness(float lightnessPercent)
        {
            CopyVariationToLocalSettings();
            lightness = Mathf.Clamp(lightnessPercent, -100f, 100f);
            Image.SetMaterialDirty();
        }

        private void CopyVariationToLocalSettings()
        {
            if (!colorVariation)
                return;

            targetColor = colorVariation.TargetColor;
            fullStrengthWidth = colorVariation.FullStrengthWidth;
            fadeIn = colorVariation.FadeIn;
            fadeOut = colorVariation.FadeOut;
            featherMode = colorVariation.FeatherMode;
            hueShift = colorVariation.HueShift;
            saturationShift = colorVariation.SaturationShift;
            lightness = colorVariation.Lightness;
            colorVariation = null;
        }

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!isActiveAndEnabled || !baseMaterial)
                return baseMaterial;

            var variation = colorVariation;
            Vector4 bounds = variation
                ? SelectiveHueRange.FromSettings(variation.TargetColor, variation.FullStrengthWidth, variation.FadeIn, variation.FadeOut)
                : SelectiveHueRange.FromSettings(targetColor, fullStrengthWidth, fadeIn, fadeOut);
            float appliedHue = variation ? variation.HueShift : hueShift;
            float appliedSaturation = variation ? variation.SaturationShift : saturationShift;
            float appliedLightness = variation ? variation.Lightness : lightness;
            float appliedFeather = (float)(variation ? variation.FeatherMode : featherMode);

            Sprite sprite = Image.overrideSprite;
            Texture2D alpha = sprite ? sprite.associatedAlphaSplitTexture : null;

            // A Mask on this Image can cache a stencil copy keyed by the source material.
            if (effectMaterial && Image.TryGetComponent(out Mask mask) && mask.IsActive()
                && (effectMaterial.GetVector(HueRangeId) != bounds || effectMaterial.GetFloat(HueShiftId) != appliedHue
                    || effectMaterial.GetFloat(SaturationShiftId) != appliedSaturation
                    || effectMaterial.GetFloat(LightnessShiftId) != appliedLightness
                    || effectMaterial.GetFloat(HueFeatherId) != appliedFeather
                    || effectMaterial.GetTexture(AlphaTextureId) != alpha))
                ReleaseEffectMaterial();

            if (!effectMaterial)
            {
                Shader shader = effectShader ? effectShader : Shader.Find(ShaderName);
                if (!shader)
                    return baseMaterial;

                effectMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            effectMaterial.CopyMatchingPropertiesFromMaterial(baseMaterial);
            effectMaterial.SetVector(HueRangeId, bounds);
            effectMaterial.SetFloat(HueShiftId, appliedHue);
            effectMaterial.SetFloat(SaturationShiftId, appliedSaturation);
            effectMaterial.SetFloat(LightnessShiftId, appliedLightness);
            effectMaterial.SetFloat(HueFeatherId, appliedFeather);
            effectMaterial.SetTexture(AlphaTextureId, alpha);
            if (alpha)
                effectMaterial.EnableKeyword(ExternalAlphaKeyword);
            else
                effectMaterial.DisableKeyword(ExternalAlphaKeyword);

            return effectMaterial;
        }

        private void ReleaseEffectMaterial()
        {
            if (!effectMaterial)
                return;

            if (Application.IsPlaying(gameObject))
                Destroy(effectMaterial);
            else
                DestroyImmediate(effectMaterial);

            effectMaterial = null;
        }
    }
}
