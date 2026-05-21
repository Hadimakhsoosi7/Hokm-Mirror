using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class AutoPanelAnimator : MonoBehaviour
{
    public enum AnimType
    {
        None,
        // --- Fades ---
        Fade,
        // --- Pops & Scales (Apple Style & Bouncy) ---
        Pop, PopBounce, ElasticPop, ZoomDrop, Squeeze,
        // --- Slides (Hard Move) ---
        SlideUp, SlideDown, SlideLeft, SlideRight,
        // --- Fade + Slides (Modern UI) ---
        FadeSlideUp, FadeSlideDown, FadeSlideLeft, FadeSlideRight,
        // --- Rotations & Flips ---
        FlipX, FlipY, SpinFade, SpinPop,
        // --- Physics-like ---
        DropBounce, SlideBounce
    }

    [Header("Animation Settings")]
    public AnimType animType = AnimType.Pop;
    public float duration = 0.35f;

    private CanvasGroup cg;
    private RectTransform rect;
    private Vector2 originalPos;
    private bool isInitialized = false;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (isInitialized) return;
        cg = GetComponent<CanvasGroup>();
        rect = GetComponent<RectTransform>();
        originalPos = rect.anchoredPosition;
        isInitialized = true;
    }

    private void OnEnable()
    {
        Initialize();
        LeanTween.cancel(gameObject);

        // ریست کردن تمام مقادیر برای جلوگیری از باگ باز و بسته شدن سریع
        rect.anchoredPosition = originalPos;
        transform.localScale = Vector3.one;
        transform.localRotation = Quaternion.identity;
        cg.alpha = 1f;

        float sw = Screen.width;
        float sh = Screen.height;

        switch (animType)
        {
            case AnimType.None:
                break;

            case AnimType.Fade:
                cg.alpha = 0f;
                LeanTween.alphaCanvas(cg, 1f, duration).setEase(LeanTweenType.easeOutQuad);
                break;

            case AnimType.Pop:
                transform.localScale = Vector3.one * 0.8f;
                cg.alpha = 0f;
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration).setEase(LeanTweenType.easeOutQuad);
                break;

            case AnimType.PopBounce:
                transform.localScale = Vector3.zero;
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutBounce);
                break;

            case AnimType.ElasticPop:
                transform.localScale = Vector3.zero;
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutElastic);
                break;

            case AnimType.ZoomDrop:
                transform.localScale = Vector3.one * 1.5f;
                cg.alpha = 0f;
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutExpo);
                LeanTween.alphaCanvas(cg, 1f, duration).setEase(LeanTweenType.easeOutQuad);
                break;

            case AnimType.Squeeze:
                transform.localScale = new Vector3(0.5f, 1.5f, 1f);
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutBack);
                break;

            case AnimType.SlideUp:
                rect.anchoredPosition = originalPos + new Vector2(0, -sh);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutExpo);
                break;

            case AnimType.SlideDown:
                rect.anchoredPosition = originalPos + new Vector2(0, sh);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutExpo);
                break;

            case AnimType.SlideLeft:
                rect.anchoredPosition = originalPos + new Vector2(sw, 0);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutExpo);
                break;

            case AnimType.SlideRight:
                rect.anchoredPosition = originalPos + new Vector2(-sw, 0);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutExpo);
                break;

            case AnimType.FadeSlideUp:
                rect.anchoredPosition = originalPos + new Vector2(0, -sh * 0.2f);
                cg.alpha = 0f;
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration);
                break;

            case AnimType.FadeSlideDown:
                rect.anchoredPosition = originalPos + new Vector2(0, sh * 0.2f);
                cg.alpha = 0f;
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration);
                break;

            case AnimType.FadeSlideLeft:
                rect.anchoredPosition = originalPos + new Vector2(sw * 0.2f, 0);
                cg.alpha = 0f;
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration);
                break;

            case AnimType.FadeSlideRight:
                rect.anchoredPosition = originalPos + new Vector2(-sw * 0.2f, 0);
                cg.alpha = 0f;
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration);
                break;

            case AnimType.FlipX:
                transform.localRotation = Quaternion.Euler(90f, 0, 0);
                cg.alpha = 0f;
                LeanTween.rotateX(gameObject, 0f, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration * 0.8f);
                break;

            case AnimType.FlipY:
                transform.localRotation = Quaternion.Euler(0, 90f, 0);
                cg.alpha = 0f;
                LeanTween.rotateY(gameObject, 0f, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alphaCanvas(cg, 1f, duration * 0.8f);
                break;

            case AnimType.SpinFade:
                transform.localRotation = Quaternion.Euler(0, 0, 180f);
                cg.alpha = 0f;
                LeanTween.rotateZ(gameObject, 0f, duration).setEase(LeanTweenType.easeOutExpo);
                LeanTween.alphaCanvas(cg, 1f, duration);
                break;

            case AnimType.SpinPop:
                transform.localRotation = Quaternion.Euler(0, 0, -90f);
                transform.localScale = Vector3.zero;
                LeanTween.rotateZ(gameObject, 0f, duration).setEase(LeanTweenType.easeOutBack);
                LeanTween.scale(gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutBack);
                break;

            case AnimType.DropBounce:
                rect.anchoredPosition = originalPos + new Vector2(0, sh);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBounce);
                break;

            case AnimType.SlideBounce:
                rect.anchoredPosition = originalPos + new Vector2(-sw, 0);
                LeanTween.move(rect, originalPos, duration).setEase(LeanTweenType.easeOutBounce);
                break;
        }
    }

    public void ClosePanel()
    {
        LeanTween.cancel(gameObject);
        float sw = Screen.width;
        float sh = Screen.height;
        float closeDur = duration * 0.8f; // بسته شدن معمولاً کمی سریع‌تر از باز شدنه

        switch (animType)
        {
            case AnimType.None:
                gameObject.SetActive(false);
                break;

            case AnimType.Fade:
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.Pop:
            case AnimType.Squeeze:
                LeanTween.scale(gameObject, Vector3.one * 0.8f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.PopBounce:
            case AnimType.ElasticPop:
                LeanTween.scale(gameObject, Vector3.zero, closeDur).setEase(LeanTweenType.easeInBack).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.ZoomDrop:
                LeanTween.scale(gameObject, Vector3.one * 1.5f, closeDur).setEase(LeanTweenType.easeInExpo);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SlideUp:
            case AnimType.DropBounce:
                LeanTween.move(rect, originalPos + new Vector2(0, -sh), closeDur).setEase(LeanTweenType.easeInExpo).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SlideDown:
                LeanTween.move(rect, originalPos + new Vector2(0, sh), closeDur).setEase(LeanTweenType.easeInExpo).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SlideLeft:
                LeanTween.move(rect, originalPos + new Vector2(sw, 0), closeDur).setEase(LeanTweenType.easeInExpo).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SlideRight:
            case AnimType.SlideBounce:
                LeanTween.move(rect, originalPos + new Vector2(-sw, 0), closeDur).setEase(LeanTweenType.easeInExpo).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FadeSlideUp:
                LeanTween.move(rect, originalPos + new Vector2(0, -sh * 0.2f), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FadeSlideDown:
                LeanTween.move(rect, originalPos + new Vector2(0, sh * 0.2f), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FadeSlideLeft:
                LeanTween.move(rect, originalPos + new Vector2(sw * 0.2f, 0), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FadeSlideRight:
                LeanTween.move(rect, originalPos + new Vector2(-sw * 0.2f, 0), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FlipX:
                LeanTween.rotateX(gameObject, 90f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.FlipY:
                LeanTween.rotateY(gameObject, 90f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SpinFade:
                LeanTween.rotateZ(gameObject, 180f, closeDur).setEase(LeanTweenType.easeInExpo);
                LeanTween.alphaCanvas(cg, 0f, closeDur).setOnComplete(() => gameObject.SetActive(false));
                break;

            case AnimType.SpinPop:
                LeanTween.rotateZ(gameObject, -90f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.scale(gameObject, Vector3.zero, closeDur).setEase(LeanTweenType.easeInBack).setOnComplete(() => gameObject.SetActive(false));
                break;
        }
    }
}