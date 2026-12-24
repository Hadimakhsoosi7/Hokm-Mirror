using UnityEditor;
using UnityEditor.UI;

[CustomEditor(typeof(AvrinGames.Palace.PalaceUpgradeGlow)), CanEditMultipleObjects]
public sealed class PalaceUpgradeGlowEditor : GraphicEditor
{
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        serializedObject.Update();
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("sourceImage"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("silhouetteBakeShader"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("glowRadius"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("phaseOffset"));
        serializedObject.ApplyModifiedProperties();
    }
}
