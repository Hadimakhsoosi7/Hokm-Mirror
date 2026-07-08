using UnityEngine;

public static class SMSManager
{
    public static void OpenSMSApp(string destination, string body)
    {
        string escapedBody = System.Uri.EscapeDataString(body);

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
            using (AndroidJavaObject intentObject = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_VIEW")))
            using (AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri"))
            {
                // ساختن Uri استاندارد برای ارسال SMS در اندروید
                AndroidJavaObject uriObject = uriClass.CallStatic<AndroidJavaObject>("parse", $"smsto:{destination}");
                intentObject.Call<AndroidJavaObject>("setData", uriObject);
                intentObject.Call<AndroidJavaObject>("putExtra", "sms_body", body);
                
                // اجرای اکتیویتی پیامک
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    currentActivity.Call("startActivity", intentObject);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError("خطا در باز کردن اپلیکیشن پیامک در اندروید: " + ex.Message);
            // ابزار جایگزین ساده در صورت بروز خطا در نیتیو
            Application.OpenURL($"sms:{destination}?body={escapedBody}");
        }
#elif UNITY_IOS && !UNITY_EDITOR
        // استاندارد سیستم‌عامل iOS برای باز کردن پیامک
        Application.OpenURL($"sms:{destination}&body={escapedBody}");
#else
        Debug.LogWarning($"[EDITOR] اپلیکیشن SMS باز شد. مقصد: {destination} | متن: {body}");
#endif
    }
}