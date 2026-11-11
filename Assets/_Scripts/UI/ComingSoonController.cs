using UnityEngine;
using UnityEngine.UI;
using TMPro; // اگر از Text معمولی استفاده می‌کنی، این خط را حذف و نوع متغیرها را Text بذار

public class ComingSoonController : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("آبجکت پنل به زودی که اسکریپت AutoPanelAnimator را دارد")]
    public GameObject comingSoonPanel;

    [Tooltip("کامپوننت متن عنوان (تایتل) پنل")]
    public TMP_Text dynamicTitleText;

    [Tooltip("کامپوننت متن توضیحات داخل پنل")]
    public TMP_Text dynamicStatusText;

    [Header("Optional settings")]
    [Tooltip("اگر می‌خواهی انیمیشن خاصی به پنل بدهی، اینجا انتخاب کن (مثلا PopBounce)")]
    public AutoPanelAnimator.AnimType preferredAnimation = AutoPanelAnimator.AnimType.PopBounce;

    private AutoPanelAnimator panelAnimator;

    private void Start()
    {
        // مطمئن می‌شویم پنل در شروع بازی خاموش است
        if (comingSoonPanel != null)
        {
            comingSoonPanel.SetActive(false);
            panelAnimator = comingSoonPanel.GetComponent<AutoPanelAnimator>();
        }
    }

    /// <summary>
    /// بررسی سطح کاربر و نمایش پیام و تایتل مناسب
    /// </summary>
    /// <param name="requiredLevel">سطح مورد نیاز برای این بخش</param>
    public void CheckFeatureAccess(int requiredLevel)
    {
        if (comingSoonPanel == null)
        {
            GameLog.LogWarning("Coming Soon Panel is not assigned in the inspector!");
            return;
        }

        if (panelAnimator != null)
        {
            panelAnimator.animType = preferredAnimation;
        }

        // بررسی لول بازیکن
        if (ProgressManager.CurrentLevel < requiredLevel)
        {
            // ۱- سناریو سطح ناکافی
            UpdateUI(
                "نیازمند سطح بیشتر",
                $"این بخش در سطح {requiredLevel} باز می‌ شود."
            );
        }
        else
        {
            // ۲- سناریو سطح کافی اما بخش آماده نیست
            UpdateUI(
                "به‌زودی ...",
                "این بخش به زودی در آپدیت‌ های بعدی فعال خواهد شد!"
            );
        }

        AutoPanelAnimator.OpenPopup(comingSoonPanel);
    }

    /// <summary>
    /// متد عمومی صرفاً برای بخش‌هایی که اصلاً لول نمی‌خواهند و کلاً قفل هستند
    /// </summary>
    public void ShowComingSoon()
    {
        if (comingSoonPanel != null)
        {
            if (panelAnimator != null) panelAnimator.animType = preferredAnimation;

            UpdateUI("به‌زودی ...", "این بخش به زودی اضافه خواهد شد!");

            AutoPanelAnimator.OpenPopup(comingSoonPanel);
        }
    }

    /// <summary>
    /// Shows the popup with a custom title and body (e.g. texts from the server).
    /// </summary>
    public void ShowMessage(string title, string body)
    {
        if (comingSoonPanel == null) return;
        if (panelAnimator != null) panelAnimator.animType = preferredAnimation;

        UpdateUI(title, body);
        AutoPanelAnimator.OpenPopup(comingSoonPanel);
    }

    /// <summary>
    /// متد کمکی برای آپدیت همزمان تایتل و توضیحات
    /// </summary>
    private void UpdateUI(string title, string body)
    {
        if (dynamicTitleText != null)
        {
            dynamicTitleText.text = title;
        }

        if (dynamicStatusText != null)
        {
            dynamicStatusText.text = body;
        }
    }

    /// <summary>
    /// بررسی می‌کند آیا بازیکن به سطح مورد نظر رسیده است یا خیر.
    /// اگر نرسیده باشد پنل اخطار را باز می‌کند و false برمی‌گرداند.
    /// </summary>
    public bool CanAccess(int requiredLevel)
    {
        if (ProgressManager.CurrentLevel < requiredLevel)
        {
            if (panelAnimator != null) panelAnimator.animType = preferredAnimation;

            UpdateUI(
                "نیازمند سطح بیشتر",
                $"برای اهدای سکه باید به سطح {requiredLevel} برسید."
            );

            AutoPanelAnimator.OpenPopup(comingSoonPanel);
            return false; // اجازه دسترسی نده
        }

        return true; // سطح کافی است، اجازه دسترسی بده
    }
}