using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-click setup for the chest -> card -> palace upgrade loop in the Menu scene.
/// Idempotent: renames artist objects to consistent names, adds the runtime components and wires references.
/// </summary>
public static class GachaSceneSetup
{
    private const string ChestPanelPath = "Assets/_Assets/Prefabs/ChestAndItems/ChestInfoAndOpenPanel.prefab";
    private const string ItemPanelPath = "Assets/_Assets/Prefabs/Panels/ItemInfoAndUpgradePanel.prefab";
    private const string OldEffectPath = "Assets/_Assets/Prefabs/ChestAndItems/ItemUpgradePrefab.prefab";
    private const string EffectPath = "Assets/_Assets/Prefabs/ChestAndItems/ItemUpgradeEffect.prefab";
    private const string PlantPath = "Assets/_Assets/Prefabs/PalaceItems/Plant_Prefab.prefab";
    private const string MenuScenePath = "Assets/_Scenes/Menu.unity";
    private const int PlantItemId = 4; // "Plant" in the server catalog (was "Vase").
    private const string PlantSheetPath = "Assets/DownloadedUI/SpecialTablesItems/Plant_SpecialMiz.png";

    private static StringBuilder log;

    [MenuItem("Tools/Gacha/Setup Menu Scene")]
    public static void Run()
    {
        log = new StringBuilder("[GachaSetup]\n");
        SetupChestPanel();
        SetupItemPanel();
        SetupEffect();
        SetupPlant();
        AssetDatabase.SaveAssets();
        SetupScene();
        Debug.Log(log.ToString());
    }

    // ---------- prefabs ----------

