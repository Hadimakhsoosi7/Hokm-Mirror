using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class ProgressUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI xpText;
    [SerializeField] private TextMeshProUGUI trophyText;
    [SerializeField] private Slider xpSlider;

    // متغیر برای ذخیره عدد فعلی کاپ جهت شروع انیمیشن
    private int currentDisplayedTrophies = -1;

    private void OnEnable()
    {
        ProgressManager.OnXpChanged += UpdateXpUI;
        ProgressManager.OnTrophyChanged += UpdateTrophyUI;

        ProgressManager.Init();
        ProgressManager.Refresh();
    }

    private void OnDisable()
    {
        ProgressManager.OnXpChanged -= UpdateXpUI;
        ProgressManager.OnTrophyChanged -= UpdateTrophyUI;
    }

    private void UpdateXpUI(int totalXP)
    {
        int currentLevel = ProgressManager.GetLevelFromTotalXP(totalXP);
        int xpStartOfCurrentLevel = ProgressManager.GetTotalXpRequiredForLevel(currentLevel);
        int xpStartOfNextLevel = ProgressManager.GetTotalXpRequiredForLevel(currentLevel + 1);

        int currentXpProgress = totalXP - xpStartOfCurrentLevel;
        int xpNeededForLevelUp = xpStartOfNextLevel - xpStartOfCurrentLevel;

        if (levelText != null)
            levelText.text = currentLevel.ToString();

        if (xpText != null)
            xpText.text = $"{currentXpProgress} / {xpNeededForLevelUp}";

        if (xpSlider != null)
        {
            xpSlider.maxValue = xpNeededForLevelUp;
            xpSlider.value = currentXpProgress;
        }
    }

    private void UpdateTrophyUI(int amount)
    {
        if (trophyText == null) return;

        // اگر بازی تازه لود شده یا کاپ کم شده (مثلاً باخت در بازی) -> فورا آپدیت کن
        if (currentDisplayedTrophies == -1 || amount < currentDisplayedTrophies)
        {
            LeanTween.cancel(trophyText.gameObject);
            currentDisplayedTrophies = amount;
            trophyText.text = FormatNumber(currentDisplayedTrophies);
            return;
        }

        if (amount == currentDisplayedTrophies) return;

        // ذخیره عدد فعلی برای شروع انیمیشن
        int startAmount = currentDisplayedTrophies;

        // متوقف کردن هر انیمیشن قبلی روی متن کاپ
        LeanTween.cancel(trophyText.gameObject);

        // اجرای انیمیشن با تاخیر (مشابه سیستم کوین)
        LeanTween.delayedCall(trophyText.gameObject, 0.8f, () =>
        {
            LeanTween.value(trophyText.gameObject, startAmount, amount, 0.5f)
                .setOnUpdate((float val) =>
                {
                    currentDisplayedTrophies = Mathf.RoundToInt(val);
                    trophyText.text = FormatNumber(currentDisplayedTrophies);
                });
        });
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";

        return num.ToString("N0");
    }
}