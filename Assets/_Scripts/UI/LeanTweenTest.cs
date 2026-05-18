using UnityEngine;
using UnityEngine.UI;

public class TrumpAnimatorController : MonoBehaviour
{
    [Header("UI References")]
    public Image trumpImage;       // کامپوننت Image که عکس خال روی آن می‌افتد
    public RectTransform targetUI; // جایگاه اصلی در گوشه صفحه (مقصد)
    public RectTransform startPoint; // یک آبجکت خالی در وسط صفحه (مبدا)

    [Header("Animation Settings")]
    public float animationDuration = 1.0f; // زمان انیمیشن
    public float startScaleMultiplier = 2.5f; // چقدر در مرکز بزرگ‌تر باشد

    private Vector3 endPosition;
    private Vector3 endScale;
    private bool isInitialized = false;

    private void Start()
    {
        InitializeIfNeeded();
    }

    private void InitializeIfNeeded()
    {
        if (!isInitialized && targetUI != null)
        {
            // ذخیره جایگاه و سایز گوشه صفحه (فضای جهانی)
            endPosition = targetUI.position;
            endScale = targetUI.localScale;
            targetUI.gameObject.SetActive(false); // در ابتدا مخفی باشد
            isInitialized = true;
        }
    }

    // این متد از بیرون (توسط HokmUIManager) صدا زده می‌شود
    public void PlayTrumpAnimation(Sprite trumpSprite)
    {
        InitializeIfNeeded();

        if (targetUI == null || startPoint == null || trumpImage == null)
        {
            Debug.LogError("[TrumpAnimator] رفرنس‌ها ست نشده‌اند!");
            return;
        }

        // ۱. ست کردن عکس خال و روشن کردن آبجکت
        trumpImage.sprite = trumpSprite;
        targetUI.gameObject.SetActive(true);

        // ۲. متوقف کردن انیمیشن‌های قبلی
        LeanTween.cancel(targetUI.gameObject);

        // ۳. پرش به مبدا (مرکز)، بزرگ شدن و چرخش ۹۰ درجه (لبه کارت)
        targetUI.position = startPoint.position;
        targetUI.localScale = endScale * startScaleMultiplier;
        targetUI.localRotation = Quaternion.Euler(0, 90f, 0);

        // ۴. اجرای انیمیشن‌های نرم (Card Flip 3D)
        LeanTween.move(targetUI.gameObject, endPosition, animationDuration)
            .setEase(LeanTweenType.easeInOutCubic);

        LeanTween.scale(targetUI, endScale, animationDuration)
            .setEase(LeanTweenType.easeInOutCubic);

        LeanTween.rotateAroundLocal(targetUI.gameObject, Vector3.up, 360f + 90f, animationDuration)
            .setEase(LeanTweenType.easeInOutCubic);
    }
}