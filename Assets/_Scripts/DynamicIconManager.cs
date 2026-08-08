using UnityEngine;
using System;

public class DynamicIconManager : MonoBehaviour
{
    public static DynamicIconManager Instance { get; private set; }

    // پکیج نیم را دقیقاً مطابق با پروژه تنظیم کنید
    public string packageName = "com.yourstudio.hokm";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // وقتی کاربر وارد بازی می‌شود، آیکون به حالت عادی برمی‌گردد
        RestoreDefaultIcon();
        // همچنین آلارم‌های قبلی که برای تغییر آیکون رزرو شده بودند لغو می‌شوند
        CancelOfflineSchedule();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            // کاربر بازی را مینیمایز کرده است. 
            // زمان‌بندی برای ۳ ساعت آینده (۱۰۸۰۰ ثانیه) تنظیم می‌شود.
            // برای تست می‌توانید عدد 10 (۱۰ ثانیه) را وارد کنید.
            ScheduleOfflineSadIcon(10800);
        }
        else
        {
            // کاربر به بازی برگشته است
            CancelOfflineSchedule();
            RestoreDefaultIcon();
        }
    }

    // متد ارتباط با جاوا برای رزرو آلارم
    private void ScheduleOfflineSadIcon(int secondsDelay)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject context = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass pluginClass = new AndroidJavaClass(packageName + ".IconChangerPlugin"))
            {
                pluginClass.CallStatic("scheduleSadIcon", context, secondsDelay);
                Debug.Log("Sad Icon scheduled for " + secondsDelay + " seconds later.");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Error scheduling icon: " + e.Message);
        }
#endif
    }

    // متد ارتباط با جاوا برای لغو آلارم
    private void CancelOfflineSchedule()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject context = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass pluginClass = new AndroidJavaClass(packageName + ".IconChangerPlugin"))
            {
                pluginClass.CallStatic("cancelSadIcon", context);
            }
        }
        catch (Exception e) { }
#endif
    }

    // متد تغییر آیکون به حالت پیش‌فرض در لحظه
    private void RestoreDefaultIcon()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject context = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject packageManager = context.Call<AndroidJavaObject>("getPackageManager"))
            {
                int COMPONENT_ENABLED_STATE_ENABLED = 1;
                int COMPONENT_ENABLED_STATE_DISABLED = 2;
                int DONT_KILL_APP = 1;

                using (AndroidJavaObject defaultComponent = new AndroidJavaObject("android.content.ComponentName", packageName, packageName + ".DefaultIcon"))
                {
                    packageManager.Call("setComponentEnabledSetting", defaultComponent, COMPONENT_ENABLED_STATE_ENABLED, DONT_KILL_APP);
                }

                using (AndroidJavaObject sadComponent = new AndroidJavaObject("android.content.ComponentName", packageName, packageName + ".SadIcon"))
                {
                    packageManager.Call("setComponentEnabledSetting", sadComponent, COMPONENT_ENABLED_STATE_DISABLED, DONT_KILL_APP);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Restore Icon Error: " + e.Message);
        }
#endif
    }
}