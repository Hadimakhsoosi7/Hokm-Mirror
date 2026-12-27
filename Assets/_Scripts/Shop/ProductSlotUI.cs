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
    [Tooltip("Size of the currency unit relative to the price number, in percent.")]
    [SerializeField, Range(50, 100)] private int priceUnitScale = 100;

    [Header("Extra Objects to Hide On Purchase")]
    [SerializeField] private GameObject[] extraObjectsToHide;

    private Action<string> onPurchaseRequested;
    private ScrollRect analyticsScroll;
    private RectTransform analyticsRect;
    private double visibleSince = -1;
    private bool impressionSent;
    private double nextVisibilityCheck;

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        visibleSince = -1;
        impressionSent = false;
    }

    private void LateUpdate()
    {
        if (!PlayerEngagementAnalytics.ShopActive)
        {
            visibleSince = -1;
            impressionSent = false;
            return;
        }
        if (!analyticsRect || !analyticsScroll) return;
        double now = Time.realtimeSinceStartupAsDouble;
        if (now < nextVisibilityCheck) return;
        nextVisibilityCheck = now + 0.25;
        var viewport = analyticsScroll.viewport ? analyticsScroll.viewport : analyticsScroll.transform as RectTransform;
        if (!viewport) return;
        Rect bounds = viewport.rect;
        Vector3 min = viewport.InverseTransformPoint(analyticsRect.TransformPoint(analyticsRect.rect.min));
        Vector3 max = viewport.InverseTransformPoint(analyticsRect.TransformPoint(analyticsRect.rect.max));
        float area = (max.x - min.x) * (max.y - min.y);
        float width = Mathf.Max(0, Mathf.Min(bounds.xMax, max.x) - Mathf.Max(bounds.xMin, min.x));
        float height = Mathf.Max(0, Mathf.Min(bounds.yMax, max.y) - Mathf.Max(bounds.yMin, min.y));
        if (area <= 0 || width * height < area * 0.5f)
        {
            visibleSince = -1;
            impressionSent = false;
            return;
        }
        if (visibleSince < 0) visibleSince = now;
        if (now - visibleSince >= 1) RecordImpression();
    }

    private void RecordImpression()
    {
        if (impressionSent || !PlayerEngagementAnalytics.ShopActive || string.IsNullOrEmpty(targetProductId)) return;
        impressionSent = true;
        PlayerEngagementAnalytics.ProductInteraction(targetProductId, false);
    }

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
                RecordImpression();
                PlayerEngagementAnalytics.ProductInteraction(targetProductId, true);
                onPurchaseRequested?.Invoke(targetProductId);
            });
        }
    }

    public void UpdateServerData(ShopManager.ShopProduct product)
    {
        // --- چک کردن باندل آغازین (کد قبلی خودت) ---
        if (targetProductId == "bundle2")
        {
            bool isAlreadyBought = product.isPurchased || ShopManager.IsOneTimeProductOwned(targetProductId);
            if (isAlreadyBought)
            {
                gameObject.SetActive(false);
                if (extraObjectsToHide != null)
                {
                    foreach (var obj in extraObjectsToHide)
                        if (obj != null) obj.SetActive(false);
                }
                return;
            }
        }

        if (targetProductId == "booster_bronze" || targetProductId == "booster_silver" || targetProductId == "booster_gold")
        {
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

                if (buyButton != null) buyButton.interactable = false;
                if (buyButtonText != null) buyButtonText.text = $"{hoursLeft} ساعت بعد";

                SetRewardText(product);
                return; 
            }
        }

        SetRewardText(product);

        if (!product.isPurchased && buyButtonText != null)
        {
            buyButtonText.text = string.IsNullOrEmpty(product.localizedPrice) ? "Buy" : FormatPrice(product.localizedPrice);
        }

        SetPurchasedState(product.isPurchased);
    }

    // "19,000 unit" with the unit drawn smaller than the number.
    private string FormatPrice(string price)
    {
        int unitStart = price.IndexOf(' ');
        if (unitStart <= 0) return price;

        // RTL shaping lays comma groups out right to left, so pass them reversed to read 19,000.
        string[] groups = price.Substring(0, unitStart).Split(',');
        Array.Reverse(groups);
        string number = string.Join(",", groups);

        // The space stays inside the tag, otherwise shaping moves it to the wrong side of the number.
        string unit = price.Substring(unitStart);
        return priceUnitScale >= 100 ? number + unit : $"{number}<size={priceUnitScale}%>{unit}</size>";
    }

    private void SetRewardText(ShopManager.ShopProduct product)
    {
        string rewardStr = "";
        if (product.coinAmount > 0) rewardStr += $"{product.coinAmount} Coins\n";
        if (product.cashAmount > 0) rewardStr += $"{product.cashAmount} Cash";
        if (rewardText != null) rewardText.text = rewardStr;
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

    private void OnEnable()
    {
        analyticsScroll = GetComponentInParent<ScrollRect>();
        analyticsRect = transform as RectTransform;
        visibleSince = -1;
        impressionSent = false;
        if (ShopManager.IsInitialized)
        {
            ShopManager.ShopProduct myProduct = ShopManager.Products.Find(p => p.productId == targetProductId);

            if (myProduct != null)
            {
                UpdateServerData(myProduct);
            }
        }
    }
}
