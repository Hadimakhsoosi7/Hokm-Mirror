using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ThrowableAnimator : MonoBehaviour
{
    [Header("=== References ===")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private RectTransform throwableParent; // والدی که بالاتر از همه UIهاست تا آیتم روی میز بیفتد
    [SerializeField] private RectTransform[] profileAnchors = new RectTransform[4]; // جایگاه 4 پروفایل به ترتیب SeatIndex

    [Header("=== Animation Settings ===")]
    [SerializeField] private float flightDuration = 0.6f;
    [SerializeField] private float baseArcHeight = 300f; // ارتفاع کمان پرتاب در رزولوشن مرجع
    [SerializeField] private int tumbleRotations = 2; // چند دور در هوا بچرخد

    [Header("=== Responsiveness Settings ===")]
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private bool scaleByHeight = true;

    // کش کردن دیتای آیتم برای بهینه‌سازی
    private GameObject _dummyItemPrefab;

    private void Awake()
    {
        CreateDummyPrefab();
    }

    #region Helpers

    /// <summary>
    /// ساخت یک پریفب خام در حافظه برای جلوگیری از Instantiate کردن پریفب‌های سنگین
    /// </summary>
    private void CreateDummyPrefab()
    {
        _dummyItemPrefab = new GameObject("ThrowableDummy");
        _dummyItemPrefab.SetActive(false);
        RectTransform rt = _dummyItemPrefab.AddComponent<RectTransform>();
        _dummyItemPrefab.AddComponent<Image>();

        // سایز پیش‌فرض، می‌توانید بر اساس نیاز تغییر دهید
        rt.sizeDelta = new Vector2(120f, 120f);
        _dummyItemPrefab.transform.SetParent(transform, false);
    }

    /// <summary>
    /// محاسبه ارتفاع کمان داینامیک بر اساس سایز فعلی صفحه (مشابه متد GetResponsiveFanRadius شما)
    /// </summary>
    private float GetResponsiveArcHeight()
    {
        if (canvas == null) return baseArcHeight;

        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        if (canvasRect == null) return baseArcHeight;

        if (scaleByHeight)
            return baseArcHeight * (canvasRect.rect.height / referenceResolution.y);
        else
            return baseArcHeight * (canvasRect.rect.width / referenceResolution.x);
    }

    #endregion

    #region Animation Logic

    /// <summary>
    /// فراخوانی اصلی برای پخش انیمیشن پرتاب
    /// </summary>
    public void PlayThrowAnimation(int senderSeat, int targetSeat, Sprite itemSprite, Action onHitCallback = null)
    {
        if (senderSeat < 0 || senderSeat >= profileAnchors.Length || targetSeat < 0 || targetSeat >= profileAnchors.Length) return;
        if (profileAnchors[senderSeat] == null || profileAnchors[targetSeat] == null) return;

        // ۱. آماده‌سازی شیء پرتابی
        GameObject flyingItem = Instantiate(_dummyItemPrefab, throwableParent);
        flyingItem.SetActive(true);
        flyingItem.transform.SetAsLastSibling(); // تا روی همه کارت‌ها و UIها بیفتد

        Image img = flyingItem.GetComponent<Image>();
        img.sprite = itemSprite;
        img.SetNativeSize(); // اختیاری: اگر می‌خواهید نسبت تصویر دقیق حفظ شود

        RectTransform rt = flyingItem.GetComponent<RectTransform>();

        // ۲. استخراج مختصات جهانی (World Space) از انکرها
        Vector3 startWorldPos = profileAnchors[senderSeat].position;
        Vector3 endWorldPos = profileAnchors[targetSeat].position;

        // قرار دادن در مبدا
        rt.position = startWorldPos;
        rt.localScale = Vector3.zero; // با اسکیل صفر شروع می‌شود تا پاپ‌آپ شود

        // ۳. محاسبات مسیر منحنی (Bezier Curve)
        float currentArcHeight = GetResponsiveArcHeight();

        // ایجاد دو نقطه کنترل برای انحنای طبیعی‌تر به سمت بالا
        Vector3 controlPoint1 = startWorldPos + (Vector3.up * currentArcHeight) + ((endWorldPos - startWorldPos) * 0.25f);
        Vector3 controlPoint2 = endWorldPos + (Vector3.up * currentArcHeight) - ((endWorldPos - startWorldPos) * 0.25f);

        LTBezierPath bezierPath = new LTBezierPath(new Vector3[] { startWorldPos, controlPoint1, controlPoint2, endWorldPos });

        // ۴. اجرای زنجیره انیمیشن‌ها

        // صدا در لحظه پرتاب (می‌توانید با AudioManager خود جایگزین کنید)
        // HokmAudioManager.Instance?.PlayThrowSound();

        // پاپ‌آپ شدن اولیه
        LeanTween.scale(flyingItem, Vector3.one, 0.15f).setEaseOutBack();

        // حرکت روی منحنی بزیه
        LeanTween.move(flyingItem, bezierPath.pts, flightDuration).setEase(LeanTweenType.easeInOutQuad).setOnComplete(() =>
        {
            // رسیدن به هدف
            HitTarget(flyingItem, profileAnchors[targetSeat].gameObject, onHitCallback);
        });

        // چرخش در هوا (Tumble)
        float targetRotation = (startWorldPos.x < endWorldPos.x) ? -360f * tumbleRotations : 360f * tumbleRotations;
        LeanTween.rotateZ(flyingItem, targetRotation, flightDuration).setEase(LeanTweenType.linear);
    }

    /// <summary>
    /// منطق برخورد به پروفایل هدف
    /// </summary>
    private void HitTarget(GameObject flyingItem, GameObject targetProfile, Action onHitCallback)
    {
        // پخش صدای برخورد
        // HokmAudioManager.Instance?.PlayHitSound();

        // انیمیشن محو شدن و بزرگ شدن خود آیتم
        LeanTween.scale(flyingItem, Vector3.one * 1.5f, 0.2f).setEaseOutQuad();
        LeanTween.alpha(flyingItem.GetComponent<RectTransform>(), 0f, 0.2f).setEaseOutQuad().setOnComplete(() =>
        {
            Destroy(flyingItem);
            onHitCallback?.Invoke();
        });

        // افکت لرزش (Shake) روی پروفایل هدف
        ShakeProfile(targetProfile);
    }

    private void ShakeProfile(GameObject profile)
    {
        // یک شیک سبک و بهینه با LeanTween روی پروفایل
        Vector3 originalPos = profile.transform.localPosition;

        LeanTween.moveLocalX(profile, originalPos.x + 15f, 0.05f).setEaseInOutSine().setLoopPingPong(3).setOnComplete(() =>
        {
            profile.transform.localPosition = originalPos;
        });
    }

    #endregion
}