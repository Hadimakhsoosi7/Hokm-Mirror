using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Saves the default report popup as a Resources prefab, ready to be redesigned.</summary>
public static class ReportPopupPrefabMenu
{
    public const string PrefabPath = "Assets/_Assets/Resources/" + ReportReasonPopup.ResourcePath + ".prefab";
    private const string FontPath = "Assets/_Assets/Fonts/Lalezar-Fixed SDF.asset";

    [MenuItem("Tools/Hokm/Report/Build Report Popup Prefab")]
    public static void BuildPrefab()
    {
        if (File.Exists(PrefabPath) && !EditorUtility.DisplayDialog("Report Popup",
                "A report popup prefab already exists:\n" + PrefabPath +
                "\n\nRebuilding replaces your design with the default layout.", "Replace", "Cancel"))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        var popup = ReportPopupBuilder.Build(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath));
        try
        {
            popup.gameObject.SetActive(true); // Edit mode: Awake does not run here.
            var prefab = PrefabUtility.SaveAsPrefabAsset(popup.gameObject, PrefabPath);
            Debug.Log("Report popup saved: " + PrefabPath, prefab);
            Selection.activeObject = prefab;
        }
        finally { Object.DestroyImmediate(popup.gameObject); }
    }
}
