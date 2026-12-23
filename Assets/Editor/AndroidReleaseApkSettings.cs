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
        BuildPlayerWindow.RegisterBuildPlayerHandler(BuildWithSmallApkCompression);

        // Unity stores these options locally. Keep later manual changes intact.
        if (!Application.isBatchMode && !EditorPrefs.GetBool(PreferenceKey, false))
            EditorApplication.delayCall += Apply;
    }

    // LZ4 packs game data into data.unity3d, which makes the APK larger than normal APK compression.
    // Build Profiles can restore LZ4, so remove it on every release build from the Build buttons.
    private static void BuildWithSmallApkCompression(BuildPlayerOptions options)
    {
        const BuildOptions lz4 = BuildOptions.CompressWithLz4 | BuildOptions.CompressWithLz4HC;
        if (options.target == BuildTarget.Android &&
            (options.options & BuildOptions.Development) == 0 && (options.options & lz4) != 0)
        {
            options.options &= ~lz4;
            Debug.Log("[Release APK] LZ4 replaced with Default compression for a smaller APK.");
        }

        BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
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
