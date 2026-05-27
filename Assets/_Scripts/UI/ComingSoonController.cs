using UnityEngine;
using UnityEngine.UI;

public class ComingSoonController : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("آبجکت پنل به زودی که اسکریپت AutoPanelAnimator را دارد")]
    public GameObject comingSoonPanel;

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

            // گرفتن کامپوننت انیماتور پنل
            panelAnimator = comingSoonPanel.GetComponent<AutoPanelAnimator>();
        }
    }

    /// <summary>
    /// این متد را به OnClick دکمه‌هایی که هنوز آماده نیستند متصل کن
    /// </summary>
    public void ShowComingSoon()
    {
        if (comingSoonPanel != null)
        {
            // اگر می‌خواهی انیمیشن را از طریق کد تغییر دهی (اختیاری)
            if (panelAnimator != null)
            {
                panelAnimator.animType = preferredAnimation;
            }

            // روشن کردن پنل باعث اجرای متد OnEnable در AutoPanelAnimator می‌شود
            // و انیمیشن باز شدن به صورت خودکار پخش خواهد شد.
            comingSoonPanel.SetActive(true);
        }
        else
        {
            Debug.LogWarning("Coming Soon Panel is not assigned in the inspector!");
        }
    }
}