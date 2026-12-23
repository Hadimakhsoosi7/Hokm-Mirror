using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// Thin wrapper around Bazaar's BazaarUpdater SDK. Shows Bazaar's update sheet on top of the game.
/// </summary>
public static class BazaarUpdateBridge
{
#if UNITY_ANDROID && !UNITY_EDITOR
    private const string SdkPackage = "com.farsitel.bazaar.updater.";
    private const string DownloadedState = "NEW_VERSION_DOWNLOADED";

    // Written from the Android main thread, read from the Unity thread.
    private static volatile bool isUpdateDownloaded;
#endif

    /// <summary>
    /// Asks Bazaar whether the new version is already downloaded, so OpenUpdate can go straight to install.
    /// </summary>
    public static void RefreshState()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        isUpdateDownloaded = false;
        try
        {
            using (var updater = new AndroidJavaClass(SdkPackage + "BazaarUpdater"))
            using (var activity = GetActivity())
                updater.CallStatic("getNewVersionState", activity, new NewVersionStateListener());
        }
        catch (AndroidJavaException exception)
        {
            Debug.LogWarning($"[BazaarUpdate] State check failed: {exception.Message}");
        }
#endif
    }

    public static void OpenUpdate()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (isUpdateDownloaded)
            InstallDownloadedUpdate();
        else
            OpenUpdateSheet();
#else
        OpenWebPage();
#endif
    }

    private static void OpenWebPage()
    {
        Application.OpenURL("https://cafebazaar.ir/app/" + Application.identifier);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject GetActivity()
    {
        using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
    }

    private static void OpenUpdateSheet()
    {
        try
        {
            using (var updater = new AndroidJavaClass(SdkPackage + "BazaarUpdater"))
            using (var activity = GetActivity())
                updater.CallStatic("updateApplication", activity);
        }
        catch (AndroidJavaException exception)
        {
            // For example, a Bazaar version too old to support the update sheet.
            Debug.LogWarning($"[BazaarUpdate] Could not open the update sheet: {exception.Message}");
            OpenWebPage();
        }
    }

    private static void InstallDownloadedUpdate()
    {
        try
        {
            using (var updater = new AndroidJavaClass(SdkPackage + "BazaarUpdater"))
            using (var activity = GetActivity())
                updater.CallStatic("installDownloadedUpdate", activity, new InstallListener());
        }
        catch (AndroidJavaException exception)
        {
            Debug.LogWarning($"[BazaarUpdate] Could not start the install: {exception.Message}");
            OpenUpdateSheet();
        }
    }

    [Preserve]
    private class NewVersionStateListener : AndroidJavaProxy
    {
        public NewVersionStateListener() : base(SdkPackage + "OnNewVersionStateResult") { }

        [Preserve]
        public void onResult(AndroidJavaObject result)
        {
            using (var state = result.Call<AndroidJavaObject>("getState"))
                isUpdateDownloaded = state.Call<string>("name") == DownloadedState;
        }
    }

    [Preserve]
    private class InstallListener : AndroidJavaProxy
    {
        public InstallListener() : base(SdkPackage + "OnInstallDownloadedUpdateResult") { }

        [Preserve]
        public void onResult(AndroidJavaObject result)
        {
            if (result.Call<bool>("isSuccess")) return;

            // Bazaar rejected the downloaded file, so restart the normal update flow.
            isUpdateDownloaded = false;
            OpenUpdateSheet();
        }
    }
#endif
}
