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
    [Tooltip("انیماتور پنل چت را اینجا قرار دهید")]
    [SerializeField] private Animator chatAnimator; 
    [Tooltip("اسم دقیق سین گیم‌پلی را اینجا بنویسید (مثلاً Gameplay)")]
    [SerializeField] private string gameplaySceneName = "GameScene - Copy"; 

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
    }

    private void OnDestroy()
    {
        MobileInput.OnKeyboardAction -= OnKeyboardStateChanged;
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