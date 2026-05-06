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
        int currentLevel = GetLevelFromTotalXP(totalXP);

        int xpStartOfCurrentLevel = GetTotalXpRequiredForLevel(currentLevel);
        int xpStartOfNextLevel = GetTotalXpRequiredForLevel(currentLevel + 1);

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

    private int GetTotalXpRequiredForLevel(int targetLevel)
    {
        if (targetLevel <= 1) return 0;

        int L = targetLevel - 1;
        return 50 * L * (L + 1);
    }

    private int GetLevelFromTotalXP(int totalXP)
    {
        int level = 1;
        while (true)
        {
            if (totalXP >= GetTotalXpRequiredForLevel(level + 1))
            {
                level++;
            }
            else
            {
                break;
            }
        }
        return level;
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";
        if (num >= 1_000) return (num / 1_000f).ToString("0.#") + "K";
        return num.ToString("N0");
    }
}