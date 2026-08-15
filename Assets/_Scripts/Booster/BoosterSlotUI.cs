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

    private float dynamicCashPrice = 0f;
    private float dynamicMultiplier = 1f;
    private float dynamicDuration = 0f;
    private bool isServerDataLoaded = false;

    private void OnEnable()
    {
        if (buyButton != null) buyButton.interactable = false;
        if (buyButtonText != null) buyButtonText.text = "در حال بارگذاری...";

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
            if (buyButtonText != null) buyButtonText.text = $"{hoursLeft} ساعت بعد";
        }
        else
        {
            buyButton.interactable = true;
            if (buyButtonText != null) buyButtonText.text = $"{dynamicCashPrice} اسکناس";
        }

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(OnBuyButtonClicked);
    }

    private void OnBuyButtonClicked()
    {
        buyButton.interactable = false;
        if (buyButtonText != null) buyButtonText.text = "کمی صبر کنید...";

        BoosterEconomyManager.BuyBoosterWithCash(targetProductId,
            onSuccess: () =>
            {
                Debug.Log($"[Booster] {targetProductId} Purchased Successfully!");
                RefreshUI();
            },
            onError: (errorMessage) =>
            {
                Debug.LogError($"[Booster] Purchase Failed: {errorMessage}");
                RefreshUI();
            });
    }

    private void SetRewardText()
    {
        if (rewardText == null || !isServerDataLoaded) return;

        rewardText.text = $"ضریب {dynamicMultiplier}\nمدت {dynamicDuration} ساعت";
    }
}