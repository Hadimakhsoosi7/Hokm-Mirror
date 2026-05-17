using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PromoCodePanel : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TMP_InputField codeInputField;
    [SerializeField] private Button submitButton;
    [SerializeField] private TextMeshProUGUI statusText; // برای نمایش پیام موفقیت یا خطا

    private void OnEnable()
    {
        // هر بار که کاربر وارد تب فروشگاه می‌شود، فیلدها را ریست می‌کنیم
        codeInputField.text = "";
        if (statusText != null) statusText.text = "";

        submitButton.onClick.AddListener(OnSubmitClicked);
    }

    private void OnDisable()
    {
        submitButton.onClick.RemoveListener(OnSubmitClicked);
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
        ShowStatusMessage("در حال بررسی...", Color.gray);

        PromoManager.Redeem(code,
            onSuccess: (coins, cash) =>
            {
                submitButton.interactable = true;
                ShowStatusMessage($"دریافت شد! {coins} سکه و {cash} اسکناس.", Color.green);
                codeInputField.text = ""; // پاک کردن فیلد پس از موفقیت
            },
            onError: (errorMsg) =>
            {
                submitButton.interactable = true;
                ShowStatusMessage(errorMsg, Color.red);
            }
        );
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