using UnityEngine;

public class LinkOpener : MonoBehaviour
{
    public void OpenURL(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            GameLog.LogWarning("Link not found");
            return;
        }

        // بررسی اینکه آیا لینک وارد شده مربوط به تلگرام است یا خیر
        if (url.Contains("t.me/"))
        {
            // استخراج آیدی کانال/گروه از آدرس
            string telegramId = url.Replace("https://t.me/", "")
                                   .Replace("http://t.me/", "")
                                   .Replace("t.me/", "")
                                   .Trim('/');

            // تبدیل لینک به دیپ‌لینک مخصوص اپلیکیشن تلگرام
            url = "tg://resolve?domain=" + telegramId;
        }

        // باز کردن لینک نهایی
        Application.OpenURL(url);
    }
}