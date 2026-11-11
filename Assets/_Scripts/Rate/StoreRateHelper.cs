using UnityEngine;

public static class StoreRateHelper
{
    public static void OpenRatePage()
    {
        string packageName = Application.identifier;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            // فراخوانی کلاس‌های بومی اندروید برای ساخت Intent
            AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent");
            string actionEdit = intentClass.GetStatic<string>("ACTION_EDIT");
            AndroidJavaObject intentObject = new AndroidJavaObject("android.content.Intent", actionEdit);
            
            AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri");
            AndroidJavaObject uriObject = uriClass.CallStatic<AndroidJavaObject>("parse", "bazaar://details?id=" + packageName);
            
            // ست کردن دیتا و مشخص کردن اینکه دقیقاً اپلیکیشن کافه‌بازار باید باز شود
            intentObject.Call<AndroidJavaObject>("setData", uriObject);
            intentObject.Call<AndroidJavaObject>("setPackage", "com.farsitel.bazaar");
            
            // دریافت اکتیویتی فعلی یونیتی و اجرای Intent
            AndroidJavaClass unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject currentActivity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            currentActivity.Call("startActivity", intentObject);
            
            GameLog.Log($"[StoreRateHelper-Bazaar] Intent sent successfully for {packageName}");
        }
        catch (System.Exception e)
        {
            // اگر کافه‌بازار نصب نبود یا خطایی رخ داد، نسخه وب باز می‌شود
            Debug.LogError("[StoreRateHelper-Bazaar] Failed to open via Intent. Error: " + e.Message);
            Application.OpenURL("https://cafebazaar.ir/app/" + packageName);
        }
#else
        Application.OpenURL("https://cafebazaar.ir/app/" + packageName);
#endif
    }
}