using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ProductSlotUI : MonoBehaviour
{
    [Header("Slot Configuration")]
    [SerializeField] private string targetProductId; // در Inspector ست می‌شود

    // پراپرتی برای دسترسی UIManager به آیدی
    public string TargetProductId => targetProductId;

    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI rewardText; // برای نمایش تعداد سکه/دلار
    public Image productIcon;
    public Image backgroundImage;
    public Button buyButton;
    public TextMeshProUGUI buyButtonText; // متن روی دکمه (قیمت یا Owned)

    private Action<string> onPurchaseRequested;

    public void Initialize(ShopConfigSO config, Action<string> purchaseCallback)
    {
        onPurchaseRequested = purchaseCallback;

        // خواندن اطلاعات ظاهری از SO
        var visualData = config.GetVisualData(targetProductId);
        if (visualData != null)
        {
            if (titleText != null) titleText.text = visualData.displayName;
            if (productIcon != null) productIcon.sprite = visualData.productIcon;
            if (backgroundImage != null && visualData.backgroundSprite != null)
                backgroundImage.sprite = visualData.backgroundSprite;
        }

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(() => onPurchaseRequested?.Invoke(targetProductId));
    }

    // ورودی به ShopProduct تغییر کرد تا با UIManager هماهنگ شود
    public void UpdateServerData(ShopManager.ShopProduct product)
    {
        // آپدیت متن جایزه بر اساس دیتای سرور (اصلاح نام متغیرها)
        string rewardStr = "";
        if (product.coinAmount > 0) rewardStr += $"{product.coinAmount} Coins\n";
        if (product.cashAmount > 0) rewardStr += $"{product.cashAmount} Cash";
        if (rewardText != null) rewardText.text = rewardStr;

        // تنظیم قیمت روی دکمه (استفاده از قیمت لوکال در صورت وجود)
        if (!product.isPurchased && buyButtonText != null)
        {
            buyButtonText.text = string.IsNullOrEmpty(product.localizedPrice) ? "Buy" : product.localizedPrice;
        }

        // مدیریت وضعیت دکمه
        SetPurchasedState(product.isPurchased);
    }

    // این متد جدا شد تا UIManager بتواند مستقیما بعد از خرید موفق آن را صدا بزند
    public void SetPurchasedState(bool isPurchased)
    {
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
