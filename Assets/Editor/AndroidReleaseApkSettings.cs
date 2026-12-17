#if UNITY_ANDROID
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class AndroidReleaseApkSettings
{
    private static string PreferenceKey => "Hokmbaz.ReleaseApk.v1." + Application.dataPath;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        // Unity stores these options locally. Keep later manual changes intact.
        if (!Application.isBatchMode && !EditorPrefs.GetBool(PreferenceKey, false))
            EditorApplication.delayCall += Apply;
    }

    [MenuItem("Tools/Hokmbaz/Apply Android Release APK Settings")]
    private static void Apply()
    {
        // Unity 6000.3 exposes the Build Profiles compression selector internally.
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        var settings = typeof(EditorUserBuildSettings);
        var get = settings.GetMethod("GetCompressionType", flags);
        var set = settings.GetMethod("SetCompressionType", flags);
        if (get == null || set == null || !get.ReturnType.IsEnum ||
            !Enum.IsDefined(get.ReturnType, "None"))
        {
            Debug.LogError("[Release APK] Select Default compression in Android Build Profiles.");
            return;
        }

        var compression = Enum.Parse(get.ReturnType, "None");
        set.Invoke(null, new object[] { BuildTargetGroup.Android, compression });
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        EditorUserBuildSettings.development = false;

        if (!compression.Equals(get.Invoke(null, new object[] { BuildTargetGroup.Android })) ||
            EditorUserBuildSettings.buildAppBundle || EditorUserBuildSettings.exportAsGoogleAndroidProject ||
            EditorUserBuildSettings.development)
        {
            Debug.LogError("[Release APK] Could not verify Android build settings.");
            return;
        }

        EditorPrefs.SetBool(PreferenceKey, true);
        Debug.Log("[Release APK] Verified Default compression, APK output, development and export disabled.");
    }
}
#endif
