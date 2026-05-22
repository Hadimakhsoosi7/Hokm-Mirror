using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class ConnectionMonitor : MonoBehaviour
{
    private bool wasConnected = false;

    private void Start()
    {
        // وضعیت اولیه را ثبت می‌کنیم
        wasConnected = TetraServer.IsConnected;
    }

    private void Update()
    {
        // ۱. بررسی آنی سخت‌افزار: آیا وای‌فای/دیتا دستگاه کلاً خاموش شده است؟
        bool isDeviceOffline = Application.internetReachability == NetworkReachability.NotReachable;

        // ۲. بررسی نرم‌افزاری: آیا ارتباط سوکت با سرور قطع شده است؟
        bool isServerDisconnected = wasConnected && !TetraServer.IsConnected;

        // اگر هر کدام از این دو حالت رخ داد، یعنی ارتباط قطع است
        if (isDeviceOffline || isServerDisconnected)
        {
            // جلوگیری از اجرای چندباره
            if (wasConnected)
            {
                wasConnected = false;
                HandleDisconnection();
            }
        }
        else if (!wasConnected && !isDeviceOffline && TetraServer.IsConnected)
        {
            wasConnected = true;
        }
    }

    private void HandleDisconnection()
    {
        Debug.Log("<color=red>[ConnectionMonitor] Connection lost! Returning to LoginScene...</color>");

        // بازگشت به صفحه لاگین
        SceneManager.LoadScene("LoginScene");
    }
}