using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds the Treasure panel in the game scene and its table button. Safe to run again.</summary>
public static class TreasureUIBuilder
{
    private const string GameScenePath = "Assets/_Scenes/GameScene - Copy.unity";
    private const int TreasureTableIndex = 9;

    [MenuItem("Tools/Treasure/Build UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Treasure", "Exit Play mode first.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previousScene = SceneManager.GetActiveScene().path;

        var report = new List<string>();
        BuildPanel(report);
        ShelemUIBuilder.BuildTableButton("TreasureButton", TreasureTableIndex, "گنج و بمب", report);
        ShelemUIBuilder.WireMenuTableButton(TreasureTableIndex, report);

        if (!string.IsNullOrEmpty(previousScene) && previousScene != SceneManager.GetActiveScene().path)
        {
            EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        Debug.Log("[TreasureUIBuilder] Done.\n" + string.Join("\n", report));
    }

    private static void BuildPanel(List<string> report)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        HokmUIManager ui = Object.FindFirstObjectByType<HokmUIManager>(FindObjectsInactive.Include);

        if (ui == null || ui.bidPanel == null)
        {
            Debug.LogError("[TreasureUIBuilder] HokmUIManager or its bidPanel was not found in the game scene.");
            return;
        }

        if (ui.treasurePanel != null) return;

        GameObject panel = ShelemUIBuilder.CreateTextPanel(ui, "TreasurePanel", new Vector2(1100f, 80f), out TextMeshProUGUI text);

        var rect = (RectTransform)panel.transform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -20f);

        ui.treasurePanel = panel;
        ui.treasureText = text;

        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report.Add("Created TreasurePanel. Move it if it overlaps the table layout.");
    }
}
