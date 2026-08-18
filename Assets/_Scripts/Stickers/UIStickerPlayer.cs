using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class UIStickerPlayer : MonoBehaviour
{
    [Header("Settings")]
    public Material masterMaterial;
    public float fps = 15f;

    // 🟢 متغیری برای نگهداری متریالی که با کد می‌سازیم
    private Material _instancedMaterial;

    void Start()
    {
        SetupSticker();
    }

    public void SetupSticker()
    {
        RawImage rawImage = GetComponent<RawImage>();
        Texture texture = rawImage.texture;

        if (texture == null || masterMaterial == null) return;

        // 🟢 اگر از قبل متریالی ساخته بودیم، آن را پاک می‌کنیم تا حافظه نشت نکند
        if (_instancedMaterial != null)
        {
            Destroy(_instancedMaterial);
        }

        // ساخت متریال جدید و ذخیره در متغیر خودمان
        _instancedMaterial = new Material(masterMaterial);

        float columns = 5f;
        float rows = columns * ((float)texture.height / (float)texture.width);
        int finalRows = Mathf.RoundToInt(rows);

        // --- استخراج تعداد فریم از اسم عکس ---
        int totalFrames = finalRows * (int)columns;
        string texName = texture.name;

        int startIndex = texName.LastIndexOf('[');
        int endIndex = texName.LastIndexOf(']');

        if (startIndex >= 0 && endIndex > startIndex)
        {
            string numberStr = texName.Substring(startIndex + 1, endIndex - startIndex - 1);
            if (int.TryParse(numberStr, out int parsedFrames))
            {
                totalFrames = parsedFrames;
            }
        }
        // ------------------------------------

        _instancedMaterial.SetFloat("_Columns", columns);
        _instancedMaterial.SetFloat("_Rows", finalRows);
        _instancedMaterial.SetFloat("_FPS", fps);
        _instancedMaterial.SetFloat("_TotalFrames", totalFrames);

        // اعمال متریال اختصاصی
        rawImage.material = _instancedMaterial;
    }

    void OnDestroy()
    {
        // 🟢 حالا فقط متریالی را حذف می‌کنیم که مطمئنیم خودمان ساخته‌ایم
        // و دیگر کاری به Default UI Material یونیتی نداریم
        if (_instancedMaterial != null)
        {
            Destroy(_instancedMaterial);
            _instancedMaterial = null;
        }
    }
}