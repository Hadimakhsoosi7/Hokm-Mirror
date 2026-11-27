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
        _rewardData = visualData; // ذخیره اطلاعات برای استفاده موقع کلیک

        if (levelNumberText != null)
            levelNumberText.text = level.ToString();

        bool isUnlocked = currentLevel >= level;
        bool isCurrentBoundary = (currentLevel == level);

        if (highlightLine != null) highlightLine.SetActive(isCurrentBoundary);
        if (normalLine != null) normalLine.SetActive(!isCurrentBoundary);
        if (darkOverlay != null) darkOverlay.SetActive(!isUnlocked);

        SetIcon(freeRewardImage, visualData.freeRewardIcon, useLegacyIcons ? defaultFreeIcon : null);

        if (freeRewardAmountText != null)
            freeRewardAmountText.text = freeError ?? visualData.freeRewardText;

        SetIcon(premiumRewardImage, visualData.premiumRewardIcon, useLegacyIcons ? defaultPremiumIcon : null);

        if (premiumRewardAmountText != null)
            premiumRewardAmountText.text = premiumError ?? visualData.premiumRewardText;

        if (freeCheckmark != null) freeCheckmark.SetActive(freeClaimed);
        if (freeRewardButton != null)
            freeRewardButton.interactable = canClaim && isUnlocked && !freeClaimed;

        if (premiumCheckmark != null) premiumCheckmark.SetActive(premiumClaimed);
        if (premiumLockIcon != null) premiumLockIcon.SetActive(!hasGoldenPass);

        if (premiumRewardButton != null)
            premiumRewardButton.interactable = canClaim && (!hasGoldenPass || (isUnlocked && !premiumClaimed));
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
