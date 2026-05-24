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
        // به جای Update، از معماری رویدادمحور (Event-Driven) استفاده می‌کنیم
        TetraServer.OnDisconnect += HandleDisconnection;
    }

    private void HandleDisconnection(Tetra.Core.DisconnectReason reason)
    {
        string currentScene = SceneManager.GetActiveScene().name;

        if (currentScene == gameSceneName)
        {
            // 🟢 وسط بازی هستیم!
            // صحنه رو عوض نمی‌کنیم تا پنل Reconnect توی HokmUIManager بتونه نمایش داده بشه.
            // فقط یک کوروتین اجرا می‌کنیم که در پس‌زمینه مدام تلاش کنه دوباره وصل بشه.
            Debug.Log("<color=yellow>[ConnectionMonitor] Disconnected in-game. Attempting background reconnect...</color>");
            StartCoroutine(TryReconnectInGame());
        }
        else if (currentScene != loginSceneName)
        {
            // 🔴 تو منو یا لابی هستیم!
            // اینجا دلیلی نداره بمونیم، پرت میشیم به صفحه لاگین.
            Debug.Log("<color=red>[ConnectionMonitor] Connection lost in Menu! Returning to LoginScene...</color>");
            SceneManager.LoadScene(loginSceneName);
        }
    }

    private IEnumerator TryReconnectInGame()
    {
        // تا زمانی که وصل نشدیم، هر 3 ثانیه یک بار تلاش کن
        while (!TetraServer.IsConnected)
        {
            // فقط زمانی درخواست وصل شدن بفرست که وای‌فای/دیتای گوشی کلاً خاموش نباشه
            if (Application.internetReachability != NetworkReachability.NotReachable)
            {
                Debug.Log("[ConnectionMonitor] Sending reconnect ping...");
                TetraServer.Connect(); // فراخوانی اتصال مجدد تترا
            }

            yield return new WaitForSeconds(3f);
        }

        // اگر از حلقه اومدیم بیرون یعنی وصل شده!
        Debug.Log("<color=green>[ConnectionMonitor] Background reconnect successful!</color>");
    }

    private void OnDestroy()
    {
        TetraServer.OnDisconnect -= HandleDisconnection;
    }
}