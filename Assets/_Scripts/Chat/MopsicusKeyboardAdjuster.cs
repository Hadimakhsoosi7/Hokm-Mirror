using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UMI;
using UnityEngine.SceneManagement;

public class MopsicusKeyboardAdjuster : MonoBehaviour
{
    [SerializeField] private MobileInputField chatMobileInput;
    [SerializeField] private CanvasScaler canvasScaler;
    [SerializeField] private RectTransform footerPanel;
    [SerializeField] private RectTransform scrollView;

    [Header("Keyboard Positioning")]
    [Tooltip("فاصله‌ی خالی بین پایین اینپوت و بالای کیبورد، بر حسب واحد کانواس.")]
    [Min(0f)]
    [SerializeField] private float keyboardClearance = 15f;

    [Header("Animation Settings")]
    [SerializeField] private Animator chatAnimator;
    [SerializeField] private string gameplaySceneName = "GameScene - Copy";

    [Header("UI Controls")]
    [SerializeField] private Button closeKeyboardButton;

    [Header("Events")]
    [Tooltip("این اونت زمانی که کیبورد باز می‌شود اجرا می‌شود.")]
    public UnityEvent OnKeyboardOpened;
    [Tooltip("این اونت زمانی که کیبورد بسته می‌شود اجرا می‌شود.")]
    public UnityEvent OnKeyboardClosed;

    private float initialFooterY;
    private float initialScrollBottom;
    private float currentKeyboardOffset;

    // رفرنس داخلی برای گرفتن ابعاد واقعی کانواس
    private RectTransform canvasRect;
    private RectTransform navigationFooter;
    private Canvas layoutCanvas;
    private float restBottom;
    private int visibleKeyboardPixels;

    public void AlignWithNavigationFooter(RectTransform navigation)
    {
        navigationFooter = navigation;
        layoutCanvas = footerPanel != null ? footerPanel.GetComponentInParent<Canvas>() : null;
        if (layoutCanvas == null) return;
        restBottom = ChatComposerLayout.Bounds((RectTransform)layoutCanvas.transform, footerPanel).min.y;
        if (chatMobileInput != null) chatMobileInput.TouchFocusScope = footerPanel;
    }

    private void LateUpdate()
    {
        if (navigationFooter != null && layoutCanvas != null)
            ChatComposerLayout.Place(footerPanel, scrollView, navigationFooter, layoutCanvas,
                ChatComposerLayout.KeyboardHeight(layoutCanvas, visibleKeyboardPixels), restBottom);
    }

    private void Awake()
    {
        // اضافه کردن Init که برای فعال شدن پکیج ضروری است
        MobileInput.Init();
    }

    private void Start()
    {
        if (canvasScaler != null)
        {
            canvasRect = canvasScaler.GetComponent<RectTransform>();
        }

        if (footerPanel != null)
            initialFooterY = footerPanel.anchoredPosition.y;

        if (scrollView != null)
            initialScrollBottom = scrollView.offsetMin.y;

        MobileInput.OnKeyboardAction += OnKeyboardStateChanged;

        if (closeKeyboardButton != null)
        {
            closeKeyboardButton.onClick.AddListener(CloseKeyboard);
        }
    }

    private void OnDestroy()
    {
        MobileInput.OnKeyboardAction -= OnKeyboardStateChanged;

        if (closeKeyboardButton != null)
        {
            closeKeyboardButton.onClick.RemoveListener(CloseKeyboard);
        }
    }

    private void OnKeyboardStateChanged(bool isVisible, int keyboardHeightPixels)
    {
        if (!isActiveAndEnabled) return;
        visibleKeyboardPixels = isVisible ? Mathf.Max(0, keyboardHeightPixels) : 0;
        if (navigationFooter != null && layoutCanvas != null)
        {
            LateUpdate();
            if (isVisible) OnKeyboardOpened?.Invoke(); else OnKeyboardClosed?.Invoke();
            HandleChatAnimations(isVisible);
            return;
        }
        if (canvasRect == null) return;

        float finalHeight = 0f;

        if (isVisible && keyboardHeightPixels > 0)
        {
            // فرمول استاندارد UMI که بدون توجه به مقدار Match در کانواس (0.5 یا 1) دقیق کار می‌کند
            float ratio = (float)Screen.height / canvasRect.sizeDelta.y / MobileInput.GetScreenScale();
            finalHeight = keyboardHeightPixels / ratio;

#if UNITY_IOS
            // اصلاح مقیاس مخصوص دستگاه‌های iOS
            float scale = MobileInput.GetScreenScale();
            if (scale >= 3f) {
                finalHeight *= 2.8f / scale;
            }
#endif

            // اگر اینپوت از قبل از پایین کانواس فاصله دارد، همان فاصله بخشی از
            // ارتفاع موردنیاز را پوشش می‌دهد و نباید دوباره کل ارتفاع کیبورد را بالا برویم.
            finalHeight = CalculateRequiredOffset(finalHeight);
        }

        currentKeyboardOffset = finalHeight;

        if (footerPanel != null)
            footerPanel.anchoredPosition = new Vector2(footerPanel.anchoredPosition.x, initialFooterY + finalHeight);

        if (scrollView != null)
            scrollView.offsetMin = new Vector2(scrollView.offsetMin.x, initialScrollBottom + finalHeight);

        if (isVisible)
        {
            OnKeyboardOpened?.Invoke();
        }
        else
        {
            OnKeyboardClosed?.Invoke();
        }

        HandleChatAnimations(isVisible);
    }

    private float CalculateRequiredOffset(float keyboardHeight)
    {
        if (chatMobileInput == null || chatMobileInput.InputField == null)
            return keyboardHeight;

        RectTransform inputRect = chatMobileInput.InputField.transform as RectTransform;
        if (inputRect == null)
            return keyboardHeight;

        Bounds inputBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, inputRect);

        // رویداد UMI ممکن است هنگام باز شدن کیبورد چند بار ارسال شود. با کم‌کردن
        // offset فعلی، فاصله را همیشه نسبت به جای اصلی پنل محاسبه می‌کنیم.
        float inputBottomAtRest = inputBounds.min.y - canvasRect.rect.yMin - currentKeyboardOffset;
        float requiredOffset = keyboardHeight + keyboardClearance - inputBottomAtRest;

        return Mathf.Max(0f, requiredOffset);
    }

    private void HandleChatAnimations(bool isKeyboardVisible)
    {
        if (chatAnimator != null && SceneManager.GetActiveScene().name == gameplaySceneName)
        {
            chatAnimator.SetBool("IsKeyboardOpen", isKeyboardVisible);
        }
    }

    public void CloseKeyboard()
    {
        if (chatMobileInput != null)
        {
            chatMobileInput.SetFocus(false);
        }
    }
}
