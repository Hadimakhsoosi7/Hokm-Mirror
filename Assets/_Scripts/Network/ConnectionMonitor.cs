using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class ConnectionMonitor : MonoBehaviour
{
    [Header("Scenes")]
    [SerializeField] private string loginSceneName = "LoginScene";
    [SerializeField] private string gameSceneName = "GameScene - Copy";

    private void Start()
    {
        TetraServer.OnDisconnect += HandleDisconnection;
    }

    private void HandleDisconnection(Tetra.Core.DisconnectReason reason)
    {
        if (AccountLoginRecoveryUI.IsSwitchingAccount) return;
        string currentScene = SceneManager.GetActiveScene().name;

        // 🟢 بررسی جدید: آیا کاربر رفته پیامک بفرسته؟
        if (PhoneRecoveryBridge.IsRecoveryActive || AccountLoginRecoveryUI.IsOpen)
        {
            GameLog.Log("<color=cyan>[ConnectionMonitor] Ignoring disconnect because SMS Recovery is active. Reconnecting silently...</color>");
            // چون سوکت قطع شده، سعی می‌کنیم تو بک‌گراند دوباره وصلش کنیم
            // تا وقتی کاربر برگشت، سرور بازی هم وصل باشه
            StartCoroutine(TryReconnectInGame());
            return; // ⛔ از ادامه کد جلوگیری می‌کنیم تا صحنه لود نشه
        }

        if (currentScene == gameSceneName)
        {
            AnalyticsManager.Track("match_disconnected", new { schema_v = 2, scope = "match", reason = reason.ToString() });
            GameLog.Log("<color=yellow>[ConnectionMonitor] Disconnected in-game. Attempting background reconnect...</color>");
            StartCoroutine(TryReconnectInGame());
        }
        else if (currentScene != loginSceneName)
        {
            AnalyticsManager.Track("menu_disconnected", new { schema_v = 2, scope = "menu", reason = reason.ToString() });
            GameLog.Log("<color=red>[ConnectionMonitor] Connection lost in Menu! Returning to LoginScene...</color>");
            SceneManager.LoadScene(loginSceneName);
        }
    }

    private IEnumerator TryReconnectInGame()
    {
        bool inMatch = SceneManager.GetActiveScene().name == gameSceneName
            && !PhoneRecoveryBridge.IsRecoveryActive && !AccountLoginRecoveryUI.IsOpen;
        while (!TetraServer.IsConnected)
        {
            if (Application.internetReachability != NetworkReachability.NotReachable)
            {
                GameLog.Log("[ConnectionMonitor] Sending reconnect ping...");
                TetraServer.Connect();
            }
            yield return new WaitForSeconds(3f);
        }

        if (inMatch) AnalyticsManager.Track("match_reconnected", new { schema_v = 2, scope = "match" });
        GameLog.Log("<color=green>[ConnectionMonitor] Background reconnect successful!</color>");
    }

    private void OnDestroy()
    {
        TetraServer.OnDisconnect -= HandleDisconnection;
    }
}
