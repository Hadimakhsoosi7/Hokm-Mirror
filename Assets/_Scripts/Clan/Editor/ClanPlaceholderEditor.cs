#if UNITY_EDITOR
using System.IO;
using Hokm.Clans;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Hokm.Clans.Editor
{
    public static class ClanPlaceholderEditor
    {
        public const string PrefabPath = "Assets/_Assets/Resources/HokmClanPlaceholder.prefab";
        private const string RequestPath = "Temp/ClanValidation/BakePlaceholder.request";

        [InitializeOnLoadMethod]
        private static void ProcessRequestedBake()
        {
            // One explicitly requested asset bake. Never save or switch the user's open scene.
            if (File.Exists(RequestPath)) EditorApplication.delayCall += BakeRequested;
        }
        private static void BakeRequested()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += BakeRequested; return; }
            if (!File.Exists(RequestPath) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            BuildPrefab();
            File.Delete(RequestPath);
        }

        [MenuItem("Tools/Hokm/Clan/Build or Rebuild Placeholder Prefab")]
        public static void BuildPrefab()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var host = new GameObject("ClanPlaceholderBake", typeof(RectTransform));
            try
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Assets/Fonts/Lalezar-Fixed SDF.asset");
                var view = ClanPlaceholderBuilder.Build((RectTransform)host.transform, font);
                PrefabUtility.SaveAsPrefabAsset(view.gameObject, PrefabPath);
                Debug.Log("Clan placeholder saved: " + PrefabPath);
            }
            finally { Object.DestroyImmediate(host); }
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/Hokm/Clan/Select Placeholder Prefab")]
        public static void SelectPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { BuildPrefab(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath); }
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }
    }
}
#endif
