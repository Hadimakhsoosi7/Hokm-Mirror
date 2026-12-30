using UnityEngine;

namespace Hokm.Shaders
{
    public enum HueRangeFeather
    {
        SmoothBlend,
        HueRotation
    }

    public static class SelectiveHueRange
    {
        public static Vector4 FromSettings(Color targetColor, float fullWidth, float fadeIn, float fadeOut)
        {
            Color.RGBToHSV(targetColor, out float hue, out _, out _);
            float width = Mathf.Clamp(fullWidth, 0f, 360f);
            float totalFade = fadeIn + fadeOut;
            float fadeScale = totalFade > 0f ? Mathf.Min(1f, (360f - width) / totalFade) : 1f;
            float center = hue * 360f;
            float innerStart = center - width * 0.5f;
            float innerEnd = center + width * 0.5f;
            return new Vector4(innerStart - fadeIn * fadeScale, innerStart, innerEnd, innerEnd + fadeOut * fadeScale);
        }
    }
}
