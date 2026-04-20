using RTLTMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProductItemUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private RTLTextMeshPro priceText;
    [SerializeField] private Button buyButton;

    public string ProductId { get; private set; }
    private ShopManager.ShopProduct currentProduct;
    private System.Action<ShopManager.ShopProduct> onBuyClicked;

    public void Setup(ShopManager.ShopProduct product, System.Action<ShopManager.ShopProduct> buyCallback)
    {
        currentProduct = product;
        ProductId = product.productId;
        onBuyClicked = buyCallback;

        string price = ShopManager.GetLocalizedPrice(product.productId);

        if (priceText != null)
            priceText.text = price;

        if (buyButton != null)
        {
            buyButton.onClick.AddListener(OnBuyClicked);
            buyButton.interactable = !product.isPurchased;
        }
    }

    private void OnBuyClicked()
    {
        onBuyClicked?.Invoke(currentProduct);
    }

    public void UpdatePurchasedState(bool isPurchased)
    {
        if (buyButton != null)
            buyButton.interactable = !isPurchased;

        if (isPurchased && priceText != null)
            priceText.text = "Owned";
    }

    void OnDestroy()
    {
        if (buyButton != null)
            buyButton.onClick.RemoveListener(OnBuyClicked);
    }
}