using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopUIManager : MonoBehaviour
{
    [Header("Shop Configuration")]
    [Tooltip("اسکریپتیبل آبجکت حاوی اطلاعات ظاهری محصولات")]
    [SerializeField] private ShopConfigSO shopConfig;

    [Header("UI References")]
    [Tooltip("لیست تمام جایگاه‌های (اسلات‌های) از پیش چیده شده در صفحه")]
    [SerializeField] private List<ProductSlotUI> productSlots;
    [SerializeField] private Text statusText;

    void Start()
    {
        ShopManager.OnProductsLoaded += OnProductsLoaded;

        // مرحله اول: مقداردهی اولیه ظاهر اسلات‌ها از روی Scriptable Object
        InitializeSlots();

        // مرحله دوم: دریافت اطلاعات اقتصادی و وضعیت خرید از سرور
        RefreshShop();
    }

    void OnDestroy()
    {
        ShopManager.OnProductsLoaded -= OnProductsLoaded;
    }

    void OnEnable()
    {
        // در صورت فعال شدن مجدد صفحه فروشگاه، فقط دیتا را از سرور بروز می‌کنیم
        RefreshShop();
    }

    private void InitializeSlots()
    {
        if (shopConfig == null)
        {
            Debug.LogError("ShopConfigSO is not assigned!");
            return;
        }

        foreach (var slot in productSlots)
        {
            // مقداردهی ظاهر و اتصال دکمه خرید به متد OnBuyClicked در همین کلاس
            slot.Initialize(shopConfig, OnBuyClicked);
        }
    }

    private void RefreshShop()
    {
        SetStatus("Loading products from server...");

        ShopManager.LoadProducts((success, error) =>
        {
            if (!success)
            {
                SetStatus($"Failed: {error}");
            }
        });
    }

    // این متد وقتی سرور اطلاعات را برگرداند صدا زده می‌شود
    private void OnProductsLoaded(List<ShopManager.ShopProduct> products)
    {
        foreach (var product in products)
        {
            // پیدا کردن اسلات مربوط به این محصول
            var matchingSlot = productSlots.Find(slot => slot.TargetProductId == product.productId);

            if (matchingSlot != null)
            {
                // مرحله سوم: بروزرسانی اسلات با قیمت واقعی، جایزه و وضعیت خرید
                matchingSlot.UpdateServerData(product);
            }
            else
            {
                Debug.LogWarning($"Product {product.productId} received from server, but no UI Slot found for it!");
            }
        }

        SetStatus(""); // پاک کردن پیام لودینگ
    }

    private void OnBuyClicked(string productId)
    {
        SetStatus($"Buying {productId}...");

        ShopManager.PurchaseProduct(productId, "", (result) =>
        {
            if (result.success)
            {
                SetStatus($"Purchase successful!");

                // پیدا کردن اسلاتی که خریدش موفق بوده و آپدیت کردن آن (مثلا غیرفعال کردن دکمه)
                var slot = productSlots.Find(p => p.TargetProductId == result.productId);
                slot?.SetPurchasedState(true);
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
