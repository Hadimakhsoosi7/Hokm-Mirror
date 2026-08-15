using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AccountRecoveryUI : MonoBehaviour
{
    [Header("اسکریپت اصلی")]
    public PhoneRecoveryBridge recoveryBridge;

    [Header("عناصر UI اصلی")]
    public Button actionButton; // دکمه ثبت شماره در صفحه اصلی
    public TextMeshProUGUI buttonText;
    public TextMeshProUGUI phoneNumberText;

    [Header("عناصر پنل پاپ‌آپ (تایمر)")]
    public GameObject timerPanel; // کل پنل پاپ‌آپ
    public TextMeshProUGUI panelStatusText; // متن وضعیت داخل پنل
    public TextMeshProUGUI timerText; // متن تایمر
    public Button resendButton; // دکمه ارسال مجدد
    public Button closeButton; // دکمه ضربدر (بستن)
    public int countdownSeconds = 60; // زمان تایمر به ثانیه

    private Coroutine timerCoroutine;

    void Start()
    {
        // تنظیم دکمه اصلی
        actionButton.onClick.AddListener(OnActionButtonClicked);

        // تنظیم دکمه‌های پنل پاپ‌آپ
        if (resendButton != null) resendButton.onClick.AddListener(OnResendButtonClicked);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseButtonClicked);

        // مخفی کردن پنل تایمر در شروع کار
        if (timerPanel != null) timerPanel.SetActive(false);

        // اینجا به بازی میگیم هر وقت وضعیت اتصال پیامک تغییر کرد، تابع ما رو خبر کن
        PhoneRecoveryBridge.OnChangeBindStatus += UpdateUIStatus;
    }

    void OnActionButtonClicked()
    {
        // نمایش پنل پاپ‌آپ و شروع پروسه
        ShowTimerPanel();
    }

    private void ShowTimerPanel()
    {
        if (timerPanel != null) timerPanel.SetActive(true);
        if (panelStatusText != null) panelStatusText.text = "در انتظار ارسال پیامک توسط کاربر ...";

        // اجرای پروسه ریکاروی از داخل کد سنیور
        recoveryBridge.RecoveryAccount();

        // شروع تایمر
        StartCountdown();
    }

    private void StartCountdown()
    {
        if (timerCoroutine != null) StopCoroutine(timerCoroutine);

        // غیرفعال کردن دکمه ارسال مجدد در حین شمارش
        if (resendButton != null) resendButton.interactable = false;

        timerCoroutine = StartCoroutine(TimerRoutine());
    }

    private IEnumerator TimerRoutine()
    {
        int timeRemaining = countdownSeconds;

        while (timeRemaining > 0)
        {
            if (timerText != null) timerText.text = timeRemaining.ToString() + "\"";
            yield return new WaitForSeconds(1f);
            timeRemaining--;
        }

        if (timerText != null) timerText.text = "0\"";
        if (resendButton != null) resendButton.interactable = true; // فعال کردن دکمه ارسال مجدد
    }

    private void OnResendButtonClicked()
    {
        // ارسال دوباره ریکوئست و ریست تایمر
        recoveryBridge.RecoveryAccount();
        StartCountdown();
    }

    private void OnCloseButtonClicked()
    {
        if (timerCoroutine != null) StopCoroutine(timerCoroutine);

        // لغو کردن پروسه در اسکریپت اصلی برای جلوگیری از ادامه چک کردن سرور
        recoveryBridge.CancelProcess();

        if (timerPanel != null) timerPanel.SetActive(false);
    }

    // این تابع وقتی اجرا میشه که پروسه پیامک و سرور تموم شده باشه
    void UpdateUIStatus(bool isBind, string phone)
    {
        if (isBind)
        {
            // بروزرسانی UI اصلی
            buttonText.text = "متصل شد";
            phoneNumberText.text = "شماره شما: " + phone;
            actionButton.interactable = false;

            // بروزرسانی پنل پاپ‌آپ
            if (panelStatusText != null) panelStatusText.text = "اتصال موفقیت‌آمیز بود!";
            if (timerCoroutine != null) StopCoroutine(timerCoroutine);

            // بستن خودکار پنل با کمی تاخیر
            StartCoroutine(ClosePanelAfterDelay(1.5f));
        }
        else
        {
            // بروزرسانی UI اصلی
            buttonText.text = "خطا در اتصال";
            phoneNumberText.text = "";
            actionButton.interactable = true;

            // بروزرسانی پنل پاپ‌آپ
            if (panelStatusText != null) panelStatusText.text = "خطا در برقراری ارتباط!";
            if (resendButton != null) resendButton.interactable = true;
            if (timerCoroutine != null) StopCoroutine(timerCoroutine);
        }
    }

    private IEnumerator ClosePanelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (timerPanel != null) timerPanel.SetActive(false);
    }

    void OnDestroy()
    {
        // جلوگیری از باگ هنگام بستن صفحه
        PhoneRecoveryBridge.OnChangeBindStatus -= UpdateUIStatus;
    }
}