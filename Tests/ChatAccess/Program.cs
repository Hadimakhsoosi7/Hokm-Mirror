using System;
using System.Collections.Generic;
using System.Reflection;

// Minimal transport/clock doubles; exercise the production permission component itself.
namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { SubsystemRegistration, BeforeSceneLoad }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {} }
    public class MonoBehaviour { protected static void DontDestroyOnLoad(object value) {} }
    public class GameObject { public GameObject(string name) {} public T AddComponent<T>() where T : new() => new T(); }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float value) {} }
    public static class Time { public static float realtimeSinceStartup; }
}
public static class PhoneRecoveryBridge { public static Action<bool, string> OnChangeBindStatus; }
namespace Tetra
{
    public static class TetraServer
    {
        public static bool IsOnline = true;
        public static string AccountId = "player-a";
        public static event Action OnLoginToServer;
        public static void Login() => OnLoginToServer?.Invoke();
        public static class EntityManager
        {
            public static FakeEntity Current = new FakeEntity();
            public static FakeEntity GetEntity(string name, string group) => Current;
        }
    }
    public class FakeResult { public bool Success = true; public string Value; }
    public class FakeEntity
    {
        public readonly List<Action<FakeResult>> Requests = new List<Action<FakeResult>>();
        public void RPC(string method, Action<FakeResult> callback) => Requests.Add(callback);
    }
}
public static class Program
{
    private static int checks;
    private static ChatPhoneAccess host;
    private static void Call(string name, params object[] args) => typeof(ChatPhoneAccess)
        .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
        .Invoke(name == "Tick" || name == "OnEnable" || name == "OnDisable" ? host : null, args);
    private static void Check(bool pass, string name) { checks++; if (!pass) throw new Exception(name); }
    private static void Tick(float time) { UnityEngine.Time.realtimeSinceStartup = time; Call("Tick"); }
    private static void Reply(bool required, bool verified)
    {
        var requests = Tetra.TetraServer.EntityManager.Current.Requests;
        requests[requests.Count - 1](new Tetra.FakeResult { Value = "{\"require_verified_phone\":" + required.ToString().ToLowerInvariant() +
            ",\"has_verified_phone\":" + verified.ToString().ToLowerInvariant() + "}" });
    }
    public static void Main()
    {
        Call("ResetStatics"); Call("Bootstrap");
        host = (ChatPhoneAccess)typeof(ChatPhoneAccess).GetField("instance", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        Call("OnEnable");
        int popupRequests = 0;
        ChatPhoneAccess.RegistrationRequested += () => popupRequests++;
        Check(!ChatPhoneAccess.CanSend, "initial state blocks");
        Check(!ChatPhoneAccess.RequestSendPermission() && popupRequests == 0, "unknown permission never opens registration popup");
        foreach (bool required in new[] { false, true })
        foreach (bool verified in new[] { false, true })
        {
            ChatPhoneAccess.Refresh(); Tick(0); Reply(required, verified);
            Check(ChatPhoneAccess.IsReady, "reply ready");
            Check(ChatPhoneAccess.CanSend == (!required || verified), "permission matrix");
            Check(ChatPhoneAccess.RequiresPhoneRegistration == (required && !verified), "overlay matrix");
            int previousRequests = popupRequests;
            Check(ChatPhoneAccess.RequestSendPermission() == (!required || verified), "send click permission matrix");
            Check(popupRequests == previousRequests + (required && !verified ? 1 : 0), "one popup request per restricted send click");
        }
        Tick(16); Reply(true, false);
        Check(ChatPhoneAccess.RequiresPhoneRegistration, "remote toggle without restart");
        int beforeClick = popupRequests;
        Check(!ChatPhoneAccess.RequestSendPermission() && popupRequests == beforeClick + 1, "first restricted send opens popup immediately");
        PhoneRecoveryBridge.OnChangeBindStatus(true, "Unknown");
        Check(!ChatPhoneAccess.CanSend, "fake bind event never grants permission");
        Tick(17); Reply(true, true);
        Check(ChatPhoneAccess.CanSend, "confirmed bind unlocks");
        Tick(33);
        var pending = Tetra.TetraServer.EntityManager.Current.Requests;
        var obsolete = pending[pending.Count - 1];
        Tetra.TetraServer.AccountId = "player-b"; Tick(34);
        obsolete(new Tetra.FakeResult { Value = "{\"require_verified_phone\":false,\"has_verified_phone\":true}" });
        Check(!ChatPhoneAccess.IsReady, "old account callback ignored");
        Reply(true, false);
        Check(!ChatPhoneAccess.CanSend, "new account remains locked");
        Tick(50); Tick(61);
        Check(!ChatPhoneAccess.IsReady && !ChatPhoneAccess.CanSend, "timeout blocks");
        Tick(67); Reply(false, false);
        Check(ChatPhoneAccess.CanSend, "retry recovers");
        Tetra.TetraServer.Login();
        Check(!ChatPhoneAccess.IsReady, "same-account reconnect invalidates old permission");
        Tick(68); Reply(false, false);
        Tick(83);
        pending[pending.Count - 1](new Tetra.FakeResult { Value = "{}" });
        Check(!ChatPhoneAccess.IsReady, "missing fields block");
        Tick(99);
        pending[pending.Count - 1](new Tetra.FakeResult { Value = "invalid-json" });
        Check(!ChatPhoneAccess.CanSend, "malformed response blocks");
        Tetra.TetraServer.IsOnline = false; Tick(100);
        Check(!ChatPhoneAccess.CanSend, "disconnect blocks");
        Tetra.TetraServer.IsOnline = true;
        Tetra.TetraServer.EntityManager.Current = null; Tick(101);
        Check(!ChatPhoneAccess.IsReady, "missing entity blocks");
        Call("OnDisable");
        Console.WriteLine(checks + " chat access checks passed.");
    }
}
