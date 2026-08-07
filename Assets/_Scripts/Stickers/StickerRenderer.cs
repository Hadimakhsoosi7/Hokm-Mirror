using System.IO;
using UnityEngine;
using UnityEngine.UI;
using LottiePlugin; // اصلاح فضای نام بر اساس سورس کد شما

[RequireComponent(typeof(RawImage))]
public class StickerRenderer : MonoBehaviour
{
    [Header("Sticker Settings")]
    [Tooltip("نام فایل استیکر را در پوشه StreamingAssets بدون پسوند بنویسید")]
    public string stickerFileName = "mySticker";

    [Tooltip("رزولوشن رندر (برای گوشی‌های ضعیف روی 256 یا 512 تنظیم کنید)")]
    public uint textureSize = 256;

    private RawImage targetImage;
    private LottieAnimation lottieAnim;

    void Start()
    {
        targetImage = GetComponent<RawImage>();
        LoadAndPlaySticker();
    }

    void Update()
    {
        // برای پخش انیمیشن باید متد Update کلاس LottieAnimation به طور مداوم صدا زده شود
        if (lottieAnim != null && lottieAnim.IsPlaying)
        {
            lottieAnim.Update(1f); // 1f به معنی سرعت پخش نرمال است
        }
    }

    public void LoadAndPlaySticker()
    {
        string fullPath = Path.Combine(Application.streamingAssetsPath, stickerFileName + ".tgs");
        string jsonContent = TelegramStickerParser.ExtractJson(fullPath);

        if (string.IsNullOrEmpty(jsonContent))
        {
            Debug.LogError("متن JSON استیکر خالی است یا استخراج با مشکل مواجه شد.");
            return;
        }

        if (lottieAnim != null)
        {
            lottieAnim.Dispose();
        }

        // استفاده از متد صحیح بر اساس سورس شما: LoadFromJsonData
        // پارامتر دوم (resourcesPath) رو خالی پاس می‌دیم چون استیکرهای تلگرام نیازی به فایل خارجی ندارند
        lottieAnim = LottieAnimation.LoadFromJsonData(jsonContent, "", textureSize, textureSize);

        targetImage.texture = lottieAnim.Texture;

        lottieAnim.Play();
    }

    // این متد برای پیاده‌سازی سیستم "فریز کردن" استیکرهای قدیمی استفاده می‌شود
    public void FreezeSticker()
    {
        if (lottieAnim != null)
        {
            lottieAnim.Pause();
        }
    }

    void OnDestroy()
    {
        if (lottieAnim != null)
        {
            lottieAnim.Dispose();
        }
    }
}