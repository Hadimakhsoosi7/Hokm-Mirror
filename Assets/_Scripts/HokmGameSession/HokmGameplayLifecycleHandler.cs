using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class HokmGameplayLifecycleHandler : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string loginSceneName = "LoginScene"; // نام صحنه لودینگ و لاگین شما

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            // 1. بازی مینیمایز شد و به پس‌زمینه رفت
            Debug.Log("<color=yellow>[Lifecycle] Game moved to BACKGROUND. Freezing local state...</color>");

            /* نکته اختیاری: اگر می‌خواهید سرور بلافاصله و بدون منتظر ماندن برای تایم‌اوت سوکت، 
               بات را جایگزین شما کند، می‌توانید خط زیر را فعال کنید:
               TetraServer.Disconnect(true);
            */
        }
        else
        {
            // 2. بازیکن برنامه را باز کرد و به پیش‌زمینه برگشت
            Debug.Log("<color=yellow>[Lifecycle] Game moved to FOREGROUND. Checking network status...</color>");
            StartCoroutine(CheckNetworkOnResumeRoutine());
        }
    }

    private IEnumerator CheckNetworkOnResumeRoutine()
    {
        // یک فریم صبر می‌کنیم تا وضعیت نهایی سوکت شبکه توسط سیستم‌عامل و تترا آپدیت شود
        yield return null;

        // اگر اتصال با سرور قطع شده باشد (که در اکثر مینیمایزهای طولانی اتفاق می‌افتد)
        if (!TetraServer.IsConnected)
        {
            Debug.Log("<color=red>[Lifecycle] Connection lost during pause. Redirecting to Login for recovery...</color>");

            // هدایت بازیکن به صحنه لاگین
            SceneManager.LoadScene(loginSceneName);
        }
        else
        {
            Debug.Log("<color=green>[Lifecycle] Connection alive! Continuing game seamlessly.</color>");
        }
    }
}