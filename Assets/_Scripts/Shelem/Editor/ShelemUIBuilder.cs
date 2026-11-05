using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the separate Shelem panels in the game scene and the Shelem table button.
/// Safe to run again: anything that already exists is left as it is.
/// </summary>
public static class ShelemUIBuilder
{
    private const string GameScenePath = "Assets/_Scenes/GameScene - Copy.unity";
    private const string MenuScenePath = "Assets/_Scenes/Menu.unity";
    private const string TablePanelPrefabPath = "Assets/_Assets/Prefabs/FreeCompetitionPanel.prefab";
    private const string TarneebButtonName = "TarneebButton";
    private const string ShelemButtonName = "ShelemButton";
    private const int TarneebTableIndex = 5;
    private const int ShelemTableIndex = 6;

    private const int KittyCardButtons = 16;
    private const int KittyColumns = 8;

    [MenuItem("Tools/Shelem/Build UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Shelem", "Exit Play mode first.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previousScene = SceneManager.GetActiveScene().path;

        var report = new List<string>();
        BuildGamePanels(report);
        BuildTableButton(ShelemButtonName, ShelemTableIndex, "شلم", report);
        WireMenuTableButton(ShelemTableIndex, report);

        if (!string.IsNullOrEmpty(previousScene) && previousScene != SceneManager.GetActiveScene().path)
        {
            EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        Debug.Log("[ShelemUIBuilder] Done.\n" + string.Join("\n", report));
    }

    private static void BuildGamePanels(List<string> report)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        HokmUIManager ui = Object.FindFirstObjectByType<HokmUIManager>(FindObjectsInactive.Include);

        if (ui == null || ui.bidPanel == null)
        {
            Debug.LogError("[ShelemUIBuilder] HokmUIManager or its bidPanel was not found in the game scene.");
            return;
        }

        if (ui.shelemBidPanel == null) BuildBidPanel(ui, report);
        if (ui.shelemKittyPanel == null) BuildKittyPanel(ui, report);
        if (ui.shelemKittyWaitingPanel == null) BuildWaitingPanel(ui, report);
        if (ui.shelemScorePanel == null) BuildScorePanel(ui, report);

        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static GameObject ClonePanel(HokmUIManager ui, string name, Vector2 size)
    {
        GameObject panel = Object.Instantiate(ui.bidPanel, ui.bidPanel.transform.parent);
        panel.name = name;
        panel.SetActive(false);
        panel.transform.SetSiblingIndex(ui.bidPanel.transform.GetSiblingIndex() + 1);
        ((RectTransform)panel.transform).sizeDelta = size;
        return panel;
    }

    private static void BuildBidPanel(HokmUIManager ui, List<string> report)
    {
        const int columns = 7;
        const int bidCount = 14;
        const float stepX = 162f;
        var cellSize = new Vector2(150f, 95f);

        GameObject panel = ClonePanel(ui, "ShelemBidPanel", new Vector2(1180f, 470f));
        SetChildText(panel, "Title", "چند می‌خوانی؟");

        GameObject template = FindChild(panel, "Bid_7");
        var buttons = new Button[bidCount];

        // The clones of the Tarneeb bids are replaced so the panel owns exactly its own buttons.
        for (int bid = 8; bid <= 13; bid++)
        {
            Object.DestroyImmediate(FindChild(panel, "Bid_" + bid));
        }

        for (int i = 0; i < bidCount; i++)
        {
            int value = ShelemBid(i);
            GameObject button = i == 0 ? template : Object.Instantiate(template, panel.transform);
            button.name = "Bid_" + value;
            button.GetComponentInChildren<TMP_Text>(true).text = value.ToString();

            var rect = (RectTransform)button.transform;
            rect.sizeDelta = cellSize;
            rect.anchoredPosition = new Vector2(
                (i % columns - (columns - 1) / 2f) * stepX,
                i < columns ? 65f : -45f);

            buttons[i] = button.GetComponent<Button>();
        }

        GameObject pass = FindChild(panel, "Bid_Pass");
        pass.transform.SetAsLastSibling();
        var passRect = (RectTransform)pass.transform;
        passRect.sizeDelta = new Vector2(320f, 90f);
        passRect.anchoredPosition = new Vector2(0f, -165f);

        ui.shelemBidPanel = panel;
        ui.shelemBidButtons = buttons;
        ui.btnShelemBidPass = pass.GetComponent<Button>();
        report.Add("Created ShelemBidPanel with 14 bid buttons.");
    }

    private static int ShelemBid(int buttonIndex)
    {
        return Hokm.ShelemRules.MinimumBidValue + buttonIndex * Hokm.ShelemRules.BidStepValue;
    }

    private static void BuildKittyPanel(HokmUIManager ui, List<string> report)
    {
        const float stepX = 144f;
        var cellSize = new Vector2(130f, 186f);

        GameObject panel = ClonePanel(ui, "ShelemKittyPanel", new Vector2(1180f, 690f));
        SetChildText(panel, "Title", "۴ کارت را کنار بگذار");

        for (int bid = 8; bid <= 13; bid++)
        {
            Object.DestroyImmediate(FindChild(panel, "Bid_" + bid));
        }

        GameObject template = FindChild(panel, "Bid_7");
        Object.DestroyImmediate(FindChild(template, "Label"));

        var templateImage = template.GetComponent<Image>();
        templateImage.sprite = null;
        templateImage.type = Image.Type.Simple;
        templateImage.preserveAspect = true;
        templateImage.color = Color.white;

        var buttons = new Button[KittyCardButtons];
        for (int i = 0; i < KittyCardButtons; i++)
        {
            GameObject card = i == 0 ? template : Object.Instantiate(template, panel.transform);
            card.name = "Card_" + i.ToString("00");

            var rect = (RectTransform)card.transform;
            rect.sizeDelta = cellSize;
            rect.anchoredPosition = new Vector2(
                (i % KittyColumns - (KittyColumns - 1) / 2f) * stepX,
                i < KittyColumns ? 95f : -105f);

            buttons[i] = card.GetComponent<Button>();
        }

        GameObject confirm = FindChild(panel, "Bid_Pass");
        confirm.name = "Confirm";
        confirm.transform.SetAsLastSibling();
        confirm.GetComponentInChildren<TMP_Text>(true).text = "تأیید";
        var confirmRect = (RectTransform)confirm.transform;
        confirmRect.sizeDelta = new Vector2(320f, 90f);
        confirmRect.anchoredPosition = new Vector2(0f, -280f);

        GameObject timer = Object.Instantiate(FindChild(panel, "Title"), panel.transform);
        timer.name = "Timer";
        var timerRect = (RectTransform)timer.transform;
        timerRect.anchorMin = Vector2.one;
        timerRect.anchorMax = Vector2.one;
        timerRect.pivot = Vector2.one;
        timerRect.sizeDelta = new Vector2(120f, 80f);
        timerRect.anchoredPosition = new Vector2(-30f, -20f);
        var timerText = timer.GetComponent<TextMeshProUGUI>();
        timerText.text = "30";

        ui.shelemKittyPanel = panel;
        ui.shelemKittyCardButtons = buttons;
        ui.btnShelemKittyConfirm = confirm.GetComponent<Button>();
        ui.shelemKittyTimerText = timerText;
        report.Add("Created ShelemKittyPanel with 16 card buttons.");
    }

    private static void BuildWaitingPanel(HokmUIManager ui, List<string> report)
    {
        GameObject panel = CreateTextPanel(ui, "ShelemKittyWaitingPanel", new Vector2(900f, 120f), out TextMeshProUGUI text);
        ((RectTransform)panel.transform).anchoredPosition = new Vector2(0f, 160f);

        ui.shelemKittyWaitingPanel = panel;
        ui.shelemKittyWaitingText = text;
        report.Add("Created ShelemKittyWaitingPanel.");
    }

    private static void BuildScorePanel(HokmUIManager ui, List<string> report)
    {
        GameObject panel = CreateTextPanel(ui, "ShelemScorePanel", new Vector2(720f, 70f), out TextMeshProUGUI text);

        var rect = (RectTransform)panel.transform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -20f);

        ui.shelemScorePanel = panel;
        ui.shelemScoreText = text;
        report.Add("Created ShelemScorePanel. Move it if it overlaps the table layout.");
    }

    /// <summary>Creates a hidden information panel from the bid panel's look, with one text and no input.</summary>
    public static GameObject CreateTextPanel(HokmUIManager ui, string name, Vector2 size, out TextMeshProUGUI text)
    {
        GameObject panel = ClonePanel(ui, name, size);

        for (int i = panel.transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = panel.transform.GetChild(i).gameObject;
            if (child.name != "Title") Object.DestroyImmediate(child);
        }

        // These panels only inform, so the hand and the table stay clickable beneath them.
        panel.GetComponent<Image>().raycastTarget = false;

        GameObject title = FindChild(panel, "Title");
        title.name = "Text";
        var rect = (RectTransform)title.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;

        text = title.GetComponent<TextMeshProUGUI>();
        text.text = string.Empty;
        return panel;
    }

    /// <summary>Clones TarneebButton into FreeCompetitionPanel for a new table.</summary>
    public static void BuildTableButton(string buttonName, int tableIndex, string title, List<string> report)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(TablePanelPrefabPath);

        try
        {
            if (FindDeep(root.transform, buttonName) != null) return;

            Transform tarneeb = FindDeep(root.transform, TarneebButtonName);
            if (tarneeb == null)
            {
                Debug.LogError("[ShelemUIBuilder] TarneebButton was not found in FreeCompetitionPanel.");
                return;
            }

            GameObject button = Object.Instantiate(tarneeb.gameObject, tarneeb.parent);
            button.name = buttonName;
            button.transform.SetAsLastSibling();

            var item = new SerializedObject(button.GetComponent<TableUIItem>());
            item.FindProperty("tableIndex").intValue = tableIndex;
            item.ApplyModifiedPropertiesWithoutUndo();

            var titleText = item.FindProperty("titleText").objectReferenceValue as TMP_Text;
            if (titleText != null) titleText.text = title;

            PrefabUtility.SaveAsPrefabAsset(root, TablePanelPrefabPath);
            report.Add($"Created {buttonName} in FreeCompetitionPanel with table index {tableIndex}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // TarneebButton gets its MatchmakingManager as a Menu scene override, so a new button needs the same.
    public static void WireMenuTableButton(int tableIndex, List<string> report)
    {
        Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);

        Object matchManager = null;
        SerializedObject newItem = null;

        foreach (TableUIItem item in Object.FindObjectsByType<TableUIItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var serialized = new SerializedObject(item);
            int index = serialized.FindProperty("tableIndex").intValue;

            if (index == TarneebTableIndex) matchManager = serialized.FindProperty("matchManager").objectReferenceValue;
            else if (index == tableIndex) newItem = serialized;
        }

        if (matchManager == null || newItem == null)
        {
            Debug.LogError($"[ShelemUIBuilder] The Tarneeb button or table {tableIndex} button was not found in the Menu scene.");
            return;
        }

        SerializedProperty target = newItem.FindProperty("matchManager");
        if (target.objectReferenceValue == matchManager) return;

        target.objectReferenceValue = matchManager;
        newItem.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report.Add($"Connected table {tableIndex} button to MatchmakingManager in the Menu scene.");
    }

    private static void SetChildText(GameObject parent, string childName, string value)
    {
        FindChild(parent, childName).GetComponent<TMP_Text>().text = value;
    }

    private static GameObject FindChild(GameObject parent, string childName)
    {
        return parent.transform.Find(childName).gameObject;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }

        return null;
    }
}
