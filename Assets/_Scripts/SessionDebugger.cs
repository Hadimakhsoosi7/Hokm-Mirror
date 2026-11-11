using UnityEngine;
using Tetra;
using Tetra.Core;

public class SessionDebugger : MonoBehaviour
{
    private static SessionDebugger instance;

    private bool lastSessionState = false;
    private bool lastOnlineState = false;
    private bool lastConnectedState = false;
    private float sessionStartTime = -1f;

    private void Awake()
    {
        // Singleton محافظت شده
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        GameLog.LogWarning("[SessionDebugger] 🛡️ INITIALIZED — DontDestroyOnLoad set");
    }

    private void OnEnable()
    {
        TetraServer.OnDisconnect += OnDisconnected;
        TetraServer.OnLoginToServer += OnLogin;
        TetraServer.OnConnectToServer += OnConnected;
        GameLog.LogWarning("[SessionDebugger] 📡 Events SUBSCRIBED");
    }

    private void OnDisable()
    {
        // ⚠️ لاگ بذار تا بفهمیم کی و چرا غیرفعال میشه
        Debug.LogError($"[SessionDebugger] ⚠️ OnDisable CALLED! This should NOT happen!");
        Debug.LogError($"  → StackTrace:\n{System.Environment.StackTrace}");

        TetraServer.OnDisconnect -= OnDisconnected;
        TetraServer.OnLoginToServer -= OnLogin;
        TetraServer.OnConnectToServer -= OnConnected;
    }

    private void OnDestroy()
    {
        // ⚠️ لاگ بذار تا بفهمیم کی و چرا حذف میشه
        Debug.LogError($"[SessionDebugger] 💀 OnDestroy CALLED! WHO KILLED ME?");
        Debug.LogError($"  → HasGameSession: {TetraServer.HasGameSession}");
        Debug.LogError($"  → IsOnline: {TetraServer.IsOnline}");
        Debug.LogError($"  → StackTrace:\n{System.Environment.StackTrace}");
    }

    private void OnConnected()
    {
        GameLog.Log("[SessionDebugger] 🔌 Connected to server");
    }

    private void OnLogin()
    {
        GameLog.Log($"[SessionDebugger] ✅ Logged in | HasGameSession: {TetraServer.HasGameSession}");
    }

    private void OnDisconnected(DisconnectReason reason)
    {
        Debug.LogError($"[SessionDebugger] ❌ DISCONNECTED!");
        Debug.LogError($"  → Reason: {reason}");
        Debug.LogError($"  → HasGameSession: {TetraServer.HasGameSession}");
        Debug.LogError($"  → IsOnline: {TetraServer.IsOnline}");
        Debug.LogError($"  → Session alive for: {(sessionStartTime > 0 ? (Time.time - sessionStartTime).ToString("F1") + "s" : "N/A")}");
        Debug.LogError($"  → StackTrace:\n{System.Environment.StackTrace}");
    }

    private void Update()
    {
        // --- Session State ---
        bool currentSession = TetraServer.HasGameSession;
        if (currentSession != lastSessionState)
        {
            if (currentSession)
            {
                sessionStartTime = Time.time;
                GameLog.Log($"[SessionDebugger] 🟢 Session STARTED | Frame: {Time.frameCount}");
            }
            else
            {
                float duration = sessionStartTime > 0
                    ? Time.time - sessionStartTime
                    : -1f;

                Debug.LogError($"[SessionDebugger] 🔴 SESSION LOST!");
                Debug.LogError($"  → IsOnline: {TetraServer.IsOnline}");
                Debug.LogError($"  → IsConnected: {TetraServer.IsConnected}");
                Debug.LogError($"  → Duration: {(duration >= 0 ? duration.ToString("F1") + "s" : "unknown")}");
                Debug.LogError($"  → Frame: {Time.frameCount}");
                Debug.LogError($"  → StackTrace:\n{System.Environment.StackTrace}");

                sessionStartTime = -1f;
            }
            lastSessionState = currentSession;
        }

        // --- Online State ---
        bool currentOnline = TetraServer.IsOnline;
        if (currentOnline != lastOnlineState)
        {
            if (currentOnline)
                GameLog.Log("[SessionDebugger] 🌐 Now ONLINE");
            else
                GameLog.LogWarning("[SessionDebugger] 📴 Now OFFLINE");
            lastOnlineState = currentOnline;
        }

        // --- Connection State ---
        bool currentConnected = TetraServer.IsConnected;
        if (currentConnected != lastConnectedState)
        {
            if (currentConnected)
                GameLog.Log("[SessionDebugger] 🔗 Socket CONNECTED");
            else
                GameLog.LogWarning("[SessionDebugger] 🔗 Socket DISCONNECTED");
            lastConnectedState = currentConnected;
        }
    }
}
