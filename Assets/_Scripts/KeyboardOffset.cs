using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using UMI;

public class UltimateKeyboardOffset : MonoBehaviour
{
    [Header("UI References")]
    public MobileInputField targetInputField;
    public RectTransform panelToMove;
    public CanvasScaler canvasScaler;

    [Header("Settings")]
    public float extraPadding = 15f;
    public float moveSpeed = 12f;

    [Tooltip("اگر سیستم‌عامل نتوانست ارتفاع کیبورد را بدهد، از این درصد به عنوان پشتیبان استفاده می‌شود.")]
    [Range(0.2f, 0.5f)]
    public float fallbackPercentage = 0.3f;

    private Vector2 _originalPosition;
    private Vector2 _targetPosition;
    private bool _isUp = false;

    void Start()
    {
        if (panelToMove == null) panelToMove = GetComponent<RectTransform>();
        if (canvasScaler == null) canvasScaler = GetComponentInParent<CanvasScaler>();

        _originalPosition = panelToMove.anchoredPosition;
        _targetPosition = _originalPosition;

        if (targetInputField != null)
        {
            // استفاده از رویداد کاملاً مطمئن و تست شده‌ی فوکوس
            targetInputField.OnFocusChanged += HandleFocusChanged;
            targetInputField.InputField.onEndEdit.AddListener(delegate { MoveDown(); });
        }
    }

    private void HandleFocusChanged(bool isFocused)
    {
        if (isFocused)
        {
            _isUp = true;
            // کیبورد نیتیو چند میلی‌ثانیه زمان می‌برد تا باز شود، پس کمی صبر می‌کنیم
            StartCoroutine(CalculateExactHeightRoutine());
        }
        else
        {
            MoveDown();
        }
    }

    private IEnumerator CalculateExactHeightRoutine()
    {
        // منتظر می‌مانیم تا انیمیشن باز شدن کیبورد سیستم‌عامل کامل شود
        yield return new WaitForSeconds(0.25f);

        float keyboardHeightPixels = 0f;

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        // تلاش برای گرفتن ارتفاع دقیق فیزیکی کیبورد باز شده
        if (TouchScreenKeyboard.visible)
        {
            keyboardHeightPixels = TouchScreenKeyboard.area.height;
        }
#endif

        // اگر پلاگین جلوی خواندن ارتفاع را گرفته بود، از درصد پشتیبان استفاده کن
        if (keyboardHeightPixels <= 0)
        {
            keyboardHeightPixels = Screen.height * fallbackPercentage;
        }

        float finalHeight = 0f;

        // تبدیل مقیاس هوشمند (مشابه کد Mopsicus)
        if (canvasScaler != null && canvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            float ratio = keyboardHeightPixels / Screen.height;
            finalHeight = ratio * canvasScaler.referenceResolution.y;
        }
        else if (canvasScaler != null && canvasScaler.scaleFactor > 0)
        {
            finalHeight = keyboardHeightPixels / canvasScaler.scaleFactor;
        }
        else
        {
            finalHeight = keyboardHeightPixels;
        }

        _targetPosition = new Vector2(_originalPosition.x, _originalPosition.y + finalHeight + extraPadding);
    }

    public void MoveDown()
    {
        _isUp = false;
        _targetPosition = _originalPosition;

        if (targetInputField != null && targetInputField.Visible)
        {
            targetInputField.SetFocus(false);
        }
    }

    void Update()
    {
        // حرکت نرم
        panelToMove.anchoredPosition = Vector2.Lerp(panelToMove.anchoredPosition, _targetPosition, Time.deltaTime * moveSpeed);

        // بستن با کلیک بیرون از کادر
#if !UNITY_EDITOR
        if (_isUp && Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                Camera cam = null;
                Canvas canvas = targetInputField.InputField.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
                }

                if (!RectTransformUtility.RectangleContainsScreenPoint(targetInputField.InputField.textComponent.rectTransform, touch.position, cam))
                {
                    MoveDown(); 
                }
            }
        }
#endif
    }

    void OnDestroy()
    {
        if (targetInputField != null)
        {
            targetInputField.OnFocusChanged -= HandleFocusChanged;
            targetInputField.InputField.onEndEdit.RemoveAllListeners();
        }
    }
}