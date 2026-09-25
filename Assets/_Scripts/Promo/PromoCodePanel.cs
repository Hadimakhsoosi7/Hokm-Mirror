using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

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
    private int screenHeightBeforeKeyboard;

    private void Awake()
    {
        if (codeInputField == null) return;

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
        // هر بار که کاربر وارد تب فروشگاه می‌شود، فیلدها را ریست می‌کنیم
        codeInputField.text = "";
        if (statusText != null) statusText.text = "";
        HideInvalidText();

        submitButton.onClick.AddListener(OnSubmitClicked);
    }

    private void OnDisable()
    {
        submitButton.onClick.RemoveListener(OnSubmitClicked);
        HideInvalidText();
        RestoreStoreViewport();
    }

    private void LateUpdate()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (codeInputField == null || !codeInputField.isFocused || !TouchScreenKeyboard.visible)
        {
            RestoreStoreViewport();
            return;
        }

        if (storeViewport == null || storeScrollRect == null) return;

        // Android may resize the Unity view itself. In that case the scroll area
        // already ends above the keyboard and needs no additional inset.
        float keyboardPixels = Screen.height < screenHeightBeforeKeyboard * 0.9f
            ? 0f
            : TouchScreenKeyboard.area.height;
        if (keyboardPixels <= 0f && Screen.height >= screenHeightBeforeKeyboard * 0.9f)
            keyboardPixels = Screen.height * 0.45f;

        Canvas canvas = codeInputField.GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        float inset = keyboardPixels > 0f ? keyboardPixels / Mathf.Max(scale, 0.01f) + 20f : 0f;
        Vector2 targetOffset = originalViewportOffsetMin + Vector2.up * inset;

        if (!keyboardInsetApplied || Mathf.Abs(storeViewport.offsetMin.y - targetOffset.y) > 1f)
        {
            storeViewport.offsetMin = targetOffset;
            keyboardInsetApplied = true;
            storeScrollRect.StopMovement();
            storeScrollRect.verticalNormalizedPosition = 0f;
        }
#endif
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
                    codeInputField.DeactivateInputField();
                    codeInputField.text = ""; // پاک کردن فیلد پس از موفقیت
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
