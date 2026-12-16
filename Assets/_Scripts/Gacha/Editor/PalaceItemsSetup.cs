using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Creates one prefab per palace item (duplicated from Plant_Prefab), wires PalaceUpgradeItem and
/// places the instances under PalaceItems in the Menu scene. Idempotent: existing prefabs/instances are kept.
/// Ids must match ItemNames in the server GachaInventory code (docs/server/GachaInventory).
/// </summary>
public static class PalaceItemsSetup
{
    private const string Folder = "Assets/_Assets/Prefabs/PalaceItems/";
    private const string TemplatePath = Folder + "Plant_Prefab.prefab";
    private const string SheetFolder = "Assets/DownloadedUI/SpecialTablesItems/";
    private const string MenuScenePath = "Assets/_Scenes/Menu.unity";

    // key = prefab/child name prefix, id = server ItemId, sheet = level sprite sheet (null = no art yet),
    // oldImage = legacy static image under PalaceItems whose rect is reused and which gets disabled.
    private static readonly (string key, int id, string sheet, string oldImage)[] Items =
    {
        ("Table", 1, "Tables_Specialtable", "Table_IMG"),
        ("Room", 2, "SpecialTable_Room", "Room_IMG"),
        ("Carpet", 3, "Carpet_Specialtable", "Carpet_IMG"),
        ("Plant", 4, "Plant_SpecialMiz", null),
        ("Vase", 5, "FlowerPot_Specialtable", "FlowerPot_IMG"),
        ("Throne", 6, null, "Sofa_IMG"),
        ("Chest", 7, "Chest_Specialtable", "Chest_IMG"),
        ("Lion", 8, "LionStatue_Specialtable", "LionStatue_IMG"),
        ("Gramophone", 9, null, "Dulcimer_IMG"),
        ("Clock", 10, null, "SimorghStatue_IMG"),
        ("BookShelf", 11, "BookShelf_Specialtable", null),
        ("Brazier", 12, null, "Lamp_IMG"),
        ("Chairs", 13, null, null),
        ("TeaCart", 14, null, null),
    };
    // Ids whose meaning changed (old Lamp/Sofa/Santur/Simorgh) or are new: their chest card icon is replaced.
    private static readonly int[] ReplacedIconIds = { 5, 6, 9, 10, 11, 12, 13, 14 };

    private static StringBuilder log;

    [MenuItem("Tools/Palace/Create All Palace Items")]
    public static void Run()
    {
        log = new StringBuilder("[PalaceItemsSetup]\n");
        foreach (var item in Items) SetupPrefab(item.key, item.id, item.sheet);
        AssetDatabase.SaveAssets();
        SetupScene();
        Debug.Log(log.ToString());
    }

    private static string PrefabPath(string key) { return Folder + key + "_Prefab.prefab"; }

    private static void SetupPrefab(string key, int id, string sheet)
    {
        string path = PrefabPath(key);
        bool created = false;
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            if (!AssetDatabase.CopyAsset(TemplatePath, path)) { log.AppendLine("  FAILED copy " + path); return; }
            created = true;
            log.AppendLine("created " + path);
        }

        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = key + "_Prefab";
            var image = Child(root.transform, key, "ItemImage");
            Child(root.transform, key, "ItemShadow");
            var view = root.GetComponent<PalaceUpgradeItem>();
            if (!view) view = root.AddComponent<PalaceUpgradeItem>();
            view.itemId = id;
            view.itemImage = image ? image.GetComponent<Image>() : null;
            view.visualRoot = root.transform.Find("VisualRoot") as RectTransform;
            var badge = root.transform.Find("Upgrade_BTN");
            bool isRoom = key == "Room";
            if (isRoom && created && view.clickArea)
            {
                Object.DestroyImmediate(view.clickArea.gameObject);
                view.clickArea = null;
            }
            if (isRoom && badge && created)
            {
                Object.DestroyImmediate(badge.gameObject);
                badge = null;
            }
            view.upgradeBadge = badge ? badge.gameObject : null;
            if (!view.itemImage) log.AppendLine("  MISSING " + key + "ItemImage");
            if (!view.upgradeBadge && !isRoom)
                log.AppendLine("  MISSING " + key + "/Upgrade_BTN");

