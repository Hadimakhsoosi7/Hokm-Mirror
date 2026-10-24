// Standalone lifecycle regression: compile with the real AnnouncementManager.cs.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public class MonoBehaviour
    {
        public static void DontDestroyOnLoad(object value) {}
        public static void Destroy(object value) {}
        public void StartCoroutine(IEnumerator routine) { PanelPreloadRunner.Run(routine); }
    }
    public class GameObject
    {
        public GameObject(string name) {}
        public T AddComponent<T>() where T : new() { return new T(); }
    }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float value) {} }
    public class Texture2D { public int width = 8, height = 8; }
    public struct Rect { public Rect(float a, float b, float c, float d) {} }
    public struct Vector2 { public Vector2(float a, float b) {} }
    public class Sprite { public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot) { return new Sprite(); } }
    public static class Debug { public static void LogError(object value) {} public static void LogWarning(object value) {} }
}
namespace UnityEngine.Networking
{
    public class UnityWebRequest : IDisposable
    {
        public enum Result { Success, ConnectionError }
        public Result result;
        public static bool FailNext;
        public string error = "test failure";
        public long responseCode = 403;
        public int timeout;
        public object SendWebRequest() { return new object(); }
        public void Dispose() {}
    }
    public static class UnityWebRequestTexture
    {
        public static UnityWebRequest GetTexture(string url)
        {
            var request = new UnityWebRequest { result = UnityWebRequest.FailNext ? UnityWebRequest.Result.ConnectionError : UnityWebRequest.Result.Success };
            UnityWebRequest.FailNext = false;
            return request;
        }
    }
    public static class DownloadHandlerTexture { public static UnityEngine.Texture2D GetContent(UnityWebRequest request) { return new UnityEngine.Texture2D(); } }
}
namespace Tetra
{
    public class Property { public bool AsBool = true; public string AsString = "{\"Fa\":\"test\"}"; }
    public class Entity
    {
        public Property this[string key] { get { return new Property(); } }
        public void Update(Action done) { done(); }
    }
    public static class TetraServer
    {
        public static class EntityManager { public static Entity GetEntity(string name, string group) { return new Entity(); } }
    }
}
public static class PanelPreloadRunner
{
    public static readonly List<IEnumerator> Pending = new List<IEnumerator>();
    public static void Run(IEnumerator routine) { Pending.Add(routine); }
}
public static class AnnouncementPreloadRegression
{
    private static void Drain(IEnumerator routine)
    {
        while (routine.MoveNext())
            if (routine.Current is IEnumerator nested) Drain(nested);
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static void Main()
    {
        int loginDone = 0, menuDone = 0;
        UnityEngine.Networking.UnityWebRequest.FailNext = true;
        // Null models the login caller already destroyed during a scene switch.
        AnnouncementManager.PreloadAnnouncement(null, () => loginDone++);
        AnnouncementManager.PreloadAnnouncement(new UnityEngine.MonoBehaviour(), () => menuDone++);
        Check(PanelPreloadRunner.Pending.Count == 2, "Login and menu must share one watchdog/download");
        Check(loginDone == 0 && menuDone == 0, "Must wait for the image, not merely the config");
        var firstTimeout = PanelPreloadRunner.Pending[0];
        var failedDownload = PanelPreloadRunner.Pending[1];
        Check(failedDownload.MoveNext(), "Download should await transport");
        Drain((IEnumerator)failedDownload.Current);
        Check(!failedDownload.MoveNext(), "Failed transport should complete");
        Check(loginDone == 1 && menuDone == 1 && !AnnouncementManager.IsPreloaded, "Failed image must release waiters and permit retry");
        AnnouncementManager.PreloadAnnouncement(null, () => menuDone++);
        Check(PanelPreloadRunner.Pending.Count == 4, "A retry must start another persistent request");
        while (firstTimeout.MoveNext()) {}
        Check(menuDone == 1, "Old timeout must not complete a newer request");
        var success = PanelPreloadRunner.Pending[3];
        Drain(success);
        Check(menuDone == 2 && AnnouncementManager.IsPreloaded && AnnouncementManager.CachedSprite != null, "Retry must produce a usable sprite after login caller disappeared");
        AnnouncementManager.PreloadAnnouncement(null, () => menuDone++);
        Check(menuDone == 3 && PanelPreloadRunner.Pending.Count == 4, "Successful preload should be immediately reusable");
        Console.WriteLine("PASS: scene-independent image request, shared waiters, failed-image retry, stale timeout isolation, valid-sprite reuse.");
    }
}
