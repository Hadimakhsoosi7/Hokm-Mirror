using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using LottiePlugin;

[RequireComponent(typeof(RawImage))]
public class StickerRenderer : MonoBehaviour
{
    [Header("Sticker Settings")]
    public string stickerFileName = "mySticker";
    public uint textureSize = 256;

    [Header("Performance Settings")]
    [Tooltip("نرخ فریم انیمیشن استیکر (۳۰ برای عملکرد بهتر)")]
    public float targetFPS = 30f;

    private float timeSinceLastUpdate = 0f;

    private RawImage targetImage;
    private LottieAnimation lottieAnim;

    // یک دیکشنری استاتیک برای ذخیره متون JSON در رم
    // استاتیک بودن باعث می‌شود همه استیکرها به یک کش مشترک دسترسی داشته باشند
    private static Dictionary<string, string> jsonCache = new Dictionary<string, string>();

    void Start()
    {
        targetImage = GetComponent<RawImage>();
        StartCoroutine(LoadAndPlayStickerRoutine());
    }

    void Update()
    {
        if (lottieAnim != null && lottieAnim.IsPlaying)
        {
            timeSinceLastUpdate += Time.deltaTime;

            float timePerFrame = 1f / targetFPS;

            if (timeSinceLastUpdate >= timePerFrame)
            {
                lottieAnim.Update(1f);

                timeSinceLastUpdate -= timePerFrame;
            }
        }
    }

    private IEnumerator LoadAndPlayStickerRoutine()
    {
        string jsonContent = null;

        // قدم اول: بررسی کش - اگر استیکر قبلاً لود شده، فقط از رم بخوان
        if (jsonCache.ContainsKey(stickerFileName))
        {
            jsonContent = jsonCache[stickerFileName];
        }
        else
        {
            // قدم دوم: خواندن بایت‌های فایل
            string fullPath = Path.Combine(Application.streamingAssetsPath, stickerFileName + ".tgs");
            byte[] fileData = null;

            if (fullPath.Contains("://") || fullPath.Contains(":///"))
            {
                using (UnityWebRequest www = UnityWebRequest.Get(fullPath))
                {
                    yield return www.SendWebRequest();

                    if (www.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogError($"خطا در بارگذاری استیکر: {www.error}");
                        yield break;
                    }
                    fileData = www.downloadHandler.data;
                }
            }
            else
            {
                if (File.Exists(fullPath))
                {
                    fileData = File.ReadAllBytes(fullPath);
                }
            }

            if (fileData != null && fileData.Length > 0)
            {
                // قدم سوم: انتقال عملیات سنگین Unzip به یک ترد دیگر با Task.Run
                Task<string> extractTask = Task.Run(() => TelegramStickerParser.ExtractJson(fileData));

                // منتظر می‌مانیم تا ترد پس‌زمینه کارش تمام شود بدون اینکه بازی فریز شود
                yield return new WaitUntil(() => extractTask.IsCompleted);

                jsonContent = extractTask.Result;

                // ذخیره در کش برای دفعات بعد
                if (!string.IsNullOrEmpty(jsonContent))
                {
                    jsonCache[stickerFileName] = jsonContent;
                }
            }
        }

        if (string.IsNullOrEmpty(jsonContent))
        {
            Debug.LogError("محتوای استیکر یافت نشد.");
            yield break;
        }

        if (lottieAnim != null)
        {
            lottieAnim.Dispose();
        }

        // قدم چهارم: ساخت انیمیشن از دیتای استخراج شده
        lottieAnim = LottieAnimation.LoadFromJsonData(jsonContent, "", textureSize, textureSize);
        targetImage.texture = lottieAnim.Texture;
        lottieAnim.Play();
    }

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