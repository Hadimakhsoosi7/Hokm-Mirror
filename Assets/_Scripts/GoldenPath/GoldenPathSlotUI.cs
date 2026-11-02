using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GoldenPathSlotUI : MonoBehaviour
{
    private int _level;
    private GoldenPathRewardData _rewardData; // برای ذخیره دیتای جایزه در این اسلات
    private System.Action openPassPurchase;

    public void SetPassPurchaseAction(System.Action action)
    {
        openPassPurchase = action;
    }

    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI levelNumberText;
    [SerializeField] private GameObject darkOverlay;

    [Header("Separator Lines")]
    [SerializeField] private GameObject highlightLine;
    [SerializeField] private GameObject normalLine;

    [Header("Free Reward")]
    [SerializeField] private Image freeRewardImage;
    [SerializeField] private TextMeshProUGUI freeRewardAmountText;
    [SerializeField] private GameObject freeCheckmark;
    [SerializeField] private Button freeRewardButton;

    [Header("Premium Reward")]
    [SerializeField] private Image premiumRewardImage;
    [SerializeField] private TextMeshProUGUI premiumRewardAmountText;
    [SerializeField] private GameObject premiumCheckmark;
    [SerializeField] private GameObject premiumLockIcon;
    [SerializeField] private Button premiumRewardButton;

    private void Awake()
    {
        if (freeRewardButton != null)
        {
            freeRewardButton.onClick.AddListener(OnClickFreeReward);
        }

        if (premiumRewardButton != null)
        {
            premiumRewardButton.onClick.AddListener(OnClickPremiumReward);
        }
    }

    public void Setup(int level, int currentLevel, bool hasGoldenPass, bool freeClaimed, bool premiumClaimed, GoldenPathRewardData visualData)
    {
        _level = level;
        _rewardData = visualData; // ذخیره اطلاعات برای استفاده موقع کلیک

        if (levelNumberText != null)
            levelNumberText.text = level.ToString();

        bool isUnlocked = currentLevel >= level;
        bool isCurrentBoundary = (currentLevel == level);

        if (highlightLine != null) highlightLine.SetActive(isCurrentBoundary);
        if (normalLine != null) normalLine.SetActive(!isCurrentBoundary);
        if (darkOverlay != null) darkOverlay.SetActive(!isUnlocked);

        if (freeRewardImage != null && visualData.freeRewardIcon != null)
            freeRewardImage.sprite = visualData.freeRewardIcon;

        if (freeRewardAmountText != null)
            freeRewardAmountText.text = visualData.freeRewardText;

        if (premiumRewardImage != null && visualData.premiumRewardIcon != null)
            premiumRewardImage.sprite = visualData.premiumRewardIcon;

        if (premiumRewardAmountText != null)
            premiumRewardAmountText.text = visualData.premiumRewardText;

        if (freeCheckmark != null) freeCheckmark.SetActive(freeClaimed);
        if (freeRewardButton != null)
            freeRewardButton.interactable = (isUnlocked && !freeClaimed);

        if (premiumCheckmark != null) premiumCheckmark.SetActive(premiumClaimed);
        if (premiumLockIcon != null) premiumLockIcon.SetActive(!hasGoldenPass);

        if (premiumRewardButton != null)
            premiumRewardButton.interactable = !hasGoldenPass || (isUnlocked && !premiumClaimed);
    }

    public void OnClickFreeReward()
    {
        // 1. غیرفعال کردن دکمه برای جلوگیری از اسپم کلیک
        freeRewardButton.interactable = false;

        // 2. درخواست به سرور
        GoldenPathManager.Instance.ClaimReward(_level, false,
            onSuccess: () =>
            {
                // 3. اگر سرور تایید کرد و جایزه از جنس پول بود، افکت رو پخش کن!
                if (_rewardData.freeIsCurrency)
                {
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(
                        startScreenPos: freeRewardButton.transform.position,
                        actualAmount: _rewardData.freeAmount,
                        type: _rewardData.freeCurrencyType,
                        style: CurrencyVFXManager.AnimStyle.Burst
                    );
                }

                // تیک سبز خودکار توسط سیستم Event-Driven شما (OnDataUpdated) روشن می‌شود
            },
            onError: () =>
            {
                // در صورت خطای سرور، دکمه دوباره فعال شود
                freeRewardButton.interactable = true;
            }
        );
    }

    public void OnClickPremiumReward()
    {
        if (GoldenPathManager.Instance == null) return;
        if (!GoldenPathManager.Instance.IsPremium)
        {
            openPassPurchase?.Invoke();
            return;
        }
        premiumRewardButton.interactable = false;

        GoldenPathManager.Instance.ClaimReward(_level, true,
            onSuccess: () =>
            {
                if (_rewardData.premiumIsCurrency)
                {
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(
                        startScreenPos: premiumRewardButton.transform.position,
                        actualAmount: _rewardData.premiumAmount,
                        type: _rewardData.premiumCurrencyType,
                        style: CurrencyVFXManager.AnimStyle.Burst
                    );
                }
            },
            onError: () =>
            {
                premiumRewardButton.interactable = true;
            }
        );
    }
}
