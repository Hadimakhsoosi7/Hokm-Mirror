using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using Newtonsoft.Json.Linq;
using TMPro;

public class GoldenPathSlotUI : MonoBehaviour
{
    private int _level;
    private GoldenPathRewardData _rewardData; // برای ذخیره دیتای جایزه در این اسلات
    private System.Action openPassPurchase;
    private System.Action<JObject, string> showChestReward;

    public void SetPassPurchaseAction(System.Action action)
    {
        openPassPurchase = action;
    }

    internal void SetChestRewardAction(System.Action<JObject, string> action)
    {
        showChestReward = action;
    }

    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI levelNumberText;
    [SerializeField] private Image levelBadge;
    [Tooltip("Vertical filled image: from the previous level at the top to the next level at the bottom.")]
    [SerializeField] private Image progressRope;

    [Header("Card States")]
    [SerializeField] private Image freeCard;
    [SerializeField] private Image premiumCard;
    [SerializeField] private RectTransform freeClaimBadge;
    [SerializeField] private RectTransform premiumClaimBadge;
    [SerializeField] private Color claimedTint = new Color(0.5f, 0.5f, 0.5f);
    [SerializeField] private Color futureTint = new Color(0.74f, 0.64f, 0.62f);
    [SerializeField] private Color futureBadgeTint = new Color(0.5f, 0.42f, 0.4f);
    [SerializeField] private float currentBadgeScale = 1.15f;

    [System.Serializable]
    private struct CurrencyIconTier
    {
        [Min(1)] public int minimumAmount;
        public Sprite icon;
    }

    [Header("Currency Rewards")]
    [SerializeField] private CurrencyIconTier[] coinIconTiers = System.Array.Empty<CurrencyIconTier>();
    [SerializeField] private CurrencyIconTier[] cashIconTiers = System.Array.Empty<CurrencyIconTier>();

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
    private Sprite defaultFreeIcon, defaultPremiumIcon;
    private string freeError, premiumError;
    private Coroutine freeErrorRoutine, premiumErrorRoutine;

    private void Awake()
    {
        if (freeRewardImage) defaultFreeIcon = freeRewardImage.sprite;
        if (premiumRewardImage) defaultPremiumIcon = premiumRewardImage.sprite;
        if (freeRewardButton != null)
        {
            freeRewardButton.onClick.AddListener(OnClickFreeReward);
        }

        if (premiumRewardButton != null)
        {
            premiumRewardButton.onClick.AddListener(OnClickPremiumReward);
        }
    }

    public void Setup(int level, int currentLevel, bool hasGoldenPass, bool freeClaimed, bool premiumClaimed,
        GoldenPathRewardData visualData, bool canClaim, bool useLegacyIcons)
    {
        _level = level;
        if (visualData.freeIsCurrency)
            visualData.freeRewardIcon = CurrencyIcon(visualData.freeCurrencyType, visualData.freeAmount, visualData.freeRewardIcon);
        if (visualData.premiumIsCurrency)
            visualData.premiumRewardIcon = CurrencyIcon(visualData.premiumCurrencyType, visualData.premiumAmount, visualData.premiumRewardIcon);

        _rewardData = visualData; // ذخیره اطلاعات برای استفاده موقع کلیک

        if (levelNumberText != null)
            levelNumberText.text = level.ToString();

        bool isUnlocked = currentLevel >= level;
        if (levelBadge != null)
        {
            levelBadge.color = isUnlocked ? Color.white : futureBadgeTint;
            levelBadge.transform.localScale = Vector3.one * (currentLevel == level ? currentBadgeScale : 1f);
        }
        // The rope is lit exactly up to the badge of the current level (the middle of its row).
        if (progressRope != null)
            progressRope.fillAmount = Mathf.Clamp01(currentLevel - level + 0.5f);

        SetIcon(freeRewardImage, visualData.freeRewardIcon, useLegacyIcons ? defaultFreeIcon : null);

        if (freeRewardAmountText != null)
            freeRewardAmountText.text = freeError ?? visualData.freeRewardText;

        SetIcon(premiumRewardImage, visualData.premiumRewardIcon, useLegacyIcons ? defaultPremiumIcon : null);

        if (premiumRewardAmountText != null)
            premiumRewardAmountText.text = premiumError ?? visualData.premiumRewardText;

        SetCardState(freeCard, freeRewardImage, freeRewardAmountText, isUnlocked, freeClaimed);
        SetCardState(premiumCard, premiumRewardImage, premiumRewardAmountText, isUnlocked, premiumClaimed);
        if (freeClaimBadge != null) freeClaimBadge.gameObject.SetActive(isUnlocked && !freeClaimed);
        if (premiumClaimBadge != null)
            premiumClaimBadge.gameObject.SetActive(hasGoldenPass && isUnlocked && !premiumClaimed);

        if (freeCheckmark != null) freeCheckmark.SetActive(freeClaimed);
        if (freeRewardButton != null)
            freeRewardButton.interactable = canClaim && isUnlocked && !freeClaimed;

        if (premiumCheckmark != null) premiumCheckmark.SetActive(premiumClaimed);
        if (premiumLockIcon != null) premiumLockIcon.SetActive(!hasGoldenPass);

        if (premiumRewardButton != null)
            premiumRewardButton.interactable = canClaim && (!hasGoldenPass || (isUnlocked && !premiumClaimed));
    }

