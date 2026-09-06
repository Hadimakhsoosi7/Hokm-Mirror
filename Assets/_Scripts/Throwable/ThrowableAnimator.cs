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
    /// توجه: ورودی سوم از Sprite به GameObject تغییر کرد
    /// </summary>
    public void PlayThrowAnimation(int senderSeat, int targetSeat, GameObject itemPrefab, AudioClip hitSound, Action onHitCallback = null)
    {
        if (senderSeat < 0 || senderSeat >= profileAnchors.Length || targetSeat < 0 || targetSeat >= profileAnchors.Length) return;
        if (profileAnchors[senderSeat] == null || profileAnchors[targetSeat] == null || itemPrefab == null) return;

        // ۱. ساخت خود پریفب (به جای دامّی)
        GameObject flyingItem = Instantiate(itemPrefab, throwableParent);
        flyingItem.SetActive(true);
        flyingItem.transform.SetAsLastSibling();

        RectTransform rt = flyingItem.GetComponent<RectTransform>();
        if (rt == null) rt = flyingItem.AddComponent<RectTransform>(); 

        // ۲. استخراج مختصات جهانی (World Space) از انکرها
        Vector3 startWorldPos = profileAnchors[senderSeat].position;
        Vector3 endWorldPos = profileAnchors[targetSeat].position;

        rt.position = startWorldPos;
        rt.localScale = Vector3.zero;

        // ۳. محاسبات مسیر منحنی (Bezier Curve)
        float currentArcHeight = GetResponsiveArcHeight();
        Vector3 controlPoint1 = startWorldPos + (Vector3.up * currentArcHeight) + ((endWorldPos - startWorldPos) * 0.25f);
        Vector3 controlPoint2 = endWorldPos + (Vector3.up * currentArcHeight) - ((endWorldPos - startWorldPos) * 0.25f);

        LTBezierPath bezierPath = new LTBezierPath(new Vector3[] { startWorldPos, controlPoint1, controlPoint2, endWorldPos });

        // ۴. اجرای زنجیره انیمیشن‌ها
        LeanTween.scale(flyingItem, Vector3.one, 0.15f).setEaseOutBack();

        LeanTween.move(flyingItem, bezierPath.pts, flightDuration).setEase(LeanTweenType.easeInOutQuad).setOnComplete(() =>
        {
            HitTarget(flyingItem, profileAnchors[targetSeat].gameObject, hitSound, onHitCallback);
        });

        // چرخش در هوا (Tumble)
        float targetRotation = (startWorldPos.x < endWorldPos.x) ? -360f * tumbleRotations : 360f * tumbleRotations;
        // آیدی این انیمیشن رو ذخیره می‌کنیم تا وقتی به هدف رسید، چرخش رو متوقف کنیم
        LeanTween.rotateZ(flyingItem, targetRotation, flightDuration).setEase(LeanTweenType.linear).setIgnoreTimeScale(true);
    }

    /// <summary>
    /// منطق برخورد به پروفایل هدف و پخش انیمیشن نهایی
    /// </summary>
    private void HitTarget(GameObject flyingItem, GameObject targetProfile, AudioClip hitSound, Action onHitCallback)
    {
        if (hitSound != null && HokmAudioManager.Instance != null)
        {
            HokmAudioManager.Instance.PlayCustomSound(hitSound);
        }
        // 1. متوقف کردن چرخش آیتم و صاف کردن زاویه آن (تا انیمیشن کج پخش نشه)
        LeanTween.cancel(flyingItem);
        flyingItem.transform.localRotation = Quaternion.identity;

        // 2. پخش انیمیشنِ روی پریفب
        float waitTime = 1.0f;
        Animator anim = flyingItem.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            // انیماتور شما باید یک پارامتر از نوع Trigger به اسم Hit داشته باشد
            anim.SetTrigger("Hit");

            // اجازه بده انیمیشن برخورد تا انتها پخش شود و بعد محوشدن شروع شود.
            if (anim.runtimeAnimatorController != null)
            {
                foreach (AnimationClip clip in anim.runtimeAnimatorController.animationClips)
                {
                    if (clip != null)
                    {
                        waitTime = Mathf.Max(waitTime, clip.length);
                    }
                }
            }
        }

        // 3. افکت لرزش روی پروفایل هدف
        ShakeProfile(targetProfile);

        // 4. صبر کردن روی فریم آخر انیمیشن و سپس محو شدن
        LeanTween.delayedCall(waitTime, () =>
        {
            if (flyingItem != null)
            {
                // از CanvasGroup استفاده می‌کنیم تا کل محتویات پریفب به نرمی محو بشن
                CanvasGroup cg = flyingItem.GetComponent<CanvasGroup>();
                if (cg == null) cg = flyingItem.AddComponent<CanvasGroup>();

                // در عرض 0.3 ثانیه نامرئی میشه و بعد Destroy میشه
                LeanTween.alphaCanvas(cg, 0f, 0.3f).setEaseOutQuad().setOnComplete(() =>
                {
                    Destroy(flyingItem);
                    onHitCallback?.Invoke();
                });
            }
        });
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
