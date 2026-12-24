using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Installed automatically; no scene or Inspector setup is required.
public sealed class RuntimeDiagnostics : MonoBehaviour
{
    private static readonly object FileLock = new object();
    private static string directory;
    private static string sessionPath;
    private static StreamWriter writer;
    private bool showPanel;
    private bool showButton = true;
    private string status = "";
    private Vector2 scroll;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
#if UNITY_ANDROID && !UNITY_EDITOR && HOKMBAZ_DIAGNOSTICS
        var host = new GameObject("RuntimeDiagnostics");
        DontDestroyOnLoad(host);
        host.AddComponent<RuntimeDiagnostics>();
#endif
    }

    private void Awake()
    {
        try
        {
            directory = Path.Combine(Application.persistentDataPath, "Diagnostics");
            Directory.CreateDirectory(directory);
            // Keep the previous launch intact, including abrupt crash endings.
            Rotate("unity-current.txt", "unity-previous.txt");
            Rotate("unity-current-part1.txt", "unity-previous-part1.txt");
            sessionPath = Path.Combine(directory, "unity-current.txt");
            writer = new StreamWriter(sessionPath, false, new UTF8Encoding(false)) { AutoFlush = true };
            Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.Full);
            Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.Full);
            Application.SetStackTraceLogType(LogType.Assert, StackTraceLogType.Full);
            Application.logMessageReceivedThreaded += Capture;
            AppDomain.CurrentDomain.UnhandledException += Unhandled;
            SceneManager.sceneLoaded += SceneLoaded;
            SceneManager.sceneUnloaded += SceneUnloaded;
            Mark("BOOT " + Application.identifier + " version=" + Application.version +
                 " unity=" + Application.unityVersion + " device=" + SystemInfo.deviceModel +
                 " os=" + SystemInfo.operatingSystem + " files=" + directory);
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var bridge = new AndroidJavaClass("com.avringames.diagnostics.CrashRecorder"))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                bridge.CallStatic("install", activity, directory);
#endif
        }
        catch (Exception e) { status = "Diagnostics setup: " + e.Message; Mark(status); }
    }

    private static void Rotate(string current, string previous)
    {
        var source = Path.Combine(directory, current);
        if (!File.Exists(source)) return;
        var target = Path.Combine(directory, previous);
        if (File.Exists(target)) File.Delete(target);
        File.Move(source, target);
    }

    public static void Mark(string message) { Capture(message, "", LogType.Log); }

    private static void Capture(string message, string stack, LogType type)
    {
        lock (FileLock)
        {
            if (writer == null) return;
            try
            {
                // Bound disk use without losing the beginning of the latest failure.
                if (writer.BaseStream.Length > 8 * 1024 * 1024)
                {
                    writer.Dispose();
                    writer = null;
                    Rotate("unity-current.txt", "unity-current-part1.txt");
                    writer = new StreamWriter(sessionPath, false, new UTF8Encoding(false)) { AutoFlush = true };
                }
                writer.WriteLine("[" + DateTime.UtcNow.ToString("o") + "][" + type + "] " + message);
                if (!string.IsNullOrEmpty(stack)) writer.WriteLine(stack);
            }
            catch { /* Never log from this callback: that would recurse. */ }
        }
    }

    private static void Unhandled(object sender, UnhandledExceptionEventArgs e)
    { Capture("UNHANDLED terminating=" + e.IsTerminating, e.ExceptionObject.ToString(), LogType.Exception); }
    private void SceneLoaded(Scene scene, LoadSceneMode mode) { Mark("SCENE LOADED " + scene.name); }
    private void SceneUnloaded(Scene scene) { Mark("SCENE UNLOADED " + scene.name); }
    private void OnApplicationPause(bool paused) { Mark("PAUSE " + paused); }
    private void OnApplicationFocus(bool focused) { Mark("FOCUS " + focused); }
    private void OnApplicationQuit() { Mark("APPLICATION QUIT (normal callback)"); }

    private void OnDestroy()
    {
        Application.logMessageReceivedThreaded -= Capture;
        AppDomain.CurrentDomain.UnhandledException -= Unhandled;
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneUnloaded -= SceneUnloaded;
        lock (FileLock) { writer?.Dispose(); writer = null; }
    }

    private void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.width / 720f);
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        if (showButton && GUI.Button(new Rect(width - 100, 5, 95, 42), "Logs / TXT")) showPanel = !showPanel;
        if (showPanel)
        {
            GUILayout.BeginArea(new Rect(10, 55, width - 20, height - 70), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Crash diagnostics (saved automatically)");
            GUILayout.Label(directory ?? status);
            GUILayout.Label("After a crash, reopen the game and share all TXT files. Previous = last launch.");
            if (GUILayout.Button("Share TXT files", GUILayout.Height(55))) Share();
            if (GUILayout.Button("Copy folder path", GUILayout.Height(45))) GUIUtility.systemCopyBuffer = directory;
            if (GUILayout.Button("Language: English (test)", GUILayout.Height(45))) RTLLocalizationStudio.Localization.SetLanguage("en");
            if (GUILayout.Button("Language: Persian", GUILayout.Height(45))) RTLLocalizationStudio.Localization.SetLanguage("fa");
            if (GUILayout.Button("Hide Logs button until next launch", GUILayout.Height(45))) { showButton = false; showPanel = false; }
            GUILayout.Label(status);
            if (directory != null)
                foreach (var file in Directory.GetFiles(directory, "*.txt")) GUILayout.Label(Path.GetFileName(file));
            if (GUILayout.Button("Close", GUILayout.Height(45))) showPanel = false;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        GUI.matrix = oldMatrix;
    }

    private void Share()
    {
        try
        {
            Mark("Sharing diagnostic files");
            var share = new NativeShare().SetSubject("Hokmbaz crash diagnostics");
            foreach (var file in Directory.GetFiles(directory, "*.txt")) share.AddFile(file, "text/plain");
            share.Share();
        }
        catch (Exception e) { status = "Share failed: " + e.Message; }
    }
}
