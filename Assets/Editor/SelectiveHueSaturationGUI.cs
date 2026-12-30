using UnityEditor;
using UnityEngine;

namespace Hokm.Shaders.EditorTools
{
    public sealed class SelectiveHueSaturationGUI : ShaderGUI
    {
        private const float HueCircle = 360f;
        private const int HandleControlHint = 17231;
        private const float SpectrumStart = -180f;
        private const string RangeUndo = "Change Hue Range";
        private static readonly Vector4 RedRange = new(-45f, -15f, 15f, 45f);
        private static readonly GUIContent CenterHue = new("Center Hue", "Sample a color to move the entire hue range.");
        private static readonly string[] Presets =
        {
            "Custom", "Reds", "Yellows", "Greens", "Cyans", "Blues", "Magentas"
        };
        private static readonly GUIContent[] Stops =
        {
            new("Outer Start (°)", "Hue where the adjustment starts to fade in."),
            new("Inner Start (°)", "Hue where the adjustment reaches full strength."),
            new("Inner End (°)", "Hue where the adjustment starts to fade out."),
            new("Outer End (°)", "Hue where the adjustment finishes fading out.")
        };

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty range = FindProperty("_HueRange", properties);
            editor.ShaderProperty(FindProperty("_Color", properties), "Tint");
            MaterialProperty hueShift = FindProperty("_HueShift", properties);
            MaterialProperty saturation = FindProperty("_SaturationShift", properties);
            editor.ShaderProperty(hueShift, "Hue Shift (°)");
            editor.ShaderProperty(saturation, "Saturation Shift (%)");
            MaterialProperty lightness = FindProperty("_LightnessShift", properties, false);
            if (lightness != null)
                editor.ShaderProperty(lightness, "Lightness (%)");
            MaterialProperty feather = FindProperty("_HueFeather", properties, false);
            if (feather != null)
                editor.ShaderProperty(feather, "Feather Mode");
            EditorGUILayout.Space();

            using var disabled = new EditorGUI.DisabledScope(range.hasMixedValue);
            Vector4 bounds = range.vectorValue;
            float center = (bounds.y + bounds.z) * 0.5f;
            Color centerColor = Color.HSVToRGB(Mathf.Repeat(center / HueCircle, 1f), 1f, 1f);
            EditorGUI.BeginChangeCheck();
            Color sampled = EditorGUILayout.ColorField(CenterHue, centerColor, true, false, false);
            if (EditorGUI.EndChangeCheck())
            {
                Color.RGBToHSV(sampled, out float hue, out float sampleSaturation, out _);
                if (sampleSaturation > 0f)
                    bounds += Vector4.one * Mathf.DeltaAngle(center, hue * HueCircle);
            }

            bounds = DrawRange(bounds, feather != null && feather.floatValue < 0.5f,
                hueShift.floatValue, saturation.floatValue, lightness != null ? lightness.floatValue : 0f);
            if (bounds != range.vectorValue)
            {
                editor.RegisterPropertyChangeUndo(RangeUndo);
                range.vectorValue = bounds;
                editor.Repaint();
            }
        }

        internal static Vector4 DrawRange(Vector4 bounds, bool smooth, float hueShift, float saturation, float lightness)
        {
            int selected = FindPreset(bounds);
            int preset = EditorGUILayout.Popup("Hue Range Preset", selected, Presets);
            if (preset != selected && preset > 0)
                bounds = RedRange + Vector4.one * ((preset - 1) * 60f);

            Rect graph = EditorGUILayout.GetControlRect(false, 80f);
            graph.xMin += 7f;
            graph.xMax -= 7f;
            bounds = DrawHueRange(graph, bounds, smooth, hueShift, saturation, lightness);

            for (int index = 0; index < Stops.Length; index++)
            {
                float displayed = Mathf.Repeat(bounds[index], HueCircle);
                EditorGUI.BeginChangeCheck();
                float entered = EditorGUILayout.DelayedFloatField(Stops[index], displayed);
                if (EditorGUI.EndChangeCheck() && !float.IsNaN(entered) && !float.IsInfinity(entered))
                {
                    GetStopLimits(bounds, index, out float min, out float max);
                    float mid = (min + max) * 0.5f;
                    float unwrapped = mid + Mathf.DeltaAngle(mid, entered);
                    bounds[index] = Mathf.Clamp(unwrapped, min, max);
                }
            }
            return bounds;
        }

        private static int FindPreset(Vector4 bounds)
        {
            for (int index = 1; index < Presets.Length; index++)
            {
                Vector4 preset = RedRange + Vector4.one * ((index - 1) * 60f);
                float shift = Mathf.Round((bounds.x - preset.x) / HueCircle) * HueCircle;
                if (bounds == preset + Vector4.one * shift)
                    return index;
            }
            return 0;
        }

