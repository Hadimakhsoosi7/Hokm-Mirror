using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;

public class AnnouncementUI : MonoBehaviour
{
    [Header("UI Elements")]
    public GameObject newsPanel;
    // پیشنهاد: یک ابجکت لودینگ ساده هم داشته باشید تا وقتی عکس داره دانلود میشه کاربر بفهمه اتفاقی داره می‌افته
    public GameObject loadingIndicator;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public TextMeshProUGUI messageText;
    public Image bannerImage;

    private static bool hasShownThisSession = false;

    void Start()
    {
        // مطمئن می‌شویم پنل و لودینگ در ابتدا خاموش هستند
        newsPanel.SetActive(false);
        if (loadingIndicator != null) loadingIndicator.SetActive(false);

        if (!hasShownThisSession)
        {
            LoadPanelData();
        }
    }

    private void LoadPanelData()
    {
        AnnouncementManager.FetchAnnouncementConfig((panelData) =>
        {
            if (panelData != null && panelData.isActive)
            {
                // اول متن‌ها را آماده می‌کنیم (چون متنی هستند و سریع آماده می‌شوند)
                titleText.text = panelData.title;
                if (subtitleText != null) subtitleText.text = panelData.subtitle;
                messageText.text = panelData.message;

                // حالا بررسی می‌کنیم عکس دارد یا نه
                if (!string.IsNullOrEmpty(panelData.imageUrl))
                {
                    // اگر عکس داشت، کوروتین دانلود را استارت می‌زنیم
                    // پنل را فعلاً روشن نمی‌کنیم
                    StartCoroutine(DownloadImage(panelData.imageUrl));
                }
                else
                {
                    // اگر اصلاً عکسی در کار نبود، همین الان پنل را نشان بده
                    ShowPanelFinal();
                }
            }
        });
    }

    IEnumerator DownloadImage(string url)
    {
        // (اختیاری) روشن کردن لودینگ قبل از شروع دانلود
        if (loadingIndicator != null) loadingIndicator.SetActive(true);

        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
        {
            yield return request.SendWebRequest();

            // دانلود تمام شد (چه موفق، چه خطا)
            if (loadingIndicator != null) loadingIndicator.SetActive(false);

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                bannerImage.sprite = sprite;

                // *** حالا که عکس با موفقیت اعمال شد، پنل را روشن کن ***
                ShowPanelFinal();
            }
            else
            {
                Debug.LogError("[AnnouncementUI] Error downloading image: " + request.error);
                // تصمیم با شماست: اگر عکس دانلود نشد، پنل را نشان ندهیم، یا بدون عکس نشان دهیم؟
                // معمولاً بهتر است متن خبر نمایش داده شود حتی اگر عکس لود نشد:
                ShowPanelFinal();
            }
        }
    }

    // این متد را ساختیم تا کدِ روشن کردن پنل و تنظیم فلگ تکراری نشود
    private void ShowPanelFinal()
    {
        newsPanel.SetActive(true);
        hasShownThisSession = true;
    }

    public void ClosePanel()
    {
        newsPanel.SetActive(false);
    }
}