using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AvrinGames.Palace.EditorTools
{
    /// <summary>Creates a new furniture item: sprite, grid size, floor flag and animation.</summary>
    public class PalaceItemCreatorWindow : EditorWindow
    {
        PalaceItemDefinition draft;
        SerializedObject so;
        int copies = 1;
        Vector2 scroll;

        [MenuItem("Tools/Palace/Item Creator")]
        static void Open()
        {
            var w = GetWindow<PalaceItemCreatorWindow>("Palace Item");
            w.minSize = new Vector2(380, 620);
        }

        void OnEnable() => NewDraft();

        void OnDisable()
        {
            if (draft != null) DestroyImmediate(draft);
        }

        void NewDraft()
        {
            if (draft != null) DestroyImmediate(draft);
            draft = CreateInstance<PalaceItemDefinition>();
            draft.hideFlags = HideFlags.DontSave;
            so = new SerializedObject(draft);
            copies = 1;
        }

        void OnGUI()
        {
            var cfg = PalaceEditorUtil.LoadConfig();
            if (cfg == null)
            {
                EditorGUILayout.HelpBox("No PalaceConfig yet. Run Tools > Palace > Setup Test Scene first.", MessageType.Warning);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            so.Update();
            var oldSprite = draft.sprite;
            int oldW = draft.width, oldH = draft.height;

            EditorGUILayout.PropertyField(so.FindProperty("sprite"));
            EditorGUILayout.PropertyField(so.FindProperty("id"));
            EditorGUILayout.PropertyField(so.FindProperty("displayName"));
            EditorGUILayout.PropertyField(so.FindProperty("width"));
            EditorGUILayout.PropertyField(so.FindProperty("height"));
            EditorGUILayout.PropertyField(so.FindProperty("isFloorItem"));
            EditorGUILayout.PropertyField(so.FindProperty("spriteSize"));
            EditorGUILayout.PropertyField(so.FindProperty("spriteOffset"));
            if (GUILayout.Button("Auto-fit sprite to footprint")) { so.ApplyModifiedProperties(); draft.AutoFitSprite(cfg.cellSize); so.Update(); }

            var anim = so.FindProperty("animationType");
            EditorGUILayout.PropertyField(anim);
            if (anim.enumValueIndex == (int)PalaceAnimationType.Flipbook)
            {
                EditorGUILayout.PropertyField(so.FindProperty("flipbookFrames"), true);
                EditorGUILayout.PropertyField(so.FindProperty("flipbookFps"));
            }
            else if (anim.enumValueIndex == (int)PalaceAnimationType.Animator)
            {
                EditorGUILayout.PropertyField(so.FindProperty("animatorController"));
            }
            so.ApplyModifiedProperties();

            if (draft.sprite != oldSprite && draft.sprite != null && string.IsNullOrEmpty(draft.id))
            {
                draft.id = draft.sprite.name;
                so.Update();
            }
            if (draft.sprite != oldSprite || draft.width != oldW || draft.height != oldH)
            {
                draft.AutoFitSprite(cfg.cellSize);
                so.Update();
            }

            copies = Mathf.Max(0, EditorGUILayout.IntField("Copies in default layout", copies));

            var area = GUILayoutUtility.GetRect(10, 240, GUILayout.ExpandWidth(true));
            PalaceEditorUtil.DrawPreview(area, draft, cfg.cellSize);
            EditorGUILayout.HelpBox("Green = occupied cells. Pixel fine-tuning is done with Sprite Size and Sprite Offset.", MessageType.None);

            string error = Validate(cfg);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            using (new EditorGUI.DisabledScope(error != null))
                if (GUILayout.Button("Create Item", GUILayout.Height(34))) Create(cfg);

            EditorGUILayout.EndScrollView();
        }

        string Validate(PalaceConfig cfg)
        {
            if (draft.sprite == null) return "Assign a sprite.";
            if (string.IsNullOrWhiteSpace(draft.id)) return "Set a unique id.";
            if (cfg.catalog.Any(d => d != null && d.id == draft.id)) return $"The id '{draft.id}' already exists.";
            if (draft.width > cfg.columns || draft.height > cfg.rows) return "The footprint is larger than the room grid.";
            return null;
        }

        void Create(PalaceConfig cfg)
        {
            PalaceEditorUtil.EnsureFolder(PalaceEditorUtil.ItemsFolder);
            PalaceEditorUtil.EnsureReadable(draft.sprite);
            if (draft.flipbookFrames != null)
                foreach (var f in draft.flipbookFrames) PalaceEditorUtil.EnsureReadable(f);

            var asset = Instantiate(draft);
            asset.hideFlags = HideFlags.None;
            asset.name = draft.id;
            var path = AssetDatabase.GenerateUniqueAssetPath($"{PalaceEditorUtil.ItemsFolder}/{draft.id}.asset");
            AssetDatabase.CreateAsset(asset, path);

            cfg.catalog.Add(asset);
            int placed = 0;
            for (int i = 0; i < copies; i++)
                if (PalaceEditorUtil.AddToDefaultLayout(cfg, asset)) placed++;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            if (placed < copies)
                EditorUtility.DisplayDialog("Palace", $"Only {placed} of {copies} copies fit in the default layout.", "OK");
            Selection.activeObject = asset;
            NewDraft();
        }
    }
}
