using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GoldenPathSlotUI : MonoBehaviour
{
    private int _level;

    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI levelNumberText;
    [SerializeField] private GameObject darkOverlay;

    [Header("Separator Lines")]
    [SerializeField] private GameObject highlightLine;
    [SerializeField] private GameObject normalLine;

    [Header("Free Reward")]
    [SerializeField] private Image freeRewardImage; // عکس جایزه رایگان
    [SerializeField] private TextMeshProUGUI freeRewardAmountText; // متن جایزه رایگان
    [SerializeField] private GameObject freeCheckmark;
    [SerializeField] private Button freeRewardButton;

    [Header("Premium Reward")]
    [SerializeField] private Image premiumRewardImage; // عکس جایزه طلایی
    [SerializeField] private TextMeshProUGUI premiumRewardAmountText; // متن جایزه طلایی
    [SerializeField] private GameObject premiumCheckmark;
    [SerializeField] private GameObject premiumLockIcon;
    [SerializeField] private Button premiumRewardButton;

    // دیتاهای ظاهری هم به ورودی‌های این تابع اضافه شد
    public void Setup(int level, int currentLevel, bool hasGoldenPass, bool freeClaimed, bool premiumClaimed, GoldenPathRewardData visualData)
    {
        _level = level;

        if (levelNumberText != null)
            levelNumberText.text = level.ToString();

        bool isUnlocked = currentLevel >= level;
        bool isCurrentBoundary = (currentLevel == level);

        if (highlightLine != null) highlightLine.SetActive(isCurrentBoundary);
        if (normalLine != null) normalLine.SetActive(!isCurrentBoundary);
        if (darkOverlay != null) darkOverlay.SetActive(!isUnlocked);

        // --- تنظیم عکس‌ها و متن‌های جایزه از روی اطلاعات تنظیم شده در یونیتی ---
        if (freeRewardImage != null && visualData.freeRewardIcon != null)
            freeRewardImage.sprite = visualData.freeRewardIcon;

        if (freeRewardAmountText != null)
            freeRewardAmountText.text = visualData.freeRewardText;

        if (premiumRewardImage != null && visualData.premiumRewardIcon != null)
            premiumRewardImage.sprite = visualData.premiumRewardIcon;

        if (premiumRewardAmountText != null)
            premiumRewardAmountText.text = visualData.premiumRewardText;
        // ------------------------------------------------------------------------

        if (freeCheckmark != null) freeCheckmark.SetActive(freeClaimed);
        if (freeRewardButton != null)
            freeRewardButton.interactable = (isUnlocked && !freeClaimed);

        if (premiumCheckmark != null) premiumCheckmark.SetActive(premiumClaimed);
        if (premiumLockIcon != null) premiumLockIcon.SetActive(!hasGoldenPass);

        if (premiumRewardButton != null)
            premiumRewardButton.interactable = (isUnlocked && hasGoldenPass && !premiumClaimed);
    }

    public void OnClickFreeReward()
    {
        GoldenPathManager.Instance.ClaimReward(_level, false);
    }

    public void OnClickPremiumReward()
    {
        GoldenPathManager.Instance.ClaimReward(_level, true);
    }
}