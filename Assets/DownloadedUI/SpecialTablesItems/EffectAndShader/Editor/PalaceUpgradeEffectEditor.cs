using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PalaceUpgradeEffect))]
public sealed class PalaceUpgradeEffectEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        var effect = (PalaceUpgradeEffect)target;
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to test the upgrade effect.", MessageType.Info);
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying || !effect.isActiveAndEnabled))
        {
            if (GUILayout.Button("Play Upgrade"))
            {
                effect.PlayUpgrade();
            }
        }
    }
}
