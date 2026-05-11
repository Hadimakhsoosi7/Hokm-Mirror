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
        // دریافت محاسبات لول از ProgressManager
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
        if (trophyText != null)
            trophyText.text = FormatNumber(amount);
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";
        if (num >= 1_000) return (num / 1_000f).ToString("0.#") + "K";
        return num.ToString("N0");
    }
}