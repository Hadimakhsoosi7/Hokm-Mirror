using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class UIStickerPlayer : MonoBehaviour
{
    [Header("Settings")]
    public Material masterMaterial;
    public float fps = 15f;

    void Start()
    {
        SetupSticker();
    }

    public void SetupSticker()
    {
        RawImage rawImage = GetComponent<RawImage>();
        Texture texture = rawImage.texture;

        if (texture == null || masterMaterial == null) return;

        Material matInstance = new Material(masterMaterial);

        float columns = 5f;
        float rows = columns * ((float)texture.height / (float)texture.width);
        int finalRows = Mathf.RoundToInt(rows);

        // --- استخراج تعداد فریم از اسم عکس ---
        int totalFrames = finalRows * (int)columns; // حالت پیش‌فرض (همه خانه‌ها پر هستند)
        string texName = texture.name;

        int startIndex = texName.LastIndexOf('[');
        int endIndex = texName.LastIndexOf(']');

        // اگر براکت در اسم پیدا شد، عدد داخلش رو می‌خونیم
        if (startIndex >= 0 && endIndex > startIndex)
        {
            string numberStr = texName.Substring(startIndex + 1, endIndex - startIndex - 1);
            if (int.TryParse(numberStr, out int parsedFrames))
            {
                totalFrames = parsedFrames;
            }
        }
        // ------------------------------------

        // ارسال متغیرها به شیدر گراف
        matInstance.SetFloat("_Columns", columns);
        matInstance.SetFloat("_Rows", finalRows);
        matInstance.SetFloat("_FPS", fps);
        matInstance.SetFloat("_TotalFrames", totalFrames); // ارسال تعداد دقیق فریم‌ها به شیدر

        matInstance.SetTexture("_MainTex", texture);
        rawImage.material = matInstance;
    }

    void OnDestroy()
    {
        RawImage rawImage = GetComponent<RawImage>();
        if (rawImage != null && rawImage.material != null)
        {
            Destroy(rawImage.material);
        }
    }
}