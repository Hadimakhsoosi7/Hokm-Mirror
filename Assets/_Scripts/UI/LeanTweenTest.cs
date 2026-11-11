using UnityEngine;
using UnityEngine.UI;

public class TrumpAnimatorController : MonoBehaviour
{
    public enum TrumpAnimationStyle
    {
        CardFlip3D,
        LuxuriousPop,
        SnapIntoPlace,
        SmoothSlide,      // ارتقا یافت: مکث تا 0.3 و حرکت اسموت تا ثانیه 1
        TornadoSpin
    }

    [Header("Select Your Style!")]
    public TrumpAnimationStyle currentStyle = TrumpAnimationStyle.CardFlip3D;

    [Header("UI References")]
    public Image trumpImage;
    public RectTransform targetUI;
    public RectTransform startPoint;

    [Header("Animation Settings")]
    public float animationDuration = 1.0f; // کل زمان انیمیشن (روی 1 ثانیه ست شود)
    public float startScaleMultiplier = 2.5f;

    [Header("Test Settings (Optional)")]
    public Button testButton;
    public Sprite testTrumpSprite;

    private Vector3 endPosition;
    private Vector3 endScale;
    private bool isInitialized = false;

    private void Start()
    {
        InitializeIfNeeded();

        if (testButton != null)
        {
            testButton.onClick.AddListener(TestAnimationDirectly);
        }
    }

    private void InitializeIfNeeded()
    {
        if (!isInitialized && targetUI != null)
        {
            endPosition = targetUI.position;
            endScale = targetUI.localScale;
            targetUI.gameObject.SetActive(false);
            isInitialized = true;
        }
    }

    [ContextMenu("Play Test Animation")]
    public void TestAnimationDirectly()
    {
        if (testTrumpSprite == null && trumpImage.sprite == null)
        {
            GameLog.LogWarning("[TrumpAnimator] لطفا یک عکس خال برای تست در فیلد Test Trump Sprite قرار دهید!");
            return;
        }

        Sprite spriteToPlay = testTrumpSprite != null ? testTrumpSprite : trumpImage.sprite;
        PlayTrumpAnimation(spriteToPlay);
    }

    public void PlayTrumpAnimation(Sprite trumpSprite)
    {
        InitializeIfNeeded();

        if (targetUI == null || startPoint == null || trumpImage == null)
        {
            Debug.LogError("[TrumpAnimator] رفرنس‌ها ست نشده‌اند!");
            return;
        }

        // ۱. ریست کردن انیمیشن‌ها و چرخش‌های قبلی
        LeanTween.cancel(targetUI.gameObject);
        targetUI.localRotation = Quaternion.identity;

        // ۲. ست کردن عکس و روشن کردن آبجکت
        trumpImage.sprite = trumpSprite;
        targetUI.gameObject.SetActive(true);

        Vector3 startPos = startPoint.position;

        switch (currentStyle)
        {
            case TrumpAnimationStyle.CardFlip3D:
                targetUI.position = startPos;
                targetUI.localScale = endScale * startScaleMultiplier;
                targetUI.localRotation = Quaternion.Euler(0, 90f, 0);

                LeanTween.move(targetUI.gameObject, endPosition, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.scale(targetUI, endScale, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.rotateAroundLocal(targetUI.gameObject, Vector3.up, 450f, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                break;

            case TrumpAnimationStyle.LuxuriousPop:
                targetUI.position = startPos;
                targetUI.localScale = Vector3.zero;

                LeanTween.scale(targetUI, endScale * startScaleMultiplier, 0.3f).setEase(LeanTweenType.easeOutBack);
                LeanTween.move(targetUI.gameObject, endPosition, 0.4f).setDelay(0.5f).setEase(LeanTweenType.easeInOutQuint);
                LeanTween.scale(targetUI, endScale, 0.4f).setDelay(0.5f).setEase(LeanTweenType.easeInOutQuint);
                break;

            case TrumpAnimationStyle.SnapIntoPlace:
                targetUI.position = startPos;
                targetUI.localScale = endScale * startScaleMultiplier;

                float snapDuration = animationDuration * 0.7f;
                LeanTween.move(targetUI.gameObject, endPosition, snapDuration).setEase(LeanTweenType.easeOutBack);
                LeanTween.scale(targetUI, endScale, snapDuration).setEase(LeanTweenType.easeOutBack);
                break;

            case TrumpAnimationStyle.SmoothSlide:
                // این بخش دقیقاً طبق خواسته شما فرمول‌نویسی شد:

                // در فریم اول سریعاً به نقطه مبدا می‌رود و بزرگ می‌شود
                targetUI.position = startPos;
                targetUI.localScale = endScale * startScaleMultiplier;

                // زمان حرکت خالص (1 ثانیه کل منهای 0.3 ثانیه مکث = 0.7 ثانیه حرکت اسموت)
                float pureMoveDuration = Mathf.Max(0.1f, animationDuration - 0.3f);

                // افکت حرکت: 0.3 ثانیه قفل و مکث می‌کند، سپس اسموت حرکت می‌کند
                LeanTween.move(targetUI.gameObject, endPosition, pureMoveDuration)
                    .setDelay(0.3f)
                    .setEase(LeanTweenType.easeOutQuint);

                // افکت تغییر سایز: همزمان با حرکت بعد از 0.3 ثانیه مکث کوچک می‌شود
                LeanTween.scale(targetUI, endScale, pureMoveDuration)
                    .setDelay(0.3f)
                    .setEase(LeanTweenType.easeOutQuint);
                break;

            case TrumpAnimationStyle.TornadoSpin:
                targetUI.position = startPos;
                targetUI.localScale = endScale * startScaleMultiplier;
                targetUI.localRotation = Quaternion.Euler(0, 0, -720f);

                LeanTween.move(targetUI.gameObject, endPosition, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.scale(targetUI, endScale, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.rotateAroundLocal(targetUI.gameObject, Vector3.forward, 720f, animationDuration).setEase(LeanTweenType.easeInOutCubic);
                break;
        }
    }
}