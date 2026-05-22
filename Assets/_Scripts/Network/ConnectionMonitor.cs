using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class ConnectionMonitor : MonoBehaviour
{
    private bool wasConnected = false;

    private void Start()
    {
        // در شروع بازی وضعیت را ثبت می‌کنیم
        wasConnected = TetraServer.IsConnected;
    }

    private void Update()
    {
        // اگر قبلاً وصل بودیم و الان قطع شد، یعنی اینترنت افتاده است
        if (wasConnected && !TetraServer.IsConnected)
        {
            wasConnected = false;
            HandleDisconnection();
        }
        else if (!wasConnected && TetraServer.IsConnected)
        {
            wasConnected = true; // اگر دوباره وصل شد، وضعیت را آپدیت می‌کنیم
        }
    }

    private void HandleDisconnection()
    {
        Debug.Log("<color=red>[ConnectionMonitor] Connection lost! Returning to LoginScene...</color>");

        // بازگشت به صحنه لاگین (دقت کنید اسم صحنه لاگین پروژه شما همین باشد)
        SceneManager.LoadScene("LoginScene");
    }
}