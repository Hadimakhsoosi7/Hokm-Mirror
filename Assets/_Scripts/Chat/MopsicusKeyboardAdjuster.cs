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

    // رفرنس داخلی برای گرفتن ابعاد واقعی کانواس
    private RectTransform canvasRect;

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
        }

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