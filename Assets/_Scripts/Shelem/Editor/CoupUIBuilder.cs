using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Adds the Coup table button. Coup has no panel of its own; it changes trump during play.</summary>
public static class CoupUIBuilder
{
    private const int CoupTableIndex = 7;

    [MenuItem("Tools/Coup/Build Table Button")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Coup", "Exit Play mode first.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previousScene = SceneManager.GetActiveScene().path;

        var report = new List<string>();
        ShelemUIBuilder.BuildTableButton("CoupButton", CoupTableIndex, "کودتا", report);
        ShelemUIBuilder.WireMenuTableButton(CoupTableIndex, report);

        if (!string.IsNullOrEmpty(previousScene) && previousScene != SceneManager.GetActiveScene().path)
        {
            EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        Debug.Log("[CoupUIBuilder] Done.\n" + string.Join("\n", report));
    }
}
