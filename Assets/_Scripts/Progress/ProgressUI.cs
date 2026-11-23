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
    private bool isMatchXpRewardAnimating;
    private int matchXpAnimationStart;
    private int matchXpAnimationTarget;
    private bool isMatchTrophyRewardAnimating;
    private int matchTrophyAnimationStart;
    private int matchTrophyAnimationTarget;

    private void OnEnable()
    {
        ProgressManager.OnXpChanged += UpdateXpUI;
        ProgressManager.OnTrophyChanged += UpdateTrophyUI;

        ProgressManager.Init();
        UpdateXpUI(ProgressManager.XP);
        UpdateTrophyUI(ProgressManager.Trophy);
        ProgressManager.Refresh();
    }

    private void OnDisable()
    {
        ProgressManager.OnXpChanged -= UpdateXpUI;
        ProgressManager.OnTrophyChanged -= UpdateTrophyUI;
    }

    private void UpdateXpUI(int totalXP)
    {
        if (isMatchXpRewardAnimating)
        {
            if (totalXP > matchXpAnimationTarget)
                matchXpAnimationTarget = totalXP;
            return;
        }

        RenderXp(totalXP);
    }

    private void RenderXp(int totalXP)
    {
        int currentLevel = ProgressManager.GetLevelFromTotalXP(totalXP);
        int xpStartOfCurrentLevel = ProgressManager.GetTotalXpRequiredForLevel(currentLevel);
        int xpStartOfNextLevel = ProgressManager.GetTotalXpRequiredForLevel(currentLevel + 1);

        bool atMaxLevel = ProgressManager.UsesAccountProgression && currentLevel == ProgressManager.MaxLevel;
        int currentXpProgress = totalXP - xpStartOfCurrentLevel;
        int xpNeededForLevelUp = xpStartOfNextLevel - xpStartOfCurrentLevel;

        if (levelText != null)
            levelText.text = currentLevel.ToString();

        if (xpText != null)
            xpText.text = atMaxLevel ? totalXP.ToString() : $"{currentXpProgress} / {xpNeededForLevelUp}";

        if (xpSlider != null)
        {
            xpSlider.maxValue = atMaxLevel ? 1 : xpNeededForLevelUp;
            xpSlider.value = atMaxLevel ? 1 : currentXpProgress;
        }
    }

    private void UpdateTrophyUI(int amount)
    {
        if (trophyText == null) return;

        if (isMatchTrophyRewardAnimating)
        {
            if (amount > matchTrophyAnimationTarget)
                matchTrophyAnimationTarget = amount;
            return;
        }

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

    public void PrepareMatchXpReward(int finalAmount, int rewardAmount)
    {
        if (rewardAmount <= 0) return;

        if (xpText != null) LeanTween.cancel(xpText.gameObject);
        matchXpAnimationTarget = Mathf.Max(0, finalAmount);
        matchXpAnimationStart = Mathf.Max(0, matchXpAnimationTarget - rewardAmount);
        isMatchXpRewardAnimating = true;
        RenderXp(matchXpAnimationStart);
    }

    public void SetMatchXpRewardProgress(float progress)
    {
        if (!isMatchXpRewardAnimating) return;

        progress = Mathf.Clamp01(progress);
        RenderXp(Mathf.RoundToInt(Mathf.Lerp(
            matchXpAnimationStart,
            matchXpAnimationTarget,
            progress)));

        if (progress >= 1f)
        {
            RenderXp(matchXpAnimationTarget);
            isMatchXpRewardAnimating = false;
        }
    }

    public void PrepareMatchTrophyReward(int finalAmount, int rewardAmount)
    {
        if (trophyText == null || rewardAmount <= 0) return;

        LeanTween.cancel(trophyText.gameObject);
        matchTrophyAnimationTarget = Mathf.Max(0, finalAmount);
        matchTrophyAnimationStart = Mathf.Max(0, matchTrophyAnimationTarget - rewardAmount);
        currentDisplayedTrophies = matchTrophyAnimationStart;
        trophyText.text = FormatNumber(currentDisplayedTrophies);
        isMatchTrophyRewardAnimating = true;
    }

    public void SetMatchTrophyRewardProgress(float progress)
    {
        if (!isMatchTrophyRewardAnimating || trophyText == null) return;

        progress = Mathf.Clamp01(progress);
        currentDisplayedTrophies = Mathf.RoundToInt(Mathf.Lerp(
            matchTrophyAnimationStart,
            matchTrophyAnimationTarget,
            progress));
        trophyText.text = FormatNumber(currentDisplayedTrophies);

        if (progress >= 1f)
        {
            currentDisplayedTrophies = matchTrophyAnimationTarget;
            trophyText.text = FormatNumber(currentDisplayedTrophies);
            isMatchTrophyRewardAnimating = false;
        }
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";

        return num.ToString("N0");
    }
}
