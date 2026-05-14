using UnityEngine;
using UnityEngine.UI;
using AZKit.MobileKeyboardRaiser;

public class ChatKeyboardAdjuster : MonoBehaviour
{
    [SerializeField] private KeyboardHeightDetector keyboardHeightDetector;
    [SerializeField] private CanvasScaler canvasScaler;
    [SerializeField] private RectTransform footerPanel;
    [SerializeField] private RectTransform scrollView;

    private float initialFooterY;
    private float initialScrollBottom;

    private void Start()
    {
        if (footerPanel != null)
            initialFooterY = footerPanel.anchoredPosition.y;

        if (scrollView != null)
            initialScrollBottom = scrollView.offsetMin.y;
    }

    private void OnEnable()
    {
        if (keyboardHeightDetector != null)
        {
            keyboardHeightDetector.OnKeyboardHeightChanged += OnKeyboardHeightChanged;
        }
    }

    private void OnDisable()
    {
        if (keyboardHeightDetector != null)
        {
            keyboardHeightDetector.OnKeyboardHeightChanged -= OnKeyboardHeightChanged;
        }
    }

    private void OnKeyboardHeightChanged(float heightRatio)
    {
        if (canvasScaler == null) return;

        float keyboardHeight = 0f;

        if (canvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            keyboardHeight = heightRatio * canvasScaler.referenceResolution.y;
        }
        else
        {
            keyboardHeight = (heightRatio * Screen.height) / canvasScaler.scaleFactor;
        }

        if (footerPanel != null)
        {
            footerPanel.anchoredPosition = new Vector2(footerPanel.anchoredPosition.x, initialFooterY + keyboardHeight);
        }

        if (scrollView != null)
        {
            scrollView.offsetMin = new Vector2(scrollView.offsetMin.x, initialScrollBottom + keyboardHeight);
        }
    }
}