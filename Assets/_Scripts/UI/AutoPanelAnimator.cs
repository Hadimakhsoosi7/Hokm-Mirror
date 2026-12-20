using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class AutoPanelAnimator : MonoBehaviour
{
    // Explicit popup call sites only: footer pages and embedded tabs never opt in.
    public static void OpenPopup(GameObject popup, bool suspendInputs = false)
    {
        if (popup == null) return;
        var animator = popup.GetComponent<AutoPanelAnimator>();
        if (animator == null) animator = popup.AddComponent<AutoPanelAnimator>();
        if (suspendInputs)
        {
            animator.suspendMobileInputs = true;
            // Instantiated popups may already have run OnEnable.
            if (animator.isActiveAndEnabled) animator.SuspendInputs();
        }
        if (!animator.playSounds || UIAudioManager.IsComposerUI(popup.transform)) UIAudioManager.SuppressAutomaticFeedback();
        if (!popup.activeSelf) popup.SetActive(true);
        else if (animator.isClosing) animator.OnEnable();
        BringPopupToFront(popup.transform);
    }

    private static void BringPopupToFront(Transform popup)
    {
        var canvas = popup.GetComponentInParent<Canvas>(true);
        if (canvas == null) { popup.SetAsLastSibling(); return; }
        // A popup under Panels must also raise that container above a sibling
        // modal attached directly to Canvas (e.g. DorehamiMenuUI).
        var root = canvas.rootCanvas.transform;
        for (var current = popup; current != null && current != root; current = current.parent)
            current.SetAsLastSibling();
    }

    public static void ClosePopup(GameObject popup)
    {
        if (popup == null || !popup.activeSelf) return;
        var animator = popup.GetComponent<AutoPanelAnimator>();
        if (animator != null) animator.ClosePanel();
        else popup.SetActive(false);
    }
    public enum AnimType
    {
        None,
        Fade,
        Pop, PopBounce, ElasticPop, ZoomDrop, Squeeze,
        SlideUp, SlideDown, SlideLeft, SlideRight,
        FadeSlideUp, FadeSlideDown, FadeSlideLeft, FadeSlideRight,
        FlipX, FlipY, SpinFade, SpinPop,
        DropBounce, SlideBounce
    }

    [Header("Animation Settings")]
    public AnimType animType = AnimType.Pop;
    public float duration = 0.35f;

    [Header("UI References")]
    public Button closeButton;

    [Header("Audio Settings")]
    public bool playSounds = true;
    public string openSoundName = "PanelOpen";
    public string closeSoundName = "PanelClose";

    [Header("Modal Input")]
    public bool suspendMobileInputs;
    private bool inputScope;
    private static int inputScopes;
    private static int inputTab;
    private static readonly System.Collections.Generic.List<UMI.MobileInputField> hiddenInputs =
        new System.Collections.Generic.List<UMI.MobileInputField>();

    private void SuspendInputs()
    {
        if (!suspendMobileInputs || inputScope) return;
        inputScope = true;
        BeginInputSuspension();
    }

    internal static void BeginInputSuspension()
    {
        if (inputScopes++ != 0) return;
        UMI.MobileInputField.NativeViewsSuspended = true;
        hiddenInputs.Clear();
        inputTab = FooterMenu.Instance != null ? FooterMenu.Instance.CurrentTab : -1;
        foreach (var composer in FindObjectsByType<ChatComposerView>(FindObjectsSortMode.None))
            composer.CloseKeyboard();
        foreach (var input in FindObjectsByType<UMI.MobileInputField>(FindObjectsSortMode.None))
        {
            if (input.Visible) hiddenInputs.Add(input);
            input.SetFocus(false);
            input.SetVisible(false);
        }
    }

    private void OnDisable()
    {
        LeanTween.cancel(gameObject);
        isClosing = false;
        PlayerEngagementAnalytics.Popup(gameObject, false);
        if (!inputScope) return;
        inputScope = false;
        EndInputSuspension();
    }

    internal static void EndInputSuspension()
    {
        if (--inputScopes != 0) return;
        UMI.MobileInputField.NativeViewsSuspended = false;
        foreach (var input in hiddenInputs)
            if (input != null && input.isActiveAndEnabled &&
                (inputTab < 0 || FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab == inputTab))
                input.SetVisible(true);
        hiddenInputs.Clear();
    }

    private CanvasGroup cg;
    private RectTransform rect;
    private Vector2 originalPos;
    private bool isInitialized = false;
    private bool isClosing;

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

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePanel);
            closeButton.onClick.AddListener(ClosePanel);
        }

        isInitialized = true;
    }

    private void OnEnable()
    {
        isClosing = false;
        SuspendInputs();
        PlayerEngagementAnalytics.Popup(gameObject, true);
        Initialize();
        LeanTween.cancel(gameObject);

        cg.interactable = true;
        cg.blocksRaycasts = true;

        rect.anchoredPosition = originalPos;
        transform.localScale = Vector3.one;
        transform.localRotation = Quaternion.identity;
        cg.alpha = 1f;

        if (!playSounds || UIAudioManager.IsComposerUI(transform)) UIAudioManager.SuppressAutomaticFeedback();
        if (playSounds && !UIAudioManager.IsComposerUI(transform) && UIAudioManager.Instance != null && !string.IsNullOrEmpty(openSoundName))
        {
            UIAudioManager.Instance.PlaySound(openSoundName);
        }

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
        if (!gameObject.activeInHierarchy)
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
            return;
        }
        if (isClosing) return;
        Initialize();
        isClosing = true;
        if (!playSounds || UIAudioManager.IsComposerUI(transform)) UIAudioManager.SuppressAutomaticFeedback();
        if (playSounds && !UIAudioManager.IsComposerUI(transform) && UIAudioManager.Instance != null && !string.IsNullOrEmpty(closeSoundName))
        {
            UIAudioManager.Instance.PlaySound(closeSoundName);
        }

        cg.interactable = false;
        cg.blocksRaycasts = false;

        LeanTween.cancel(gameObject);
        float sw = Screen.width;
        float sh = Screen.height;
        float closeDur = duration * 0.8f;

        switch (animType)
        {
            case AnimType.None:
                gameObject.SetActive(false);
                return;

            case AnimType.Fade:
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.Pop:
            case AnimType.PopBounce:
            case AnimType.ElasticPop:
            case AnimType.Squeeze:
            case AnimType.SpinPop:
                LeanTween.scale(gameObject, Vector3.zero, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.ZoomDrop:
                LeanTween.scale(gameObject, Vector3.one * 1.5f, closeDur).setEase(LeanTweenType.easeInExpo);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.SlideUp:
            case AnimType.DropBounce:
                LeanTween.move(rect, originalPos + new Vector2(0, -sh), closeDur).setEase(LeanTweenType.easeInExpo);
                break;

            case AnimType.SlideDown:
                LeanTween.move(rect, originalPos + new Vector2(0, sh), closeDur).setEase(LeanTweenType.easeInExpo);
                break;

            case AnimType.SlideLeft:
                LeanTween.move(rect, originalPos + new Vector2(sw, 0), closeDur).setEase(LeanTweenType.easeInExpo);
                break;

            case AnimType.SlideRight:
            case AnimType.SlideBounce:
                LeanTween.move(rect, originalPos + new Vector2(-sw, 0), closeDur).setEase(LeanTweenType.easeInExpo);
                break;

            case AnimType.FadeSlideUp:
                LeanTween.move(rect, originalPos + new Vector2(0, -sh * 0.2f), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.FadeSlideDown:
                LeanTween.move(rect, originalPos + new Vector2(0, sh * 0.2f), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.FadeSlideLeft:
                LeanTween.move(rect, originalPos + new Vector2(sw * 0.2f, 0), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.FadeSlideRight:
                LeanTween.move(rect, originalPos + new Vector2(-sw * 0.2f, 0), closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.FlipX:
                LeanTween.rotateX(gameObject, 90f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.FlipY:
                LeanTween.rotateY(gameObject, 90f, closeDur).setEase(LeanTweenType.easeInBack);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;

            case AnimType.SpinFade:
                LeanTween.rotateZ(gameObject, 180f, closeDur).setEase(LeanTweenType.easeInExpo);
                LeanTween.alphaCanvas(cg, 0f, closeDur);
                break;
        }

        LeanTween.delayedCall(gameObject, closeDur, () =>
        {
            gameObject.SetActive(false);
        });
    }
}
