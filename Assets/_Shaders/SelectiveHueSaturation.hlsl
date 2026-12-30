#ifndef HOKM_SELECTIVE_HUE_SATURATION_INCLUDED
#define HOKM_SELECTIVE_HUE_SATURATION_INCLUDED

float SelectiveHueWeight(float hue, float4 bounds)
{
    // Stops are ordered in degrees and may extend across the red seam.
    float offset = frac((hue - bounds.x) / 360.0) * 360.0;
    float span = bounds.w - bounds.x;
    float fadeIn = bounds.y - bounds.x;
    float fadeOut = bounds.w - bounds.z;
    float rising = fadeIn > 0.0 ? saturate(offset / fadeIn) : 1.0;
    float falling = fadeOut > 0.0 ? saturate((span - offset) / fadeOut) : 1.0;
    return offset <= span ? min(rising, falling) : 0.0;
}

float3 SelectiveHueSaturation(float3 source, float4 bounds, float hueShift, float saturationShift, float lightnessShift,
    float smoothBlend)
{
    if (hueShift == 0.0 && saturationShift == 0.0 && lightnessShift == 0.0)
        return source;

    // Edit in the same encoded sRGB space as an sRGB image document.
    float3 rgb = source;
    #if !defined(UNITY_COLORSPACE_GAMMA)
    rgb = lerp(12.92 * source, 1.055 * pow(max(source, 0.0), 1.0 / 2.4) - 0.055,
        step(0.0031308, source));
    #endif

    float high = max(rgb.r, max(rgb.g, rgb.b));
    float low = min(rgb.r, min(rgb.g, rgb.b));
    float chroma = high - low;
    if (chroma <= 0.000001)
        return source;

    float hue;
    if (high == rgb.r)
        hue = (rgb.g - rgb.b) / chroma;
    else if (high == rgb.g)
        hue = 2.0 + (rgb.b - rgb.r) / chroma;
    else
        hue = 4.0 + (rgb.r - rgb.g) / chroma;

    float weight = SelectiveHueWeight(hue * 60.0, bounds);
    float coverage = weight;
    bool blendColors = smoothBlend > 0.5;
    if (blendColors)
    {
        // A neutral pixel has no stable hue. Ease it out of the color selection.
        coverage = smoothstep(0.0, 1.0, weight) * smoothstep(1.0 / 255.0, 8.0 / 255.0, chroma);
        weight = 1.0;
    }
    if (coverage == 0.0)
        return source;

    float3 original = rgb;
    // Selective lightness moves the channels toward the pixel's own brightest or darkest channel.
    float lightnessAmount = clamp(lightnessShift * 0.01, -1.0, 1.0) * weight;
    low += chroma * max(lightnessAmount, 0.0);
    high -= chroma * max(-lightnessAmount, 0.0);
    chroma = high - low;

    // Fade the saturation gain itself so both sides of the band taper linearly.
    float amount = clamp(saturationShift * 0.01, -1.0, 1.0);
    float gain = amount > 0.0 ? rcp(max(1.0 - amount, 1.0 / 128.0)) : 1.0 + amount;
    float lightness = (high + low) * 0.5;
    float maxChroma = max(chroma, 2.0 * min(lightness, 1.0 - lightness));
    chroma = min(maxChroma, chroma * lerp(1.0, gain, weight));

    float shiftedHue = hue / 6.0 + hueShift * weight / 360.0;
    float3 wheel = saturate(abs(frac(shiftedHue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
    // Blend toward the finished color so large hue or saturation moves do not introduce intermediate bands.
    rgb = lightness + chroma * (wheel - 0.5);
    if (blendColors)
        rgb = lerp(original, rgb, coverage);

    #if !defined(UNITY_COLORSPACE_GAMMA)
    rgb = lerp(rgb / 12.92, pow(max((rgb + 0.055) / 1.055, 0.0), 2.4), step(0.04045, rgb));
    #endif
    return rgb;
}

#endif
