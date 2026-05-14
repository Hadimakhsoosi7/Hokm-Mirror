using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UMI;

public class MopsicusKeyboardAdjuster : MonoBehaviour
{
    [SerializeField] private MobileInputField chatMobileInput; // ---> اضافه شدن رفرنس اینپوت فیلد <---
    [SerializeField] private CanvasScaler canvasScaler;
    [SerializeField] private RectTransform footerPanel;
    [SerializeField] private RectTransform scrollView;

    [Header("Events")]
    [Tooltip("این اونت زمانی که کیبورد باز می‌شود اجرا می‌شود. متد پرش به پیام آخر را به این وصل کنید.")]
    public UnityEvent OnKeyboardOpened;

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
    }

    // ---> متد جدید برای بستن دستی کیبورد <---
    public void CloseKeyboard()
    {
        if (chatMobileInput != null && chatMobileInput.Visible)
        {
            chatMobileInput.SetFocus(false);
        }
    }
}