        private static Vector4 DrawHueRange(Rect graph, Vector4 bounds, bool smooth, float hueShift, float saturation, float lightness)
        {
            const float spectrumY = 32f;
            const float spectrumHeight = 8f;
            const float outputY = spectrumY + spectrumHeight + 2f;
            const float handlesY = outputY + spectrumHeight;
            if (graph.width <= 0f)
                return bounds;

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(graph.x, graph.y, graph.width, spectrumY), new Color(0.16f, 0.16f, 0.16f));
                const int samples = 120;
                float width = graph.width / samples;
                for (int sample = 0; sample < samples; sample++)
                {
                    float hue = SpectrumStart + (sample + 0.5f) / samples * HueCircle;
                    Color color = Color.HSVToRGB(Mathf.Repeat(hue / HueCircle, 1f), 1f, 1f);
                    float x = graph.x + sample * width;
                    float weight = GetWeight(hue, bounds);
                    if (smooth)
                        weight = Mathf.SmoothStep(0f, 1f, weight);
                    float barHeight = weight * (spectrumY - 2f);
                    EditorGUI.DrawRect(new Rect(x, graph.y + spectrumY - barHeight, width + 0.5f, barHeight), color);
                    EditorGUI.DrawRect(new Rect(x, graph.y + spectrumY, width + 0.5f, spectrumHeight), color);
                    Color output = PreviewColor(color, hue, weight, smooth, hueShift, saturation, lightness);
                    EditorGUI.DrawRect(new Rect(x, graph.y + outputY, width + 0.5f, spectrumHeight), output);
                }
            }

            Rect band = new(graph.x, graph.y, graph.width, spectrumY + spectrumHeight);
            GUI.Label(band, new GUIContent(string.Empty, "Drag the selected band to move the whole range."), GUIStyle.none);
            Rect outputStrip = new(graph.x, graph.y + outputY, graph.width, spectrumHeight);
            GUI.Label(outputStrip, new GUIContent(string.Empty, "Adjusted spectrum"), GUIStyle.none);
            Event current = Event.current;
            int bandId = GUIUtility.GetControlID(HandleControlHint + Stops.Length, FocusType.Passive);
            float mouseHue = SpectrumStart + (current.mousePosition.x - graph.x) / graph.width * HueCircle;
            bool overBand = band.Contains(current.mousePosition) && GetWeight(mouseHue, bounds) > 0f;
            if (overBand)
                EditorGUIUtility.AddCursorRect(band, MouseCursor.ResizeHorizontal);
            switch (current.GetTypeForControl(bandId))
            {
                case EventType.MouseDown when GUI.enabled && current.button == 0 && overBand:
                    GUIUtility.hotControl = bandId;
                    current.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == bandId:
                    bounds += Vector4.one * (current.delta.x / graph.width * HueCircle);
                    current.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == bandId:
                    GUIUtility.hotControl = 0;
                    current.Use();
                    break;
            }

            for (int index = 0; index < Stops.Length; index++)
            {
                float x = graph.x + Mathf.Repeat(bounds[index] - SpectrumStart, HueCircle) / HueCircle * graph.width;
                Rect handle = new(x - 5f, graph.y + handlesY + index * 7f, 10f, 7f);
                int id = GUIUtility.GetControlID(HandleControlHint + index, FocusType.Passive);
                EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeHorizontal);

                switch (current.GetTypeForControl(id))
                {
                    case EventType.Repaint:
                        Color marker = index == 0 || index == 3 ? Color.gray : Color.white;
                        if (GUIUtility.hotControl == id)
                            marker = new Color(0.45f, 0.8f, 1f);
                        EditorGUI.DrawRect(new Rect(x, graph.y + handlesY - 2f, 1f, handle.y - graph.y - handlesY + 2f), marker);
                        EditorGUI.DrawRect(new Rect(handle.x, handle.y, handle.width, handle.height - 1f), marker);
                        break;
                    case EventType.MouseDown when GUI.enabled && current.button == 0 && handle.Contains(current.mousePosition):
                        GUIUtility.hotControl = id;
                        current.Use();
                        break;
                    case EventType.MouseDrag when GUIUtility.hotControl == id:
                        GetStopLimits(bounds, index, out float min, out float max);
                        bounds[index] = Mathf.Clamp(bounds[index] + current.delta.x / graph.width * HueCircle, min, max);
                        current.Use();
                        break;
                    case EventType.MouseUp when GUIUtility.hotControl == id:
                        GUIUtility.hotControl = 0;
                        current.Use();
                        break;
                }
            }
            return bounds;
        }

        private static Color PreviewColor(Color original, float hue, float weight, bool smooth,
            float hueShift, float saturation, float lightness)
        {
            if (weight <= 0f)
                return original;

            float adjustment = smooth ? 1f : weight;
            float light = lightness * 0.01f * adjustment;
            float low = Mathf.Max(light, 0f);
            float high = 1f + Mathf.Min(light, 0f);
            float chroma = (high - low) * (1f + Mathf.Min(saturation * 0.01f, 0f) * adjustment);
            float value = (high + low + chroma) * 0.5f;
            float hsvSaturation = value > 0f ? chroma / value : 0f;
            float shiftedHue = Mathf.Repeat((hue + hueShift * adjustment) / HueCircle, 1f);
            Color adjusted = Color.HSVToRGB(shiftedHue, hsvSaturation, value);
            return smooth ? Color.Lerp(original, adjusted, weight) : adjusted;
        }

        private static float GetWeight(float hue, Vector4 bounds)
        {
            float offset = Mathf.Repeat(hue - bounds.x, HueCircle);
            float span = bounds.w - bounds.x;
            if (offset > span)
                return 0f;

            float fadeIn = bounds.y - bounds.x;
            float fadeOut = bounds.w - bounds.z;
            float rising = fadeIn > 0f ? Mathf.Clamp01(offset / fadeIn) : 1f;
            float falling = fadeOut > 0f ? Mathf.Clamp01((span - offset) / fadeOut) : 1f;
            return Mathf.Min(rising, falling);
        }

        private static void GetStopLimits(Vector4 bounds, int index, out float min, out float max)
        {
            min = index == 0 ? bounds.w - HueCircle : bounds[index - 1];
            max = index == 3 ? bounds.x + HueCircle : bounds[index + 1];
        }
    }
}
