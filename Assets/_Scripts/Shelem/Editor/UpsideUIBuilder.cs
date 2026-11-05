using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Adds the Reverse World table button. The mode's flame marks and toasts are made at runtime.</summary>
public static class UpsideUIBuilder
{
    private const int UpsideTableIndex = 8;

    [MenuItem("Tools/Upside/Build Table Button")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Upside", "Exit Play mode first.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previousScene = SceneManager.GetActiveScene().path;

        var report = new List<string>();
        ShelemUIBuilder.BuildTableButton("UpsideButton", UpsideTableIndex, "دنیای وارونه", report);
        ShelemUIBuilder.WireMenuTableButton(UpsideTableIndex, report);

        if (!string.IsNullOrEmpty(previousScene) && previousScene != SceneManager.GetActiveScene().path)
        {
            EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        Debug.Log("[UpsideUIBuilder] Done.\n" + string.Join("\n", report));
    }
}
