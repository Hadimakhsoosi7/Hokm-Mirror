using System;
using System.Collections.Generic;
using System.IO;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AvrinGames.Palace.EditorTools
{
    /// <summary>Builds sample content, the PalaceRoot prefab and the Test scene setup.</summary>
    public static class PalaceSetup
    {
        const string SamplePath = PalaceEditorUtil.Root + "/Sample";
        const string UiPath = PalaceEditorUtil.Root + "/UI";
        const string SfxPath = PalaceEditorUtil.Root + "/Sfx";
        const string PrefabPath = PalaceEditorUtil.Root + "/PalaceRoot.prefab";
        const string ScenePath = "Assets/_Scenes/Test.unity";
        const string FontPath = "Assets/_Assets/Fonts/Lalezar-Fixed SDF.asset";

        static readonly Color Burgundy = Hex("4F0A16");
        static readonly Color BurgundyLight = Hex("8E1A2D");
        static readonly Color Dark = Hex("2A050B");
        static readonly Color Gold = Hex("F0C36A");
        static readonly Color GoldDeep = Hex("C9954A");
        static readonly Color Green = Hex("2FB866");
        static readonly Color Red = Hex("C72A40");
        static readonly Color Cream = Hex("F3D9A8");

        static TMP_FontAsset font;

        [Serializable] class ManifestItem { public string id, name; public int x, y, w, h; public bool floor; public float sx, sy, sw, sh; }
        [Serializable] class Manifest { public float roomW, roomH, gridX, gridY, cell; public int cols, rows; public List<ManifestItem> items; }

        [MenuItem("Tools/Palace/Setup Test Scene")]
        public static void SetupAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(PrefabPath) && !EditorUtility.DisplayDialog("Palace",
                    "PalaceRoot.prefab already exists and will be rebuilt, replacing manual changes to it. Continue?", "Rebuild", "Cancel"))
                return;

            AssetDatabase.Refresh();
            ConfigureImports();
            var cfg = BuildContent();
            var prefab = BuildPrefab(cfg);
            SetupScene(prefab);
            Debug.Log("[Palace] Setup finished. Press Play in the Test scene.");
        }

        [MenuItem("Tools/Palace/Clear Saved Data")]
        static void ClearSave()
        {
            var cfg = PalaceEditorUtil.LoadConfig();
            if (cfg == null) return;
            PlayerPrefs.DeleteKey(cfg.saveKey);
            PlayerPrefs.Save();
            Debug.Log("[Palace] Saved layouts cleared.");
        }

        // ---------- Imports ----------

        static void ConfigureImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SamplePath }))
                PalaceEditorUtil.EnsureSpriteImport(AssetDatabase.GUIDToAssetPath(guid), !AssetDatabase.GUIDToAssetPath(guid).EndsWith("room.png"));

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiPath }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                Vector4? border = name switch
                {
                    "panel" => new Vector4(36, 36, 36, 36),
                    "button" => new Vector4(22, 22, 22, 22),
                    "cell" => new Vector4(10, 10, 10, 10),
                    "frame" => new Vector4(18, 18, 18, 18),
                    _ => (Vector4?)null
                };
                PalaceEditorUtil.EnsureSpriteImport(path, false, border);
            }
        }

        static Sprite Ui(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UiPath}/{name}.png");
        static AudioClip Sfx(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxPath}/{name}.wav");

        // ---------- Content ----------

        static PalaceConfig BuildContent()
        {
            PalaceEditorUtil.EnsureFolder(PalaceEditorUtil.ItemsFolder);
            var json = File.ReadAllText($"{SamplePath}/palace_manifest.json");
            var m = JsonUtility.FromJson<Manifest>(json);

            var cfg = PalaceEditorUtil.LoadConfig();
            bool isNew = cfg == null;
            if (isNew)
            {
                cfg = ScriptableObject.CreateInstance<PalaceConfig>();
                AssetDatabase.CreateAsset(cfg, PalaceEditorUtil.ConfigPath);
            }
            if (!isNew) return cfg; // Keep tuned settings and items on later runs.

            cfg.roomSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SamplePath}/room.png");
            cfg.roomSize = new Vector2(m.roomW, m.roomH);
            cfg.gridOrigin = new Vector2(m.gridX, m.gridY);
            cfg.cellSize = m.cell;
            cfg.columns = m.cols;
            cfg.rows = m.rows;

            foreach (var it in m.items)
            {
                var path = $"{PalaceEditorUtil.ItemsFolder}/{it.id}.asset";
                var def = AssetDatabase.LoadAssetAtPath<PalaceItemDefinition>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<PalaceItemDefinition>();
                    AssetDatabase.CreateAsset(def, path);
                }
                def.id = it.id;
                def.displayName = it.name;
                def.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SamplePath}/{it.id}.png");
                def.width = it.w;
                def.height = it.h;
                def.isFloorItem = it.floor;
                def.spriteSize = new Vector2(it.sw, it.sh);
                def.spriteOffset = new Vector2(it.sx - (m.gridX + it.x * m.cell), it.sy - (m.gridY + it.y * m.cell));
                EditorUtility.SetDirty(def);

                cfg.catalog.Add(def);
                cfg.defaultLayout.Add(new PalaceDefaultPlacement { uid = it.id, item = def, x = it.x, y = it.y });
            }
            PalaceEditorUtil.SortDefaultLayout(cfg);
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        // ---------- Prefab ----------

        static GameObject BuildPrefab(PalaceConfig cfg)
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            var root = Rect("PalaceRoot", null);
            Stretch(root);
            Img(Stretched("Background", root), null, Dark);

            var controller = root.gameObject.AddComponent<PalaceController>();
            Wire(controller, ("config", cfg));

            var safe = Rect("SafeArea", root);
            Stretch(safe);
            safe.gameObject.AddComponent<PalaceSafeArea>();

            // Stage and board
            var stage = Rect("Stage", safe);
            Stretch(stage, 0, 196, 0, 0);
            var surface = stage.gameObject.AddComponent<Image>();
            surface.color = new Color(0, 0, 0, 0);

            var boardRt = Rect("Board", stage);
            boardRt.anchorMin = boardRt.anchorMax = new Vector2(0.5f, 1f);
            boardRt.pivot = new Vector2(0.5f, 1f);
            boardRt.sizeDelta = cfg.roomSize;
            var board = boardRt.gameObject.AddComponent<PalaceBoardView>();

            var room = Img(Stretched("Room", boardRt), cfg.roomSprite, Color.white);
            var occupied = Stretched("Occupied", boardRt);
            var gridGo = Rect("Grid", boardRt);
            var grid = gridGo.gameObject.AddComponent<RawImage>();
            grid.raycastTarget = false;
            var gridGroup = gridGo.gameObject.AddComponent<CanvasGroup>();
            gridGroup.blocksRaycasts = false;
            var select = Img(Rect("SelectedFootprint", boardRt), Ui("cell"), Gold, Image.Type.Sliced);
            var items = Stretched("Items", boardRt);
            var ghost = Img(Rect("Ghost", boardRt), Ui("cell"), Color.white, Image.Type.Sliced);
            var fx = Stretched("Fx", boardRt);

            Wire(board, ("controller", controller), ("stage", stage), ("room", room), ("grid", grid), ("gridGroup", gridGroup),
                ("occupiedLayer", occupied), ("itemsLayer", items), ("selectRect", select), ("ghost", ghost), ("cellSprite", Ui("cell")));

            // Feedback
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var feedback = root.gameObject.AddComponent<PalaceFeedback>();
            Wire(feedback, ("audioSource", audio), ("liftClip", Sfx("lift")), ("dropClip", Sfx("drop")), ("tickClip", Sfx("tick")),
                ("errorClip", Sfx("error")), ("flipClip", Sfx("flip")), ("fxLayer", fx), ("puffSprite", Ui("puff")));

            // Status line and bottom bar
            var statusRt = Rect("Status", safe);
            statusRt.anchorMin = new Vector2(0, 0); statusRt.anchorMax = new Vector2(1, 0);
            statusRt.pivot = new Vector2(0.5f, 0);
            statusRt.anchoredPosition = new Vector2(0, 152);
            statusRt.sizeDelta = new Vector2(0, 44);
            var status = Txt(statusRt, "", 30, Cream);

            var barRt = Rect("EditBar", safe);
            barRt.anchorMin = new Vector2(0, 0); barRt.anchorMax = new Vector2(1, 0);
            barRt.pivot = new Vector2(0.5f, 0);
            barRt.anchoredPosition = new Vector2(0, 8);
            barRt.sizeDelta = new Vector2(-28, 142);
            Img(barRt, Ui("panel"), Burgundy, Image.Type.Sliced).raycastTarget = true;
            Border(barRt, GoldDeep);
            var barGroup = barRt.gameObject.AddComponent<CanvasGroup>();
            var row = barRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.spacing = 12;

            var redo = BarButton(barRt, "Redo", "ic_redo", "جلو", BurgundyLight, out _);
            var undo = BarButton(barRt, "Undo", "ic_undo", "برگشت", BurgundyLight, out _);
            var gridBtn = BarButton(barRt, "Grid", "ic_grid", "شبکه", BurgundyLight, out var gridIcon);
            var done = BarButton(barRt, "Done", "ic_check", "تمام", Green, out _);
            var slotsBtn = BarButton(barRt, "Slots", "ic_save", "اسلات‌ها", BurgundyLight, out _);
            var reset = BarButton(barRt, "Reset", "ic_reset", "ریست", BurgundyLight, out _);

            // Overlays
            var tools = BuildTools(stage, board, controller, feedback);
            var slots = BuildSlots(safe, out var slotRows);
            var dialog = BuildDialog(safe);
            var toast = BuildToast(safe);

            Wire(slots, ("controller", controller), ("feedback", feedback), ("toast", toast), ("dialog", dialog));
            WireArray(slots, "rows", slotRows);

            var interaction = stage.gameObject.AddComponent<PalaceInteraction>();
            Wire(interaction, ("controller", controller), ("board", board), ("feedback", feedback), ("toast", toast));

            var editBar = barRt.gameObject.AddComponent<PalaceEditBar>();
            Wire(editBar, ("controller", controller), ("board", board), ("feedback", feedback), ("toast", toast), ("dialog", dialog),
                ("slotsPanel", slots), ("bar", barRt), ("barGroup", barGroup), ("status", status), ("done", done), ("grid", gridBtn),
                ("undo", undo), ("redo", redo), ("reset", reset), ("slots", slotsBtn), ("gridIcon", gridIcon));

            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        static PalaceToolsPopup BuildTools(RectTransform stage, PalaceBoardView board, PalaceController controller, PalaceFeedback feedback)
        {
            var panel = Rect("ToolsPanel", stage);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(590, 186);
            Img(panel, Ui("panel"), Burgundy, Image.Type.Sliced).raycastTarget = true;
            Border(panel, Gold);

            var labelRt = Rect("Label", panel);
            labelRt.anchorMin = new Vector2(0, 1); labelRt.anchorMax = new Vector2(1, 1);
            labelRt.pivot = new Vector2(0.5f, 1);
            labelRt.anchoredPosition = new Vector2(0, -8);
            labelRt.sizeDelta = new Vector2(-24, 50);
            var label = Txt(labelRt, "", 30, Color.white);

            var rowRt = Rect("Row", panel);
            rowRt.anchorMin = new Vector2(0, 0); rowRt.anchorMax = new Vector2(1, 0);
            rowRt.pivot = new Vector2(0.5f, 0);
            rowRt.anchoredPosition = new Vector2(0, 14);
            rowRt.sizeDelta = new Vector2(0, 104);
            var row = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.spacing = 10;

            var back = IconButton(rowRt, "Back", "ic_back", BurgundyLight, 102);
            var down = IconButton(rowRt, "Down", "ic_down", BurgundyLight, 102);
            var up = IconButton(rowRt, "Up", "ic_up", BurgundyLight, 102);
            var front = IconButton(rowRt, "Front", "ic_front", BurgundyLight, 102);
            var flip = IconButton(rowRt, "Flip", "ic_flip", GoldDeep, 102);

            var popup = stage.gameObject.AddComponent<PalaceToolsPopup>();
            Wire(popup, ("controller", controller), ("board", board), ("feedback", feedback), ("panel", panel), ("label", label),
                ("back", back), ("down", down), ("up", up), ("front", front), ("flip", flip));
            return popup;
        }

        static PalaceSlotsPanel BuildSlots(RectTransform parent, out PalaceSlotRow[] rows)
        {
            var host = Rect("SlotsPanel", parent);
            Stretch(host);
            var group = host.gameObject.AddComponent<CanvasGroup>();
            var backdrop = Backdrop(host);

            var sheet = Rect("Sheet", host);
            sheet.anchorMin = new Vector2(0, 0); sheet.anchorMax = new Vector2(1, 0);
            sheet.pivot = new Vector2(0.5f, 0);
            sheet.sizeDelta = new Vector2(0, 1260);
            Img(sheet, Ui("panel"), Burgundy, Image.Type.Sliced).raycastTarget = true;
            Border(sheet, Gold);

            var titleRt = Rect("Title", sheet);
            titleRt.anchorMin = new Vector2(0, 1); titleRt.anchorMax = new Vector2(1, 1);
            titleRt.pivot = new Vector2(0.5f, 1);
            titleRt.anchoredPosition = new Vector2(0, -26);
            titleRt.sizeDelta = new Vector2(-180, 70);
            Txt(titleRt, "اسلات‌های چیدمان", 48, Gold);

            var close = IconButton(sheet, "Close", "ic_check", BurgundyLight, 84);
            var closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(0, 1);
            closeRt.pivot = new Vector2(0, 1);
            closeRt.anchoredPosition = new Vector2(24, -20);

            rows = new PalaceSlotRow[3];
            for (int i = 0; i < rows.Length; i++) rows[i] = BuildSlotRow(sheet, i);

            var panel = host.gameObject.AddComponent<PalaceSlotsPanel>();
            Wire(panel, ("group", group), ("sheet", sheet), ("backdrop", backdrop), ("close", close));
            return panel;
        }

        static PalaceSlotRow BuildSlotRow(RectTransform sheet, int index)
        {
            var rowRt = Rect($"Slot{index + 1}", sheet);
            rowRt.anchorMin = new Vector2(0, 1); rowRt.anchorMax = new Vector2(1, 1);
            rowRt.pivot = new Vector2(0.5f, 1);
            rowRt.anchoredPosition = new Vector2(0, -120 - index * 370);
            rowRt.sizeDelta = new Vector2(-48, 350);
            Img(rowRt, Ui("button"), new Color(0, 0, 0, 0.28f), Image.Type.Sliced);
            var frameRt = Stretched("Frame", rowRt);
            var frame = Img(frameRt, Ui("frame"), Gold, Image.Type.Sliced);

            // Thumbnail
            var mini = Rect("Preview", rowRt);
            mini.anchorMin = mini.anchorMax = new Vector2(1, 0.5f);
            mini.pivot = new Vector2(1, 0.5f);
            mini.anchoredPosition = new Vector2(-22, 0);
            mini.sizeDelta = new Vector2(190, 306);
            Img(mini, null, new Color(0, 0, 0, 0.3f));
            mini.gameObject.AddComponent<RectMask2D>();
            var miniRoom = Img(Stretched("Room", mini), null, Color.white);
            var content = Stretched("Content", mini);
            var emptyRt = Stretched("Empty", mini);
            Txt(emptyRt, "+", 90, Cream);
            var previewComp = mini.gameObject.AddComponent<PalaceMiniPreview>();
            Wire(previewComp, ("content", content), ("room", miniRoom));

            var title = RightText(rowRt, "Title", 40, -24, 60, Color.white);
            var subtitle = RightText(rowRt, "Subtitle", 28, -92, 44, Cream);

            var acts = Rect("Actions", rowRt);
            acts.anchorMin = new Vector2(0, 0); acts.anchorMax = new Vector2(1, 0);
            acts.pivot = new Vector2(0.5f, 0);
            acts.offsetMin = new Vector2(20, 26);
            acts.offsetMax = new Vector2(-232, 122);
            var row = acts.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleRight;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.spacing = 12;

            var delete = IconButton(acts, "Delete", "ic_trash", Red, 92);
            var save = TextButton(acts, "Save", "ذخیره", GoldDeep, 340, 92, out var saveLabel);
            var load = TextButton(acts, "Load", "بارگذاری", Green, 190, 92, out _);

            var comp = rowRt.gameObject.AddComponent<PalaceSlotRow>();
            Wire(comp, ("preview", previewComp), ("title", title), ("subtitle", subtitle), ("saveLabel", saveLabel),
                ("load", load), ("save", save), ("delete", delete), ("frame", frame), ("emptyMark", emptyRt.gameObject));
            return comp;
        }

        static PalaceConfirmDialog BuildDialog(RectTransform parent)
        {
            var host = Rect("ConfirmDialog", parent);
            Stretch(host);
            var group = host.gameObject.AddComponent<CanvasGroup>();
            var backdrop = Backdrop(host);

            var box = Rect("Box", host);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(880, 520);
            Img(box, Ui("panel"), Burgundy, Image.Type.Sliced).raycastTarget = true;
            Border(box, Gold);

            var titleRt = Rect("Title", box);
            titleRt.anchorMin = new Vector2(0, 1); titleRt.anchorMax = new Vector2(1, 1);
            titleRt.pivot = new Vector2(0.5f, 1);
            titleRt.anchoredPosition = new Vector2(0, -36);
            titleRt.sizeDelta = new Vector2(-60, 70);
            var title = Txt(titleRt, "", 46, Gold);

            var msgRt = Rect("Message", box);
            Stretch(msgRt, 44, 156, 44, 116);
            var msg = Txt(msgRt, "", 32, Cream);
            msg.textWrappingMode = TextWrappingModes.Normal;

            var rowRt = Rect("Buttons", box);
            rowRt.anchorMin = new Vector2(0, 0); rowRt.anchorMax = new Vector2(1, 0);
            rowRt.pivot = new Vector2(0.5f, 0);
            rowRt.anchoredPosition = new Vector2(0, 30);
            rowRt.sizeDelta = new Vector2(0, 104);
            var row = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.spacing = 24;
            var no = TextButton(rowRt, "No", "انصراف", BurgundyLight, 370, 100, out _);
            var yes = TextButton(rowRt, "Yes", "بله", Green, 370, 100, out var yesLabel);

            var comp = host.gameObject.AddComponent<PalaceConfirmDialog>();
            Wire(comp, ("group", group), ("box", box), ("title", title), ("message", msg), ("yesLabel", yesLabel),
                ("yes", yes), ("no", no), ("backdrop", backdrop));
            return comp;
        }

        static PalaceToast BuildToast(RectTransform parent)
        {
            var rt = Rect("Toast", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(0, 340);
            rt.sizeDelta = new Vector2(960, 92);
            Img(rt, Ui("button"), new Color(0.08f, 0.01f, 0.03f, 0.94f), Image.Type.Sliced);
            Border(rt, Gold);
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            var label = Txt(Stretched("Label", rt), "", 32, Color.white);
            label.enableAutoSizing = true;
            label.fontSizeMin = 20;
            label.fontSizeMax = 32;
            var toast = rt.gameObject.AddComponent<PalaceToast>();
            Wire(toast, ("label", label), ("group", group));
            return toast;
        }

        // ---------- Scene ----------

        static void SetupScene(GameObject prefab)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var existing = UnityEngine.Object.FindFirstObjectByType<PalaceController>(FindObjectsInactive.Include);
            if (existing == null)
            {
                var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
                if (canvas == null)
                {
                    var go = new GameObject("PalaceCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    canvas = go.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    var scaler = go.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1080, 1920);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
                Stretch((RectTransform)instance.transform);
            }

            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetAsLastSibling();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- UI helpers ----------

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        static RectTransform Stretched(string name, Transform parent)
        {
            var rt = Rect(name, parent);
            Stretch(rt);
            return rt;
        }

        static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static Image Img(RectTransform rt, Sprite sprite, Color color, Image.Type type = Image.Type.Simple)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = type;
            img.raycastTarget = false;
            return img;
        }

        static void Border(RectTransform parent, Color color) =>
            Img(Stretched("Border", parent), Ui("frame"), color, Image.Type.Sliced);

        static RTLTextMeshPro Txt(RectTransform rt, string text, float size, Color color)
        {
            var t = rt.gameObject.AddComponent<RTLTextMeshPro>();
            if (font != null) t.font = font;
            t.Farsi = true;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.text = text;
            return t;
        }

        static RTLTextMeshPro RightText(RectTransform row, string name, float size, float y, float height, Color color)
        {
            var rt = Rect(name, row);
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(20, y - height);
            rt.offsetMax = new Vector2(-232, y);
            var t = Txt(rt, "", size, color);
            t.alignment = TextAlignmentOptions.Right;
            return t;
        }

        static Button MakeButton(RectTransform rt, Color color)
        {
            var img = Img(rt, Ui("button"), color, Image.Type.Sliced);
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            b.colors = colors;
            rt.gameObject.AddComponent<PalaceButtonJuice>();
            return b;
        }

        static Button IconButton(RectTransform parent, string name, string icon, Color color, float size)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var b = MakeButton(rt, color);
            var ic = Rect("Icon", rt);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.5f);
            ic.sizeDelta = new Vector2(size * 0.62f, size * 0.62f);
            Img(ic, Ui(icon), Color.white);
            return b;
        }

        static Button TextButton(RectTransform parent, string name, string text, Color color, float w, float h, out RTLTextMeshPro label)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(w, h);
            var b = MakeButton(rt, color);
            label = Txt(Stretched("Label", rt), text, 32, Color.white);
            return b;
        }

        static Button BarButton(RectTransform parent, string name, string icon, string text, Color color, out Image iconImage)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(156, 124);
            var b = MakeButton(rt, color);
            var ic = Rect("Icon", rt);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 1);
            ic.pivot = new Vector2(0.5f, 1);
            ic.anchoredPosition = new Vector2(0, -8);
            ic.sizeDelta = new Vector2(66, 66);
            iconImage = Img(ic, Ui(icon), Color.white);
            var lb = Rect("Label", rt);
            lb.anchorMin = new Vector2(0, 0); lb.anchorMax = new Vector2(1, 0);
            lb.pivot = new Vector2(0.5f, 0);
            lb.anchoredPosition = new Vector2(0, 6);
            lb.sizeDelta = new Vector2(0, 40);
            Txt(lb, text, 26, Color.white);
            return b;
        }

        static Button Backdrop(RectTransform parent)
        {
            var rt = Stretched("Backdrop", parent);
            var img = Img(rt, null, new Color(0, 0, 0, 0.6f));
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            return b;
        }

        static void Wire(UnityEngine.Object target, params (string field, UnityEngine.Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"[Palace] Missing field '{field}' on {target.GetType().Name}"); continue; }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireArray(UnityEngine.Object target, string field, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
