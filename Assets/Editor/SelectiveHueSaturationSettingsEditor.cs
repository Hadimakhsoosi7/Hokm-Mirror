using UnityEditor;
using UnityEngine;

namespace Hokm.Shaders.EditorTools
{
    [CustomEditor(typeof(SelectiveHueSaturationImage))]
    [CanEditMultipleObjects]
    public sealed class SelectiveHueSaturationImageEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty variation = serializedObject.FindProperty("colorVariation");
            EditorGUILayout.PropertyField(variation);

            if (variation.hasMultipleDifferentValues)
            {
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (variation.objectReferenceValue is SelectiveHueSaturationVariation preset)
            {
                serializedObject.ApplyModifiedProperties();
                EditorGUILayout.Space();
                EditorGUILayout.LabelField($"Shared variation: {preset.name}", EditorStyles.boldLabel);
                using var settings = new SerializedObject(preset);
                SelectiveHueSaturationSettingsInspector.Draw(settings);
                settings.ApplyModifiedProperties();
                return;
            }

            SelectiveHueSaturationSettingsInspector.Draw(serializedObject);
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(SelectiveHueSaturationVariation))]
    [CanEditMultipleObjects]
    public sealed class SelectiveHueSaturationVariationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SelectiveHueSaturationSettingsInspector.Draw(serializedObject);
            serializedObject.ApplyModifiedProperties();
        }
    }

    internal static class SelectiveHueSaturationSettingsInspector
    {
        internal static void Draw(SerializedObject settings)
        {
            SerializedProperty color = settings.FindProperty("targetColor");
            SerializedProperty width = settings.FindProperty("fullStrengthWidth");
            SerializedProperty fadeIn = settings.FindProperty("fadeIn");
            SerializedProperty fadeOut = settings.FindProperty("fadeOut");
            SerializedProperty feather = settings.FindProperty("featherMode");
            SerializedProperty hueShift = settings.FindProperty("hueShift");
            SerializedProperty saturation = settings.FindProperty("saturationShift");
            SerializedProperty lightness = settings.FindProperty("lightness");

            EditorGUILayout.PropertyField(hueShift);
            EditorGUILayout.PropertyField(saturation);
            EditorGUILayout.PropertyField(lightness);
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(color);
            EditorGUILayout.PropertyField(feather);

            if (color.hasMultipleDifferentValues || width.hasMultipleDifferentValues
                || fadeIn.hasMultipleDifferentValues || fadeOut.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Select a single object to edit its hue range.", MessageType.Info);
                return;
            }

            Vector4 bounds = SelectiveHueRange.FromSettings(color.colorValue, width.floatValue, fadeIn.floatValue, fadeOut.floatValue);
            bool smooth = feather.intValue == (int)HueRangeFeather.SmoothBlend;
            Vector4 updated = SelectiveHueSaturationGUI.DrawRange(bounds, smooth,
                hueShift.floatValue, saturation.floatValue, lightness.floatValue);
            if (updated == bounds)
                return;

            float center = Mathf.Repeat((updated.y + updated.z) * 0.5f, 360f);
            Color.RGBToHSV(color.colorValue, out _, out float sampleSaturation, out float value);
            color.colorValue = sampleSaturation > 0f && value > 0f
                ? Color.HSVToRGB(center / 360f, sampleSaturation, value)
                : Color.HSVToRGB(center / 360f, 1f, 1f);
            width.floatValue = updated.z - updated.y;
            fadeIn.floatValue = updated.y - updated.x;
            fadeOut.floatValue = updated.w - updated.z;
        }
    }
}
