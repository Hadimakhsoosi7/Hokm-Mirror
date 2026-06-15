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

    // NEW: اضافه کردن رفرنس دکمه برای بستن کیبورد
    [Header("UI Controls")]
    [SerializeField] private Button closeKeyboardButton;

    [Header("Events")]
    [Tooltip("این اونت زمانی که کیبورد باز می‌شود اجرا می‌شود.")]
    public UnityEvent OnKeyboardOpened;
    [Tooltip("این اونت زمانی که کیبورد بسته می‌شود اجرا می‌شود.")]
    public UnityEvent OnKeyboardClosed;

    private float initialFooterY;
    private float initialScrollBottom;

    private void Start()
    {
        if (footerPanel != null)
            initialFooterY = footerPanel.anchoredPosition.y;

        if (scrollView != null)
            initialScrollBottom = scrollView.offsetMin.y;

        MobileInput.OnKeyboardAction += OnKeyboardStateChanged;

        // NEW: بایند کردن دکمه به متد بستن کیبورد
        if (closeKeyboardButton != null)
        {
            closeKeyboardButton.onClick.AddListener(CloseKeyboard);
        }
    }

    private void OnDestroy()
    {
        MobileInput.OnKeyboardAction -= OnKeyboardStateChanged;

        // NEW: حذف لیسنر برای جلوگیری از مموری لیک
        if (closeKeyboardButton != null)
        {
            closeKeyboardButton.onClick.RemoveListener(CloseKeyboard);
        }
    }

    private void OnKeyboardStateChanged(bool isVisible, int keyboardHeightPixels)
    {
        if (canvasScaler == null) return;

        float finalHeight = 0f;

        if (isVisible && keyboardHeightPixels > 0)
        {
            if (canvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                float ratio = (float)keyboardHeightPixels / Screen.height;
                finalHeight = ratio * canvasScaler.referenceResolution.y;
            }
            else
            {
                finalHeight = keyboardHeightPixels / canvasScaler.scaleFactor;
            }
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

        // OPTIONAL: اگر دکمه شما یک پنل نامرئی (Overlay) روی کل صفحه است، 
        // می‌تونید اینجا فعال/غیرفعالش کنید تا فقط وقتی کیبورد بازه قابل کلیک باشه:
        // if (closeKeyboardButton != null) closeKeyboardButton.gameObject.SetActive(isVisible);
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
            // این خط باعث میشه کیبورد بسته بشه و به صورت خودکار 
            // ایونت OnKeyboardStateChanged با isVisible = false فراخوانی بشه
            chatMobileInput.SetFocus(false);
        }
    }
}