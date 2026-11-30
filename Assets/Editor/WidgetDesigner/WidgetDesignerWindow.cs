using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hokm.EditorWidgets
{
    internal sealed partial class WidgetDesignerWindow : EditorWindow
    {
        [SerializeField] private WidgetLayout layout;
        [SerializeField] private int selectedLayer = -1;
        [SerializeField] private bool showGuides = true;
        private Vector2 layersScroll;
        private Vector2 inspectorScroll;

        [MenuItem("Tools/Hokm/Widget Designer")]
        private static void Open()
        {
            var window = GetWindow<WidgetDesignerWindow>("Widget Designer");
            window.minSize = new Vector2(740, 410);
        }

        [UnityEditor.Callbacks.OnOpenAsset]
        private static bool OpenLayout(int instanceId, int line)
        {
            if (!(EditorUtility.EntityIdToObject(instanceId) is WidgetLayout asset))
                return false;

            Open();
            GetWindow<WidgetDesignerWindow>().SelectLayout(asset);
            return true;
        }

        private void OnEnable() => Undo.undoRedoPerformed += Repaint;
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            sdfPreview?.Cleanup();
            sdfPreview = null;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("New", EditorStyles.toolbarDropDown, GUILayout.Width(54)))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Blank"), false, () => CreateLayout(false));
                    menu.AddItem(new GUIContent("Daily Win"), false, () => CreateLayout(true));
                    menu.ShowAsContext();
                }

                var asset = (WidgetLayout)EditorGUILayout.ObjectField(layout, typeof(WidgetLayout), false);
                if (asset != layout)
                {
                    SelectLayout(asset);
                    GUIUtility.ExitGUI();
                }

                using (new EditorGUI.DisabledScope(!layout))
                {
                    if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(54)))
                        AssetDatabase.SaveAssetIfDirty(layout);

                    showGuides = GUILayout.Toggle(showGuides, "Guides", EditorStyles.toolbarButton,
                        GUILayout.Width(58));
                }
            }

            if (!layout)
            {
                EditorGUILayout.HelpBox("Create a layout with New, or open a saved Widget Layout asset.", MessageType.Info);
                return;
            }

            int inspectedLayer = selectedLayer;
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawLayerList();
                DrawPreview();
                DrawInspector(inspectedLayer);
            }
        }

        private void SelectLayout(WidgetLayout asset)
        {
            layout = asset;
            selectedLayer = -1;
            layersScroll = inspectorScroll = Vector2.zero;
            Repaint();
        }

        private void CreateLayout(bool dailyWin)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Widget Layout",
                dailyWin ? "Daily Win Widget" : "Widget Layout", "asset", "Choose where to save the widget design.",
                "Assets/Editor/WidgetDesigner");
            if (string.IsNullOrEmpty(path))
                return;

            var asset = CreateInstance<WidgetLayout>();
            if (dailyWin)
            {
                asset.layers.Add(new WidgetLayer
                {
                    id = "table_art", label = "Table art", kind = WidgetLayerKind.Image,
                    bounds = new Rect(0, 94, 360, 86), imageFit = WidgetImageFit.Crop
                });
                asset.layers.Add(new WidgetLayer
                {
                    id = "flame_icon", label = "Flame icon", kind = WidgetLayerKind.Image,
                    bounds = new Rect(238, 20, 34, 38)
                });
                asset.layers.Add(new WidgetLayer
                {
                    id = "streak_count", label = "Streak count", kind = WidgetLayerKind.Text,
                    bounds = new Rect(72, 12, 164, 52), text = "۰ روز", fontSize = 34, bold = true,
                    alignment = TextAnchor.MiddleRight
                });
                asset.layers.Add(new WidgetLayer
                {
                    id = "status_message", label = "Status message", kind = WidgetLayerKind.Text,
                    bounds = new Rect(20, 64, 320, 28), text = "امروز یه دست ببر!", fontSize = 18
                });
            }

            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(asset);
            SelectLayout(asset);
            EditorGUIUtility.PingObject(asset);
        }

        private void DrawLayerList()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(170), GUILayout.ExpandHeight(true)))
            {
                EditorGUILayout.LabelField("Layers", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("+ Text", EditorStyles.miniButtonLeft))
                        AddLayer(WidgetLayerKind.Text);
                    if (GUILayout.Button("+ Image", EditorStyles.miniButtonRight))
                        AddLayer(WidgetLayerKind.Image);
                }

                layersScroll = EditorGUILayout.BeginScrollView(layersScroll, GUILayout.ExpandHeight(true));
                for (int i = layout.layers.Count - 1; i >= 0; i--)
                {
                    WidgetLayer layer = layout.layers[i];
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool visible = EditorGUILayout.Toggle(layer.visible, GUILayout.Width(16));
                        if (visible != layer.visible)
                        {
                            Undo.RecordObject(layout, "Change Layer Visibility");
                            layer.visible = visible;
                            EditorUtility.SetDirty(layout);
                        }

                        var title = new GUIContent(layer.label, layer.kind + " · " + layer.id);
                        if (GUILayout.Toggle(i == selectedLayer, title, EditorStyles.miniButton) && i != selectedLayer)
                            selectedLayer = i;
                    }
                }
                EditorGUILayout.EndScrollView();

                bool hasLayer = HasLayer(selectedLayer);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!hasLayer || selectedLayer == layout.layers.Count - 1))
                        if (GUILayout.Button(new GUIContent("↑", "Bring forward"), EditorStyles.miniButtonLeft))
                            MoveLayer(1);
                    using (new EditorGUI.DisabledScope(!hasLayer || selectedLayer == 0))
                        if (GUILayout.Button(new GUIContent("↓", "Send backward"), EditorStyles.miniButtonRight))
                            MoveLayer(-1);
                }
                using (new EditorGUI.DisabledScope(!hasLayer))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Duplicate", EditorStyles.miniButtonLeft))
                        DuplicateLayer();
                    if (GUILayout.Button("Remove", EditorStyles.miniButtonRight))
                        RemoveLayer();
                }
            }
        }

        private void DrawInspector(int index)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(260), GUILayout.ExpandHeight(true)))
            {
                inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));
                float previousLabelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 91;
                try
                {
                    DrawInspectorFields(index);
                }
                finally
                {
                    EditorGUIUtility.labelWidth = previousLabelWidth;
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private void DrawInspectorFields(int index)
        {
            using var serialized = new SerializedObject(layout);
            EditorGUILayout.LabelField("Canvas", EditorStyles.boldLabel);
            var sizeProperty = serialized.FindProperty("canvasSize");
            Vector2Int size = EditorGUILayout.Vector2IntField("Size", sizeProperty.vector2IntValue);
            if (size != sizeProperty.vector2IntValue)
                sizeProperty.vector2IntValue = new Vector2Int(Mathf.Clamp(size.x, 32, 4096), Mathf.Clamp(size.y, 32, 4096));
            EditorGUILayout.PropertyField(serialized.FindProperty("background"));

            EditorGUILayout.Space(10);
            if (!HasLayer(index))
            {
                EditorGUILayout.LabelField("Select a layer to edit it.", EditorStyles.wordWrappedMiniLabel);
                serialized.ApplyModifiedProperties();
                return;
            }

            var layer = serialized.FindProperty("layers").GetArrayElementAtIndex(index);
            WidgetLayerKind kind = layout.layers[index].kind;
            EditorGUILayout.LabelField(kind == WidgetLayerKind.Text ? "Text layer" : "Image layer", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(layer.FindPropertyRelative("label"), new GUIContent("Name"));
            DrawLayerId(layer.FindPropertyRelative("id"), index);

            var boundsProperty = layer.FindPropertyRelative("bounds");
            Rect bounds = EditorGUILayout.RectField("Bounds", boundsProperty.rectValue);
            if (bounds != boundsProperty.rectValue)
            {
                bounds.size = Vector2.Max(bounds.size, Vector2.one);
                boundsProperty.rectValue = bounds;
            }
            EditorGUILayout.PropertyField(layer.FindPropertyRelative("color"), new GUIContent(
                kind == WidgetLayerKind.Text ? "Text color" : "Tint"));
            EditorGUILayout.Space(6);

            if (kind == WidgetLayerKind.Text)
            {
                var text = layer.FindPropertyRelative("text");
                EditorGUILayout.LabelField("Text");
                text.stringValue = EditorGUILayout.TextArea(text.stringValue, GUILayout.MinHeight(58));
                var sdfFont = layer.FindPropertyRelative("sdfFont");
                EditorGUILayout.PropertyField(sdfFont, new GUIContent("SDF font"));
                if (!sdfFont.objectReferenceValue)
                    EditorGUILayout.PropertyField(layer.FindPropertyRelative("font"));
                var fontSize = layer.FindPropertyRelative("fontSize");
                fontSize.intValue = Mathf.Clamp(EditorGUILayout.IntField("Font size", fontSize.intValue), 1, 512);
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("bold"));
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("alignment"));
            }
            else
            {
                DrawImageFields(layer.FindPropertyRelative("image"));
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("imageFit"), new GUIContent("Sizing"));
                DrawVariants(layer);
            }

            if (serialized.ApplyModifiedProperties())
                Repaint();
        }

        private static void DrawVariants(SerializedProperty layer)
        {
            var variants = layer.FindPropertyRelative("imageVariants");
            EditorGUILayout.PropertyField(variants, new GUIContent("Image variants"), true);
            var selected = layer.FindPropertyRelative("previewVariant");
            if (variants.arraySize == 0)
            {
                selected.intValue = 0;
                return;
            }

            var choices = new string[variants.arraySize + 1];
            Object defaultImage = layer.FindPropertyRelative("image").objectReferenceValue;
            choices[0] = defaultImage ? defaultImage.name + " (default)" : "Default";
            for (int i = 0; i < variants.arraySize; i++)
            {
                Object asset = variants.GetArrayElementAtIndex(i).objectReferenceValue;
                choices[i + 1] = asset ? asset.name : "Empty " + (i + 1);
            }
            selected.intValue = EditorGUILayout.Popup("Preview image",
                Mathf.Clamp(selected.intValue, 0, variants.arraySize), choices);
        }

        private void DrawLayerId(SerializedProperty property, int index)
        {
            string id = EditorGUILayout.DelayedTextField(new GUIContent("Layer ID",
                "Use this unique key to address the layer from code later."), property.stringValue).Trim();
            if (id == property.stringValue)
                return;

            int existing = layout.layers.FindIndex(layer => layer.id == id);
            if (IsValidId(id) && (existing < 0 || existing == index))
                property.stringValue = id;
            else
                ShowNotification(new GUIContent("Use a unique ID such as streak_count."));
        }

        private static bool IsValidId(string id)
        {
            if (id.Length == 0 || id[0] < 'a' || id[0] > 'z')
                return false;

            foreach (char character in id)
                if (!(character >= 'a' && character <= 'z') && !(character >= '0' && character <= '9')
                    && character != '_')
                    return false;
            return true;
        }

        private static void DrawImageFields(SerializedProperty property)
        {
            Object current = property.objectReferenceValue;
            var texture = current as Texture2D;
            var sprite = current as Sprite;
            Object newTexture = EditorGUILayout.ObjectField("Texture", texture, typeof(Texture2D), false);
            Object newSprite = EditorGUILayout.ObjectField("Sprite", sprite, typeof(Sprite), false);
            if (newTexture != texture)
                property.objectReferenceValue = newTexture;
            if (newSprite != sprite)
                property.objectReferenceValue = newSprite;
        }

        private bool HasLayer(int index) => index >= 0 && index < layout.layers.Count;

        private string UniqueId(string prefix)
        {
            string id = prefix;
            for (int suffix = 2; layout.layers.Exists(layer => layer.id == id); suffix++)
                id = prefix + "_" + suffix;
            return id;
        }

        private void AddLayer(WidgetLayerKind kind)
        {
            Undo.RecordObject(layout, "Add Widget Layer");
            var size = new Vector2(Mathf.Min(160, layout.canvasSize.x), Mathf.Min(44, layout.canvasSize.y));
            layout.layers.Add(new WidgetLayer
            {
                id = UniqueId(kind == WidgetLayerKind.Text ? "text" : "image"),
                label = kind.ToString(), kind = kind,
                bounds = new Rect(((Vector2)layout.canvasSize - size) / 2f, size)
            });
            FinishLayerEdit(layout.layers.Count - 1);
        }

        private void DuplicateLayer()
        {
            Undo.RecordObject(layout, "Duplicate Widget Layer");
            WidgetLayer original = layout.layers[selectedLayer];
            WidgetLayer copy = original.Copy();
            copy.id = UniqueId(original.id);
            copy.label += " Copy";
            copy.bounds.position += new Vector2(8, 8);
            layout.layers.Insert(selectedLayer + 1, copy);
            FinishLayerEdit(selectedLayer + 1);
        }

        private void MoveLayer(int offset)
        {
            Undo.RecordObject(layout, "Reorder Widget Layer");
            WidgetLayer layer = layout.layers[selectedLayer];
            layout.layers.RemoveAt(selectedLayer);
            layout.layers.Insert(selectedLayer + offset, layer);
            FinishLayerEdit(selectedLayer + offset);
        }

        private void RemoveLayer()
        {
            Undo.RecordObject(layout, "Remove Widget Layer");
            layout.layers.RemoveAt(selectedLayer);
            FinishLayerEdit(Mathf.Min(selectedLayer, layout.layers.Count - 1));
        }

        private void FinishLayerEdit(int selection)
        {
            selectedLayer = selection;
            EditorUtility.SetDirty(layout);
            Repaint();
            GUIUtility.ExitGUI();
        }
    }
}
