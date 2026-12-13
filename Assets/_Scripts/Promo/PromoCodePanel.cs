using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using UMI;
using UnityEngine.EventSystems;

public class PromoCodePanel : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TMP_InputField codeInputField;
    [SerializeField] private Button submitButton;
    [SerializeField] private TextMeshProUGUI statusText; // برای نمایش پیام موفقیت یا خطا
    [SerializeField] private TMP_Text invalidGiftCodeText;

    private Coroutine invalidTextRoutine;

    private ScrollRect storeScrollRect;
    private RectTransform storeViewport;
    private Vector2 originalViewportOffsetMin;
    private bool keyboardInsetApplied;
    private bool giftCodeFocused;
    private int screenHeightBeforeKeyboard;
    private MobileInputField mobileCodeInput;
    private bool? nativeVisible;
    private RectTransform canvasRect;

    private void Awake()
    {
        if (codeInputField == null) return;

        mobileCodeInput = codeInputField.GetComponent<MobileInputField>();
        Canvas canvas = codeInputField.GetComponentInParent<Canvas>();
        if (canvas != null)
            canvasRect = canvas.rootCanvas.GetComponent<RectTransform>();

        storeScrollRect = codeInputField.GetComponentInParent<ScrollRect>();
        if (storeScrollRect != null)
        {
            storeViewport = storeScrollRect.viewport;
            if (storeViewport != null)
                originalViewportOffsetMin = storeViewport.offsetMin;
        }
    }

    private void OnEnable()
    {
        screenHeightBeforeKeyboard = Screen.height;
        MobileInput.Init();
        nativeVisible = null;
        SyncNativeVisibility();
        MobileInput.OnKeyboardAction += OnKeyboardAction;
        if (mobileCodeInput != null)
            mobileCodeInput.OnFocusChanged += OnGiftCodeFocusChanged;

        // هر بار که کاربر وارد تب فروشگاه می‌شود، فیلدها را ریست می‌کنیم
        codeInputField.text = "";
        if (mobileCodeInput != null) mobileCodeInput.Text = "";
        if (statusText != null) statusText.text = "";
        HideInvalidText();

        submitButton.onClick.AddListener(OnSubmitClicked);
    }

    private void LateUpdate() => SyncNativeVisibility();

    private void SyncNativeVisibility()
    {
        if (mobileCodeInput == null || !mobileCodeInput.isActiveAndEnabled)
        {
            nativeVisible = null;
            return;
        }
        bool visible = !MobileInputField.NativeViewsSuspended &&
            (FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab == 0);
        if (nativeVisible == visible && mobileCodeInput.Visible == visible) return;
        nativeVisible = visible;
        if (!visible) mobileCodeInput.SetFocus(false);
        mobileCodeInput.SetVisible(visible);
    }

    private void OnDisable()
    {
        MobileInput.OnKeyboardAction -= OnKeyboardAction;
        if (mobileCodeInput != null)
        {
            mobileCodeInput.OnFocusChanged -= OnGiftCodeFocusChanged;
            mobileCodeInput.SetFocus(false);
        }
        giftCodeFocused = false;
        submitButton.onClick.RemoveListener(OnSubmitClicked);
        HideInvalidText();
        RestoreStoreViewport();
    }

    private void OnGiftCodeFocusChanged(bool isFocused)
    {
        giftCodeFocused = isFocused;
        if (!isFocused)
            RestoreStoreViewport();
    }

    private void OnKeyboardAction(bool isVisible, int keyboardHeightPixels)
    {
        if (!isVisible)
        {
            RestoreStoreViewport();
            return;
        }

        bool inputSelected = EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == codeInputField.gameObject;
        if ((!giftCodeFocused && !inputSelected) || storeViewport == null || storeScrollRect == null || canvasRect == null)
            return;

        float inset = 0f;
        if (Screen.height >= screenHeightBeforeKeyboard * 0.9f && keyboardHeightPixels > 0)
        {
            float ratio = (float)Screen.height / canvasRect.rect.height / MobileInput.GetScreenScale();
            inset = keyboardHeightPixels / Mathf.Max(ratio, 0.01f) + 20f;
        }
        Vector2 targetOffset = originalViewportOffsetMin + Vector2.up * inset;

        if (!keyboardInsetApplied || Mathf.Abs(storeViewport.offsetMin.y - targetOffset.y) > 1f)
        {
            storeViewport.offsetMin = targetOffset;
            keyboardInsetApplied = true;
            storeScrollRect.StopMovement();
            Canvas.ForceUpdateCanvases();
            storeScrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private void RestoreStoreViewport()
    {
        if (!keyboardInsetApplied || storeViewport == null) return;
        storeViewport.offsetMin = originalViewportOffsetMin;
        keyboardInsetApplied = false;
    }

    private void OnSubmitClicked()
    {
        string code = codeInputField.text.Trim();

        if (string.IsNullOrEmpty(code))
        {
            ShowStatusMessage("لطفاً یک کد وارد کنید.", Color.red);
            return;
        }

        // غیرفعال کردن دکمه برای جلوگیری از کلیک‌های پشت سر هم توسط کاربر
        submitButton.interactable = false;
        HideInvalidText();
        ShowStatusMessage("در حال بررسی...", Color.gray);

        PromoManager.Redeem(code,
            onSuccess: (coins, cash) =>
            {
                submitButton.interactable = true;
                if (coins > 0 || cash > 0)
                {
                    ShowStatusMessage($"دریافت شد! {coins} سکه و {cash} اسکناس.", Color.green);
                    PlayRewardVfx(coins, cash);
                    if (mobileCodeInput != null)
                    {
                        mobileCodeInput.SetFocus(false);
                        mobileCodeInput.Text = "";
                    }
                    else
                    {
                        codeInputField.DeactivateInputField();
                        codeInputField.text = "";
                    }
                }
                else
                {
                    ShowInvalidText();
                }
            },
            onError: (errorMsg) =>
            {
                submitButton.interactable = true;
                ShowStatusMessage(errorMsg, Color.red);
                ShowInvalidText();
            }
        );
    }

    private void ShowInvalidText()
    {
        if (invalidGiftCodeText == null) return;
        HideInvalidText();
        invalidGiftCodeText.gameObject.SetActive(true);
        invalidTextRoutine = StartCoroutine(FadeInvalidText());
    }

    private IEnumerator FadeInvalidText()
    {
        yield return FadeInvalidTextAlpha(0f, 1f, 0.35f);
        yield return new WaitForSecondsRealtime(1.8f);
        yield return FadeInvalidTextAlpha(1f, 0f, 0.45f);
        invalidGiftCodeText.gameObject.SetActive(false);
        invalidTextRoutine = null;
    }

    private IEnumerator FadeInvalidTextAlpha(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            Color color = invalidGiftCodeText.color;
            color.a = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            invalidGiftCodeText.color = color;
            yield return null;
        }

        Color finalColor = invalidGiftCodeText.color;
        finalColor.a = to;
        invalidGiftCodeText.color = finalColor;
    }

    private void HideInvalidText()
    {
        if (invalidTextRoutine != null)
        {
            StopCoroutine(invalidTextRoutine);
            invalidTextRoutine = null;
        }

        if (invalidGiftCodeText == null) return;
        Color color = invalidGiftCodeText.color;
        color.a = 0f;
        invalidGiftCodeText.color = color;
        invalidGiftCodeText.gameObject.SetActive(false);
    }

    private void PlayRewardVfx(int coins, int cash)
    {
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;
        if (vfx == null || submitButton == null) return;

        Canvas canvas = submitButton.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        Vector3 startPosition = RectTransformUtility.WorldToScreenPoint(camera, submitButton.transform.position);

        if (coins > 0)
            vfx.PlayCurrencyVFX(startPosition, coins, CurrencyVFXManager.CurrencyType.Coin);

        if (cash > 0)
            vfx.PlayCurrencyVFX(startPosition, cash, CurrencyVFXManager.CurrencyType.Cash);
    }

    private void ShowStatusMessage(string message, Color color)
    {
        if (statusText != null)
        {
            statusText.text = message;
            statusText.color = color;
        }
    }
}
