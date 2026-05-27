using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ProductSlotUI : MonoBehaviour
{
    [Header("Slot Configuration")]
    [SerializeField] private string targetProductId;

    public string TargetProductId => targetProductId;

    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI rewardText;
    public Image productIcon;
    public Image backgroundImage;
    public Button buyButton;
    public TextMeshProUGUI buyButtonText;

    [Header("Extra Objects to Hide On Purchase")]
    [SerializeField] private GameObject[] extraObjectsToHide;

    private Action<string> onPurchaseRequested;

    public void Initialize(ShopConfigSO config, Action<string> purchaseCallback)
    {
        onPurchaseRequested = purchaseCallback;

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

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() =>
            {
                onPurchaseRequested?.Invoke(targetProductId);
            });
        }
    }

    public void UpdateServerData(ShopManager.ShopProduct product)
    {
        if (targetProductId == "bundle2")
        {
            bool isAlreadyBought = product.isPurchased || Tetra.TetraServer.ClientFlexData["Inventory"]["AghazinBought"].asIntDef(0) == 1;

            if (isAlreadyBought)
            {
                gameObject.SetActive(false);

                if (extraObjectsToHide != null)
                {
                    foreach (var obj in extraObjectsToHide)
                    {
                        if (obj != null) obj.SetActive(false);
                    }
                }
                return;
            }
        }

        string rewardStr = "";
        if (product.coinAmount > 0) rewardStr += $"{product.coinAmount} Coins\n";
        if (product.cashAmount > 0) rewardStr += $"{product.cashAmount} Cash";
        if (rewardText != null) rewardText.text = rewardStr;

        if (!product.isPurchased && buyButtonText != null)
        {
            buyButtonText.text = string.IsNullOrEmpty(product.localizedPrice) ? "Buy" : product.localizedPrice;
        }

        SetPurchasedState(product.isPurchased);
    }

    public void SetPurchasedState(bool isPurchased)
    {
        if (buyButton == null) return;

        if (isPurchased)
        {
            buyButton.interactable = false;
            if (buyButtonText != null) buyButtonText.text = "Owned";
        }
        else
        {
            buyButton.interactable = true;
        }
    }
}