    private void SetCardState(Image card, Image icon, TMP_Text amount, bool unlocked, bool claimed)
    {
        Color tint = claimed ? claimedTint : unlocked ? Color.white : futureTint;
        if (card != null) card.color = tint;
        if (icon != null) icon.color = tint;
        if (amount != null) amount.alpha = claimed ? 0.6f : 1f;
    }

    private void Update()
    {
        // A small pulse invites the player to tap a reward that is ready.
        float scale = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 5f);
        if (freeClaimBadge != null && freeClaimBadge.gameObject.activeSelf)
            freeClaimBadge.localScale = new Vector3(scale, scale, 1f);
        if (premiumClaimBadge != null && premiumClaimBadge.gameObject.activeSelf)
            premiumClaimBadge.localScale = new Vector3(scale, scale, 1f);
    }

    private Sprite CurrencyIcon(CurrencyVFXManager.CurrencyType type, int amount, Sprite fallback)
    {
        var tiers = type switch
        {
            CurrencyVFXManager.CurrencyType.Coin => coinIconTiers,
            CurrencyVFXManager.CurrencyType.Cash => cashIconTiers,
            _ => null
        };
        if (tiers == null) return fallback;

        int bestMinimum = 0;
        Sprite icon = fallback;
        foreach (var tier in tiers)
        {
            if (tier.icon && tier.minimumAmount <= amount && tier.minimumAmount > bestMinimum)
            {
                bestMinimum = tier.minimumAmount;
                icon = tier.icon;
            }
        }
        return icon;
    }

    private static void SetIcon(Image image, Sprite icon, Sprite fallback)
    {
        if (!image) return;
        image.sprite = icon ? icon : fallback;
        image.enabled = image.sprite != null;
    }

    public void OnClickFreeReward() => Claim(false);
    public void OnClickPremiumReward() => Claim(true);

    private void Claim(bool premium)
    {
        var manager = GoldenPathManager.Instance;
        var button = premium ? premiumRewardButton : freeRewardButton;
        if (!manager || !button || !button.interactable) return;
        if (premium && !manager.IsPremium)
        {
            openPassPurchase?.Invoke();
            return;
        }

        var visual = _rewardData;
        ClearError(premium);
        manager.ClaimReward(_level, premium, receipt =>
        {
            if (!this || !button) return;
            button.interactable = false;
            bool isCurrency = premium ? visual.premiumIsCurrency : visual.freeIsCurrency;
            if (isCurrency && CurrencyVFXManager.Instance)
            {
                CurrencyVFXManager.Instance.PlayCurrencyVFX(button.transform.position,
                    premium ? visual.premiumAmount : visual.freeAmount,
                    premium ? visual.premiumCurrencyType : visual.freeCurrencyType,
                    CurrencyVFXManager.AnimStyle.Burst);
            }
            else if (receipt?["ChestContents"] is JObject contents)
                showChestReward?.Invoke(contents, (string)receipt["Reward"]?["ChestType"]);
        }, error =>
        {
            if (!this || !isActiveAndEnabled) return;
            string message = error switch
            {
                "WalletLimit" => "ظرفیت کیف پول پر است",
                "AlreadyClaimed" => "دریافت شده",
                "SeasonSyncRequired" => "فصل هنوز همگام نشده",
                _ => "دوباره تلاش کنید"
            };
            SetError(premium, message);
            var routine = StartCoroutine(ResetError(premium));
            if (premium) premiumErrorRoutine = routine;
            else freeErrorRoutine = routine;
        });
    }

    private void SetError(bool premium, string message)
    {
        if (premium)
        {
            premiumError = message;
            if (premiumRewardAmountText) premiumRewardAmountText.text = message ?? _rewardData.premiumRewardText;
        }
        else
        {
            freeError = message;
            if (freeRewardAmountText) freeRewardAmountText.text = message ?? _rewardData.freeRewardText;
        }
    }

    private IEnumerator ResetError(bool premium)
    {
        yield return new WaitForSecondsRealtime(3f);
        SetError(premium, null);
    }

    private void ClearError(bool premium)
    {
        var routine = premium ? premiumErrorRoutine : freeErrorRoutine;
        if (routine != null) StopCoroutine(routine);
        SetError(premium, null);
    }

    private void OnDisable()
    {
        ClearError(false);
        ClearError(true);
    }
}
