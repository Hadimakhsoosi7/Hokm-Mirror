using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AccountRecoveryUI : MonoBehaviour
{
    [Header("اسکریپت اصلی")]
    public PhoneRecoveryBridge recoveryBridge;

    [Header("عناصر UI")]
    public Button actionButton;
    public TextMeshProUGUI buttonText;
    public TextMeshProUGUI phoneNumberText;

    void Start()
    {
        // وقتی روی دکمه کلیک شد، تابع زیر اجرا میشه
        actionButton.onClick.AddListener(OnActionButtonClicked);

        // اینجا به بازی میگیم هر وقت وضعیت اتصال پیامک تغییر کرد، تابع ما رو خبر کن
        PhoneRecoveryBridge.OnChangeBindStatus += UpdateUIStatus;
    }

    void OnActionButtonClicked()
    {
        // اجرای پروسه ریکاروی از داخل کد سنیور
        recoveryBridge.RecoveryAccount(); 
    }

    // این تابع وقتی اجرا میشه که پروسه پیامک و سرور تموم شده باشه
    void UpdateUIStatus(bool isBind, string phone)
    {
        if(isBind)
        {
            buttonText.text = "متصل شد";
            phoneNumberText.text = "شماره شما: " + phone;
            actionButton.interactable = false;
        }
        else
        {
            buttonText.text = "خطا در اتصال";
            phoneNumberText.text = "";
            actionButton.interactable = true;
        }
    }

    void OnDestroy()
    {
        // جلوگیری از باگ هنگام بستن صفحه
        PhoneRecoveryBridge.OnChangeBindStatus -= UpdateUIStatus;
    }
}