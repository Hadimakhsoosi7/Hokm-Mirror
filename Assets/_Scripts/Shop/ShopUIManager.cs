using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopUIManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Transform productsContainer;
    [SerializeField] private ProductItemUI productItemPrefab;
    [SerializeField] private Text statusText;

    private List<ProductItemUI> productItems = new List<ProductItemUI>();

    void Start()
    {
        ShopManager.OnProductsLoaded += OnProductsLoaded;
        RefreshShop();
    }

    void OnDestroy()
    {
        ShopManager.OnProductsLoaded -= OnProductsLoaded;
    }

    void OnEnable()
    {
        RefreshShop();
    }

    private void RefreshShop()
    {
        SetStatus("Loading products...");

        ShopManager.LoadProducts((success, error) =>  // تغییر اینجا - اضافه شدن error
        {
            if (!success)
            {
                SetStatus($"Failed: {error}");
            }
        });
    }

    private void OnProductsLoaded(List<ShopManager.ShopProduct> products)
    {
        foreach (var item in productItems)
        {
            Destroy(item.gameObject);
        }
        productItems.Clear();

        foreach (var product in products)
        {
            ProductItemUI item = Instantiate(productItemPrefab, productsContainer);
            item.Setup(product, OnBuyClicked);
            productItems.Add(item);
        }

        SetStatus("");
    }

    private void OnBuyClicked(ShopManager.ShopProduct product)
    {
        SetStatus($"Buying {product.productId}...");

        ShopManager.PurchaseProduct(product.productId, "", (result) =>
        {
            if (result.success)
            {
                SetStatus($"Purchase successful!");
                var item = productItems.Find(p => p.ProductId == result.productId);
                item?.UpdatePurchasedState(true);
            }
            else
            {
                SetStatus($"Purchase failed: {result.errorMessage}");
            }
        });
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        Debug.Log($"[ShopUI] {message}");
    }
}