    private static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); log.AppendLine("saved " + path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void Rename(Transform root, string path, string newName)
    {
        var t = root.Find(path);
        if (!t)
        {
            int slash = path.LastIndexOf('/');
            var parent = slash < 0 ? root : root.Find(path.Substring(0, slash));
            if (!parent || !parent.Find(newName)) log.AppendLine("  MISSING " + root.name + "/" + path);
            return;
        }
        if (t.name != newName) { log.AppendLine("  rename " + path + " -> " + newName); t.name = newName; }
    }

    private static Transform Need(Transform root, string path)
    {
        var t = root.Find(path);
        if (!t) log.AppendLine("  MISSING " + root.name + "/" + path);
        return t;
    }

    private static T Get<T>(Transform root, string path) where T : Component
    {
        var t = Need(root, path);
        return t ? t.GetComponent<T>() : null;
    }

    private static Button EnsureButton(Transform t)
    {
        if (!t) return null;
        var b = t.GetComponent<Button>();
        if (!b) { b = t.gameObject.AddComponent<Button>(); log.AppendLine("  add Button on " + t.name); }
        b.targetGraphic = t.GetComponent<Image>();
        return b;
    }

    private static T Ensure<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (!c) { c = go.AddComponent<T>(); log.AppendLine("  add " + typeof(T).Name + " on " + go.name); }
        return c;
    }

    private static void Set(SerializedObject so, string field, Object value)
    {
        var p = so.FindProperty(field);
        if (p == null) { log.AppendLine("  NO FIELD " + field); return; }
        if (!value) log.AppendLine("  NULL " + field);
        p.objectReferenceValue = value;
    }

    private static void SetupChestPanel()
    {
        EditPrefab(ChestPanelPath, go =>
        {
            var r = go.transform;
            Rename(r, "ChestInfoAndOpenPanel_BG (2)", "Frame");
            Rename(r, "Frame/OpenChestWordTXT", "HeaderTXT");
            Rename(r, "Frame/ChestInfoAndOpenPanel_BG (1)", "Body");
            Rename(r, "Frame/Body/Chest_IMG", "ChestIMG");
            Rename(r, "Frame/Body/OpenIt_BTN", "OpenBTN");
            Rename(r, "Frame/Body/OpenBTN/TimeNeededTXT", "TimerTXT");
            Rename(r, "Frame/Body/ChestInfoPanel/CoinPossibliltyPanel", "CoinRangePanel");
            Rename(r, "Frame/Body/ChestInfoPanel/CoinRangePanel/CoinPossibilityTXT", "CoinRangeTXT");
            Rename(r, "Frame/Body/ChestInfoPanel/CardPossibliltyPanel", "CardCountPanel");
            Rename(r, "Frame/Body/ChestInfoPanel/CardCountPanel/CoinIMG", "CardIMG");
            Rename(r, "Frame/Body/ChestInfoPanel/CardCountPanel/CardPossibilityTXT", "CardCountTXT");
            Rename(r, "Frame/Body/ChestInfoPanel/ChestName", "ChestNameTXT");
            EnsureButton(Need(r, "Frame/Body/OpenBTN"));
        });
    }

    private static void SetupItemPanel()
    {
        EditPrefab(ItemPanelPath, go =>
        {
            var r = go.transform;
            Rename(r, "ItemInfoAndUpgradePanel_BG1 (1)", "Frame");
            Rename(r, "Frame/ItemInfoAndUpgradePanel_BG1", "Body");
            Rename(r, "Frame/Body/ItemName", "ItemNameTXT");
            Rename(r, "Frame/Body/CurrentLevelImage", "CurrentLevel");
            Rename(r, "Frame/Body/CurrentLevel/Image", "ItemIMG");
            Rename(r, "Frame/Body/CurrentLevel/Text - RTLTMP", "LevelTXT");
            Rename(r, "Frame/Body/NextLevelImage", "NextLevel");
            Rename(r, "Frame/Body/NextLevel/Image", "ItemIMG");
            Rename(r, "Frame/Body/NextLevel/Text - RTLTMP", "LevelTXT");
            Rename(r, "Frame/Body/CollectedCardsPanelBG", "CardsPanel");
            Rename(r, "Frame/Body/CardsPanel/CollectedCardsPanelTXT", "CardsTitleTXT");
            Rename(r, "Frame/Body/CardsPanel/HandSlider", "CardsSlider");
            Rename(r, "Frame/Body/CardsPanel/CardsSlider/HowManyHandsTXT", "CardsCountTXT");
            Rename(r, "Frame/Body/UpgradeBTN/Text - RTLTMP (1)", "CostTXT");
            Rename(r, "Frame/Body/UpgradeBTN/Text - RTLTMP", "UpgradeTXT");
            Rename(r, "Frame/Body/UpgradeBTN/Image", "CoinIMG");

            var panel = Ensure<ItemUpgradePanel>(go);
            var so = new SerializedObject(panel);
            Set(so, "closeButton", EnsureButton(Need(r, "Frame/CloseBTN")));
            Set(so, "nameLabel", Get<TMP_Text>(r, "Frame/Body/ItemNameTXT"));
            Set(so, "rarityLabel", Get<TMP_Text>(r, "Frame/Body/RarityTXT"));
            Set(so, "rarityCommon", Need(r, "Frame/Body/RarityBG-Common")?.gameObject);
            Set(so, "rarityRare", Need(r, "Frame/Body/RarityBG-Rare")?.gameObject);
            Set(so, "rarityEpic", Need(r, "Frame/Body/RarityBG-Epic")?.gameObject);
            Set(so, "currentImage", Get<Image>(r, "Frame/Body/CurrentLevel/ItemIMG"));
            Set(so, "nextImage", Get<Image>(r, "Frame/Body/NextLevel/ItemIMG"));
            Set(so, "currentLevelLabel", Get<TMP_Text>(r, "Frame/Body/CurrentLevel/LevelTXT"));
            Set(so, "nextLevelLabel", Get<TMP_Text>(r, "Frame/Body/NextLevel/LevelTXT"));
            Set(so, "cardsLabel", Get<TMP_Text>(r, "Frame/Body/CardsPanel/CardsSlider/CardsCountTXT"));
            Set(so, "cardsSlider", Get<Slider>(r, "Frame/Body/CardsPanel/CardsSlider"));
            Set(so, "upgradeButton", EnsureButton(Need(r, "Frame/Body/UpgradeBTN")));
            Set(so, "upgradeLabel", Get<TMP_Text>(r, "Frame/Body/UpgradeBTN/UpgradeTXT"));
            Set(so, "costLabel", Get<TMP_Text>(r, "Frame/Body/UpgradeBTN/CostTXT"));
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static void SetupEffect()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OldEffectPath) && !AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath))
        {
            string error = AssetDatabase.RenameAsset(OldEffectPath, "ItemUpgradeEffect");
            log.AppendLine(string.IsNullOrEmpty(error) ? "renamed ItemUpgradePrefab -> ItemUpgradeEffect" : "RENAME FAILED " + error);
        }
        EditPrefab(EffectPath, go =>
        {
            go.name = "ItemUpgradeEffect";
            var r = go.transform;
            var effect = Ensure<ItemUpgradeEffect>(go);
            var so = new SerializedObject(effect);
            Set(so, "animator", Get<Animator>(r, "CardsParent"));
            Set(so, "itemImage", Get<Image>(r, "CardsParent/ChestCard_IMG/CardSubjectIMG_Table"));
            var hidden = so.FindProperty("hiddenSubjects");
            var others = new[] { "CardsParent/ChestCard_IMG/CardSubjectIMG", "CardsParent/ChestCard_IMG/CardSubjectIMG_Room" }
                .Select(p => Need(r, p)).Where(t => t).Select(t => t.gameObject).ToArray();
            hidden.arraySize = others.Length;
            for (int i = 0; i < others.Length; i++) hidden.GetArrayElementAtIndex(i).objectReferenceValue = others[i];
            Set(so, "itemNameLabel", Get<TMP_Text>(r, "CardsParent/ItemNameTXT"));
            Set(so, "previousLevelLabel", Get<TMP_Text>(r, "CardsParent/ChestCard_IMG/PreviousLevelTXT"));
            Set(so, "newLevelLabel", Get<TMP_Text>(r, "CardsParent/ChestCard_IMG/NewLevelTXT"));
            Set(so, "cardsLabel", Get<TMP_Text>(r, "CardsParent/HandSlider/HowManyHandsTXT"));
            Set(so, "cardsSlider", Get<Slider>(r, "CardsParent/HandSlider"));
            Set(so, "closeButton", Get<Button>(r, "Button"));
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static void SetupPlant()
    {
        EditPrefab(PlantPath, go =>
        {
            var r = go.transform;
            var item = Ensure<PalaceUpgradeItem>(go);
            var so = new SerializedObject(item);
            so.FindProperty("itemId").intValue = PlantItemId;
            Set(so, "itemImage", Get<Image>(r, "PlantItemImage"));
            Set(so, "upgradeBadge", Need(r, "Upgrade_BTN")?.gameObject);
            // One sprite per level: Plant_SpecialMiz_0 = StartLevel, _1 = next level, ...
            var sprites = AssetDatabase.LoadAllAssetsAtPath(PlantSheetPath).OfType<Sprite>()
                .OrderBy(s => int.TryParse(s.name.Substring(s.name.LastIndexOf('_') + 1), out int n) ? n : int.MaxValue).ToArray();
            var levels = so.FindProperty("levelSprites");
            levels.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) levels.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            log.AppendLine("  plant level sprites: " + sprites.Length);
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    // ---------- scene ----------

    private static IEnumerable<Transform> All(Scene scene)
    { return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)); }

    private static T FindInScene<T>(Scene scene, string name) where T : Component
    {
        var t = All(scene).FirstOrDefault(x => x.name == name && x.GetComponent<T>());
        if (!t) log.AppendLine("  MISSING scene object " + name + " (" + typeof(T).Name + ")");
        return t ? t.GetComponent<T>() : null;
    }

    private static void SetupScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MenuScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { log.AppendLine("scene skipped (not saved)"); return; }
            scene = EditorSceneManager.OpenScene(MenuScenePath);
        }

        var oldEffect = All(scene).FirstOrDefault(t => t.name == "ItemUpgradePrefab");
        if (oldEffect) { oldEffect.name = "ItemUpgradeEffect"; log.AppendLine("  scene rename ItemUpgradePrefab -> ItemUpgradeEffect"); }

        var flow = FindInScene<MenuChestFlow>(scene, "ChestSlotsBG");
        var chestPanel = All(scene).FirstOrDefault(t => t.name == "ChestInfoAndOpenPanel");
        if (!chestPanel) log.AppendLine("  MISSING scene ChestInfoAndOpenPanel");
        if (flow && chestPanel)
        {
            var r = chestPanel;
            var so = new SerializedObject(flow);
            Set(so, "panel", r.gameObject);
            Set(so, "title", Get<TMP_Text>(r, "Frame/HeaderTXT"));
            Set(so, "statusLabel", Get<TMP_Text>(r, "Frame/Body/ChestInfoPanel/ChestNameTXT"));
            Set(so, "actionLabel", Get<TMP_Text>(r, "Frame/Body/OpenBTN/OpenTXT"));
            Set(so, "timerLabel", Get<TMP_Text>(r, "Frame/Body/OpenBTN/TimerTXT"));
            Set(so, "coinContentsLabel", Get<TMP_Text>(r, "Frame/Body/ChestInfoPanel/CoinRangePanel/CoinRangeTXT"));
            Set(so, "cardContentsLabel", Get<TMP_Text>(r, "Frame/Body/ChestInfoPanel/CardCountPanel/CardCountTXT"));
            Set(so, "chestImage", Get<Image>(r, "Frame/Body/ChestIMG"));
            Set(so, "actionButton", Get<Button>(r, "Frame/Body/OpenBTN"));
            Set(so, "closeButton", Get<Button>(r, "Frame/CloseBTN"));
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("wired MenuChestFlow");
        }

        var palace = All(scene).Select(t => t.GetComponent<PalaceInventoryView>()).FirstOrDefault(c => c);
        if (!palace) log.AppendLine("  MISSING PalaceInventoryView");
        else
        {
            var so = new SerializedObject(palace);
            Set(so, "upgradePanel", All(scene).Select(t => t.GetComponent<ItemUpgradePanel>()).FirstOrDefault(c => c));
            Set(so, "upgradeEffect", All(scene).Select(t => t.GetComponent<ItemUpgradeEffect>()).FirstOrDefault(c => c));
            var badge = All(scene).FirstOrDefault(t => t.name == "Badge" && t.parent && t.parent.name == "Cosmetics_ICO");
            if (!badge) log.AppendLine("  MISSING Cosmetics_ICO/Badge");
            else
            {
                Set(so, "footerBadge", badge.gameObject);
                Set(so, "footerBadgeCount", badge.GetComponentInChildren<TMP_Text>(true));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("wired PalaceInventoryView, items found: " + palace.GetComponentsInChildren<PalaceUpgradeItem>(true).Length);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("saved " + scene.path);
    }
}
