using UnityEditor;
using UnityEngine;
namespace Avrin.Localization.Editor
{
    [InitializeOnLoad]
    internal static class LocalizationFirstRun
    {
        static LocalizationFirstRun() => EditorApplication.delayCall += Initialize;
        private static void Initialize()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || (LocalizationWorkspace.Profile && LocalizationWorkspace.Profile.schemaVersion >= LanguageCatalog.SchemaVersion)) return;
            try { LocalizationWorkspace.Setup(); Debug.Log("Avrin Localization ready: Tools > Avrin > Localization Studio"); }
            catch (System.Exception ex) { Debug.LogWarning("Avrin setup can be retried from Localization Studio: " + ex.Message); }
        }
    }
}
