using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PalaceCardsManagerVFX))]
internal sealed class PalaceCardsManagerVFXEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Play Palace Cards Animation"))
                ((PalaceCardsManagerVFX)target).PlayAnimation();
        }
    }
}
