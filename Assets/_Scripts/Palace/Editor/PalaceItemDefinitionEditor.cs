using UnityEditor;
using UnityEngine;

namespace AvrinGames.Palace.EditorTools
{
    [CustomEditor(typeof(PalaceItemDefinition))]
    public class PalaceItemDefinitionEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var def = (PalaceItemDefinition)target;
            var cfg = PalaceEditorUtil.LoadConfig();
            if (cfg == null) return;

            EditorGUILayout.Space();
            if (GUILayout.Button("Auto-fit sprite to footprint"))
            {
                Undo.RecordObject(def, "Auto-fit palace sprite");
                def.AutoFitSprite(cfg.cellSize);
                EditorUtility.SetDirty(def);
            }
            if (GUILayout.Button("Add a copy to default layout"))
            {
                if (!PalaceEditorUtil.AddToDefaultLayout(cfg, def))
                    EditorUtility.DisplayDialog("Palace", "No free cells left for this item.", "OK");
                AssetDatabase.SaveAssets();
            }
            var area = GUILayoutUtility.GetRect(10, 220, GUILayout.ExpandWidth(true));
            PalaceEditorUtil.DrawPreview(area, def, cfg.cellSize);
        }
    }
}
