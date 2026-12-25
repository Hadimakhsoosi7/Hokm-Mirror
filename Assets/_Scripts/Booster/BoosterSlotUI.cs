using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class BoosterSlotUI : MonoBehaviour
{
    [Header("Slot Configuration")]
    [SerializeField] private string targetProductId;

    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI rewardText;
    public Image productIcon;
    public Image backgroundImage;
    public Button buyButton;
    public TextMeshProUGUI buyButtonText;

    [Header("Unavailable Look")]
    [SerializeField] private Image buyButtonBackground;
    [SerializeField] private GameObject priceIcon;
    [SerializeField] private Sprite unavailableSprite;

    private static readonly Color UnavailableTextColor = Color.white;
    private Sprite availableSprite;
    private Color availableTextColor;

    private float dynamicCashPrice = 0f;
    private float dynamicMultiplier = 1f;
    private float dynamicDuration = 0f;
    private bool isServerDataLoaded = false;

    private void OnEnable()
    {
        if (buyButton != null) buyButton.interactable = false;
        ShowUnavailable("در حال بارگذاری...");

        BoosterEconomyManager.FetchBoosterConfig((config) =>
        {
            if (config != null && config.ContainsKey(targetProductId))
            {
                dynamicCashPrice = config[targetProductId][0];
                dynamicMultiplier = config[targetProductId][1];
                dynamicDuration = config[targetProductId][2];
                isServerDataLoaded = true;
            }

            RefreshUI();
            SetRewardText();
        });
    }

    public void Initialize(ShopConfigSO config)
    {
        if (config != null)
        {
            var visualData = config.GetVisualData(targetProductId);
            if (visualData != null)
            {
                if (titleText != null) titleText.text = visualData.displayName;
                if (productIcon != null) productIcon.sprite = visualData.productIcon;
                if (backgroundImage != null && visualData.backgroundSprite != null)
                    backgroundImage.sprite = visualData.backgroundSprite;
            }
        }

        SetRewardText();
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (string.IsNullOrEmpty(targetProductId) || buyButton == null || !isServerDataLoaded) return;

        DateTime lastBuyTime = DateTime.MinValue;
        double cooldownHours = 0;

        if (targetProductId == "booster_bronze")
        {
            lastBuyTime = Tetra.TetraServer.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetimeDef(DateTime.MinValue);
            cooldownHours = 24;
        }
        else if (targetProductId == "booster_silver")
        {
            lastBuyTime = Tetra.TetraServer.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetimeDef(DateTime.MinValue);
            cooldownHours = 48;
        }
        else if (targetProductId == "booster_gold")
        {
            lastBuyTime = Tetra.TetraServer.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetimeDef(DateTime.MinValue);
            cooldownHours = 72;
        }

        double hoursElapsed = (DateTime.UtcNow - lastBuyTime).TotalHours;

        if (hoursElapsed < cooldownHours)
        {
            int hoursLeft = (int)Math.Ceiling(cooldownHours - hoursElapsed);
            buyButton.interactable = false;
            ShowUnavailable($"{hoursLeft} ساعت بعد");
        }
        else
        {
            buyButton.interactable = true;
            ShowPrice($"{dynamicCashPrice}");
        }

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(OnBuyButtonClicked);
    }

    private void Awake()
    {
        if (buyButtonBackground != null) availableSprite = buyButtonBackground.sprite;
        if (buyButtonText != null) availableTextColor = buyButtonText.color;
    }

    private void ShowPrice(string price) => SetButtonLook(price, true);

    private void ShowUnavailable(string message) => SetButtonLook(message, false);

    private void SetButtonLook(string label, bool available)
    {
        if (buyButtonText != null)
        {
            buyButtonText.text = label;
            buyButtonText.color = available ? availableTextColor : UnavailableTextColor;
        }

        // The currency icon only makes sense next to a price.
        if (priceIcon != null) priceIcon.SetActive(available);
        if (buyButtonBackground != null && unavailableSprite != null)
            buyButtonBackground.sprite = available ? availableSprite : unavailableSprite;
    }

    private void OnBuyButtonClicked()
    {
        if (!isServerDataLoaded) return;
        int requiredCash = Mathf.CeilToInt(dynamicCashPrice);
        if (CurrencyManager.Cash < dynamicCashPrice && NotEnoughCurrencyManager.Instance != null)
        {
            NotEnoughCurrencyManager.Instance.HandleCashShortage(requiredCash, CloseBoosterPopup);
            return;
        }

        buyButton.interactable = false;
        ShowUnavailable("کمی صبر کنید...");

        BoosterEconomyManager.BuyBoosterWithCash(targetProductId,
            onSuccess: () =>
            {
                if (this == null) return;
                GameLog.Log($"[Booster] {targetProductId} Purchased Successfully!");
                RefreshUI();
            },
            onError: (errorMessage) =>
            {
                if (this == null) return;
                RefreshUI();
                bool cashShortage = !string.IsNullOrEmpty(errorMessage) &&
                    ((errorMessage.Contains("اسکناس") && errorMessage.Contains("کافی")) ||
                     errorMessage.IndexOf("InsufficientCash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     errorMessage.IndexOf("Insufficient cash", StringComparison.OrdinalIgnoreCase) >= 0);
                if (cashShortage && NotEnoughCurrencyManager.Instance != null)
                {
                    NotEnoughCurrencyManager.Instance.HandleCashShortage(requiredCash, CloseBoosterPopup, true);
                }
                else
                {
                    Debug.LogError($"[Booster] Purchase Failed: {errorMessage}");
                }
            });
    }

    private void CloseBoosterPopup()
    {
        if (this == null) return;
        for (Transform parent = transform.parent; parent != null; parent = parent.parent)
        {
            if (parent.name != "BoosterStatusPanel") continue;
            AutoPanelAnimator.ClosePopup(parent.gameObject);
            break;
        }
    }

    private void SetRewardText()
    {
        if (rewardText == null || !isServerDataLoaded) return;

        rewardText.text = $"ضریب {dynamicMultiplier}\nمدت {dynamicDuration} ساعت";
    }
}