            // Never overwrite art that was already assigned by hand.
            bool empty = view.levelSprites == null || view.levelSprites.Length == 0;
            if (sheet != null && (created || empty)) view.levelSprites = Sheet(sheet);
            else if (sheet == null && created) view.levelSprites = new Sprite[0];
            if (view.itemImage && (created || empty))
            {
                view.itemImage.sprite = view.levelSprites.Length > 0 ? view.levelSprites[0] : null;
                view.itemImage.preserveAspect = true;
                var fitter = root.GetComponent<AspectRatioFitter>();
                var s = view.itemImage.sprite;
                if (fitter && s) fitter.aspectRatio = s.rect.width / s.rect.height;
            }
            log.AppendLine("  " + key + ": id " + id + ", level sprites " + view.levelSprites.Length + (sheet == null ? " (NO ART YET)" : ""));
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>Renames the template child (e.g. PlantItemImage) to the item's own name.</summary>
    private static Transform Child(Transform root, string key, string suffix)
    {
        var parent = root.Find("VisualRoot");
        if (!parent) parent = root;
        var t = parent.Find(key + suffix);
        if (t) return t;
        t = parent.Cast<Transform>().FirstOrDefault(c => c.name.EndsWith(suffix));
        if (t) t.name = key + suffix;
        return t;
    }

    /// <summary>Sprites of a sheet ordered by their _N suffix (index 0 = StartLevel).</summary>
    private static Sprite[] Sheet(string sheet)
    {
        string path = AssetDatabase.FindAssets(sheet + " t:Texture2D", new[] { SheetFolder.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == sheet);
        if (path == null) { log.AppendLine("  MISSING sheet " + sheet); return new Sprite[0]; }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(s => int.TryParse(s.name.Substring(s.name.LastIndexOf('_') + 1), out int n) ? n : -1).ToArray();
    }

    private static void SetupScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MenuScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { log.AppendLine("scene skipped (not saved)"); return; }
            scene = EditorSceneManager.OpenScene(MenuScenePath);
        }
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var parent = all.FirstOrDefault(t => t.name == "PalaceItems");
        if (!parent) { log.AppendLine("  MISSING scene PalaceItems"); return; }

        foreach (var item in Items)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(item.key));
            if (!prefab) continue;
            bool exists = parent.GetComponentsInChildren<PalaceUpgradeItem>(true)
                .Any(v => PrefabUtility.GetCorrespondingObjectFromSource(v.gameObject) == prefab);
            if (exists) continue;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            var rect = (RectTransform)go.transform;
            var old = item.oldImage == null ? null : parent.Find(item.oldImage) as RectTransform;
            if (old)
            {
                rect.anchorMin = old.anchorMin; rect.anchorMax = old.anchorMax; rect.pivot = old.pivot;
                rect.anchoredPosition = old.anchoredPosition; rect.sizeDelta = old.sizeDelta;
                rect.localRotation = old.localRotation; rect.localScale = old.localScale;
                var oldFitter = old.GetComponent<AspectRatioFitter>();
                var fitter = go.GetComponent<AspectRatioFitter>();
                if (fitter)
                {
                    if (oldFitter) { fitter.aspectMode = oldFitter.aspectMode; fitter.aspectRatio = oldFitter.aspectRatio; }
                    else fitter.enabled = false;
                }
                go.transform.SetSiblingIndex(old.GetSiblingIndex() + 1);
                old.gameObject.SetActive(false);
                log.AppendLine("  placed " + item.key + " at " + item.oldImage + " (old image disabled)");
            }
            else log.AppendLine("  placed " + item.key + " at template position — move it in the scene");
        }

        var flow = all.Select(t => t.GetComponent<MenuChestFlow>()).FirstOrDefault(c => c);
        if (flow)
        {
            var so = new SerializedObject(flow);
            var icons = so.FindProperty("itemIcons");
            int count = Items.Max(i => i.id);
            if (icons.arraySize < count) icons.arraySize = count;
            foreach (var item in Items)
            {
                if (!ReplacedIconIds.Contains(item.id)) continue;
                var view = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(item.key))?.GetComponent<PalaceUpgradeItem>();
                var sprite = view && view.levelSprites != null && view.levelSprites.Length > 0 ? view.levelSprites[0] : null;
                icons.GetArrayElementAtIndex(item.id - 1).objectReferenceValue = sprite;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("  chest card icons: " + icons.arraySize);
        }
        else log.AppendLine("  MISSING MenuChestFlow");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("saved " + scene.path);
    }
}
