using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra; // اضافه شده برای گرفتن AccountId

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

    private string unlinkedButtonCaption = "ثبت شماره";
    private string registrationWaitingMessage;
    private Coroutine timerCoroutine;
    private Coroutine successCloseCoroutine;
    public bool IsPhoneBound { get; private set; }
    public string BoundPhoneNumber { get; private set; } = "";

    void Start()
    {
        unlinkedButtonCaption = PhoneAccountPanelView.AuthoredText(buttonText);
        AccountLoginRecoveryUI.ApplyFont(buttonText, false);
        AccountLoginRecoveryUI.ApplyFont(phoneNumberText, false);
        AccountLoginRecoveryUI.ApplyFont(panelStatusText, false);
        AccountLoginRecoveryUI.ApplyFont(timerText, true);
        // تنظیم دکمه اصلی
        actionButton.onClick.AddListener(OnActionButtonClicked);

        // تنظیم دکمه‌های پنل پاپ‌آپ
        if (resendButton != null) resendButton.onClick.AddListener(OnResendButtonClicked);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseButtonClicked);

        // مخفی کردن پنل تایمر در شروع کار
        if (timerPanel != null) AutoPanelAnimator.ClosePopup(timerPanel);

        // اینجا به بازی میگیم هر وقت وضعیت اتصال پیامک تغییر کرد، تابع ما رو خبر کن
        PhoneRecoveryBridge.OnChangeBindStatus += UpdateUIStatus;

        // 👇 استعلام وضعیت احراز هویت در لحظه باز شدن صفحه 👇
        CheckInitialStatus();
    }

    private void CheckInitialStatus()
    {
        // تا زمان دریافت پاسخ از سرور، دکمه رو غیرفعال می‌کنیم
        actionButton.interactable = false;
        buttonText.text = "در حال بررسی...";

        // استفاده از ProfileManager برای گرفتن اطلاعات پروفایل یوزر
        ProfileManager.FetchUserProfileNetwork(TetraServer.AccountId, (data) =>
        {
            if (data != null && data["success"].asBool)
            {
                // خوندن مقادیری که در سرور اضافه کردیم
                bool isVerified = data["user"]["is_verify_phone"].asBool;
                string phone = data["user"]["phone_number"].asString;

                if (isVerified && !string.IsNullOrEmpty(phone))
                {
                    IsPhoneBound = true;
                    BoundPhoneNumber = phone;
                    // کاربر قبلاً احراز هویت کرده است
                    RefreshSettingsButton();
                }
                else
                {
                    IsPhoneBound = false;
                    BoundPhoneNumber = "";
                    // کاربر احراز هویت نکرده است
                    RefreshSettingsButton();
                }
            }
            else
            {
                // در صورت خطا در شبکه، دکمه رو باز می‌ذاریم تا کاربر بتونه دستی تلاش کنه
                RefreshSettingsButton();
            }
        });
    }

    void OnActionButtonClicked()
    {
        AccountLoginRecoveryUI.OpenSettings(this);
    }

    private void RefreshSettingsButton()
    {
        buttonText.text = IsPhoneBound ? BoundPhoneNumber : unlinkedButtonCaption;
        AccountLoginRecoveryUI.ApplyFont(buttonText, IsPhoneBound);
        AccountLoginRecoveryUI.ApplyFont(phoneNumberText, false);
        actionButton.interactable = true;
    }

    // Shared entry point for the account screen and the chat registration popup.
    public void OpenRegistration()
    {
        if (!isActiveAndEnabled || timerPanel == null || recoveryBridge == null) return;
        if (timerPanel.activeSelf) return; // Do not start a second SMS request/timer.
        if (successCloseCoroutine != null) StopCoroutine(successCloseCoroutine);
        if (timerPanel != null) AutoPanelAnimator.OpenPopup(timerPanel);
        if (panelStatusText != null) panelStatusText.text = registrationWaitingMessage ?? AccountLoginRecoveryUI.ResolveText("پیامک آماده را ارسال کن و به بازی برگرد.\nدر انتظار تایید شماره…");

        // اجرای پروسه ریکاروی از داخل کد سنیور
        recoveryBridge.RecoveryAccount();

        // شروع تایمر
        StartCountdown();
    }

    public void SetRegistrationView(PhoneAccountPanelView view)
    {
        if (view == null) return;
        if (resendButton != null) resendButton.onClick.RemoveListener(OnResendButtonClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(OnCloseButtonClicked);
        timerPanel = view.gameObject;
        panelStatusText = view.Message as TextMeshProUGUI;
        timerText = view.Value as TextMeshProUGUI;
        resendButton = view.Primary;
        closeButton = view.Close;
        registrationWaitingMessage = PhoneAccountPanelView.AuthoredText(view.Message);
        if (resendButton != null) resendButton.onClick.AddListener(OnResendButtonClicked);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseButtonClicked);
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
            if (timerText != null) timerText.text = System.TimeSpan.FromSeconds(timeRemaining).ToString(@"mm\:ss");
            yield return new WaitForSecondsRealtime(1f);
            timeRemaining--;
        }

        if (timerText != null) timerText.text = "00:00";
        if (resendButton != null) resendButton.interactable = true; // فعال کردن دکمه ارسال مجدد
    }

    private void OnResendButtonClicked()
    {
        // ارسال دوباره ریکوئست و ریست تایمر
        if (panelStatusText != null) panelStatusText.text = registrationWaitingMessage;
        recoveryBridge.RecoveryAccount();
        StartCountdown();
    }

    private void OnCloseButtonClicked()
    {
        if (successCloseCoroutine != null) StopCoroutine(successCloseCoroutine);
        if (timerCoroutine != null) StopCoroutine(timerCoroutine);

        // لغو کردن پروسه در اسکریپت اصلی برای جلوگیری از ادامه چک کردن سرور
        recoveryBridge.CancelProcess();

        if (timerPanel != null) AutoPanelAnimator.ClosePopup(timerPanel);
    }

    public void CancelRegistration()
    {
        OnCloseButtonClicked();
    }

    // این تابع وقتی اجرا میشه که پروسه پیامک و سرور تموم شده باشه
    void UpdateUIStatus(bool isBind, string phone)
    {
        IsPhoneBound = isBind;
        BoundPhoneNumber = isBind ? phone : "";
        RefreshSettingsButton();
        if (isBind)
        {
            // بروزرسانی UI اصلی

            // بروزرسانی پنل پاپ‌آپ
            if (panelStatusText != null) panelStatusText.text = AccountLoginRecoveryUI.ResolveText("حسابت ذخیره شد.\nاز این شماره برای بازیابی استفاده کن.");
            if (timerText != null) timerText.text = phone;
            if (timerCoroutine != null) StopCoroutine(timerCoroutine);

            // بستن خودکار پنل با کمی تاخیر
            if (successCloseCoroutine != null) StopCoroutine(successCloseCoroutine);
            successCloseCoroutine = StartCoroutine(ClosePanelAfterDelay(1.5f));
        }
        else
        {
            // بروزرسانی UI اصلی

            // بروزرسانی پنل پاپ‌آپ
            if (panelStatusText != null) panelStatusText.text = AccountLoginRecoveryUI.ResolveText("اتصال شماره قطع شد.");
            if (resendButton != null) resendButton.interactable = true;
            if (timerCoroutine != null) StopCoroutine(timerCoroutine);
        }
    }

    private IEnumerator ClosePanelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (timerPanel != null) AutoPanelAnimator.ClosePopup(timerPanel);
    }

    void OnDestroy()
    {
        // جلوگیری از باگ هنگام بستن صفحه
        PhoneRecoveryBridge.OnChangeBindStatus -= UpdateUIStatus;
    }
}
