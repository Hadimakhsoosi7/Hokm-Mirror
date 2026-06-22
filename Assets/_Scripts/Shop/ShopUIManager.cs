using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ShopUIManager : MonoBehaviour
{
    [Header("Shop Configuration")]
    [SerializeField] private ShopConfigSO shopConfig;

    [Header("UI References")]
    [SerializeField] private List<ProductSlotUI> productSlots;
    [SerializeField] private TMP_Text statusText;

    [Header("Popups & UI Feedback")]
    [SerializeField] private GameObject loadingOverlay;

    [SerializeField] private GameObject errorPopup;
    [SerializeField] private TMP_Text errorMessageText;
    [SerializeField] private Button closeErrorButton;

    [SerializeField] private GameObject successPopup;
    [SerializeField] private Button closeSuccessButton;

    [Header("Debug Tools")]
    [SerializeField] private Button clearStuckPurchasesButton;

    [Header("Booster Success UI")]
    [SerializeField] private GameObject boosterSuccessPanel;
    [SerializeField] private GameObject[] boosterObjectsToEnable;
    [SerializeField] private Button closeBoosterButton;

    void Start()
    {
        ShopManager.OnProductsLoaded += OnProductsLoaded;
        // 🔥 اضافه شدن لیسنر برای شنیدن خبر خریدهای موفق از همه جا (حتی پس‌زمینه)
        ShopManager.OnPurchaseCompleted += HandleGlobalPurchaseSuccess;

        if (closeBoosterButton != null)
            closeBoosterButton.onClick.AddListener(CloseBoosterPopup);

        if (boosterSuccessPanel)
            boosterSuccessPanel.SetActive(false);

        if (clearStuckPurchasesButton != null)
            clearStuckPurchasesButton.onClick.AddListener(OnClearStuckPurchasesClicked);

        if (closeErrorButton != null) closeErrorButton.onClick.AddListener(CloseErrorPopup);
        if (closeSuccessButton != null) closeSuccessButton.onClick.AddListener(CloseSuccessPopup);

        if (loadingOverlay) loadingOverlay.SetActive(false);
        if (errorPopup) errorPopup.SetActive(false);
        if (successPopup) successPopup.SetActive(false);

        InitializeSlots();
        RefreshShop();
    }

    void OnDestroy()
    {
        if (closeBoosterButton != null)
            closeBoosterButton.onClick.RemoveListener(CloseBoosterPopup);

        ShopManager.OnProductsLoaded -= OnProductsLoaded;
        // 🔥 حذف لیسنر برای جلوگیری از نشت حافظه (Memory Leak)
        ShopManager.OnPurchaseCompleted -= HandleGlobalPurchaseSuccess;

        if (clearStuckPurchasesButton != null) clearStuckPurchasesButton.onClick.RemoveListener(OnClearStuckPurchasesClicked);
        if (closeErrorButton != null) closeErrorButton.onClick.RemoveListener(CloseErrorPopup);
        if (closeSuccessButton != null) closeSuccessButton.onClick.RemoveListener(CloseSuccessPopup);
    }

    void OnEnable()
    {
        RefreshShop();
    }

    private void InitializeSlots()
    {
        if (shopConfig == null) return;

        foreach (var slot in productSlots)
        {
            slot.Initialize(shopConfig, OnBuyClicked);
        }
    }

    private void RefreshShop()
    {
        ShowLoading();

        ShopManager.LoadProducts((success, error) =>
        {
            HideLoading();
            if (!success)
            {
                ShowErrorPopup("Failed to load shop:\n" + error);
            }
        });
    }

    private void OnProductsLoaded(List<ShopManager.ShopProduct> products)
    {
        foreach (var product in products)
        {
            var matchingSlot = productSlots.Find(slot => slot.TargetProductId == product.productId);

            if (matchingSlot != null)
            {
                matchingSlot.UpdateServerData(product);
            }
        }
    }

    private void HandleGlobalPurchaseSuccess(ShopManager.PurchaseResult result)
    {
        if (result.success)
        {
            HideLoading();

            if (result.productId.StartsWith("booster_"))
            {
                ShowBoosterPopup();
            }

            var clickedSlot = productSlots.Find(slot => slot.TargetProductId == result.productId);
            Vector3 spawnPosition = clickedSlot != null ? clickedSlot.transform.position : new Vector3(Screen.width / 2f, Screen.height / 2f, 0);

            int cashReward = GetCashRewardAmount(result.productId);
            int coinReward = GetCoinRewardAmount(result.productId);
            bool hasVfxPlayed = false;

            if (cashReward > 0)
            {
                hasVfxPlayed = true;
                CurrencyVFXManager.Instance.PlayCurrencyVFX(
                    startScreenPos: spawnPosition,
                    actualAmount: cashReward,
                    type: CurrencyVFXManager.CurrencyType.Cash,
                    style: CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: () => RefreshShop()
                );
            }

            if (coinReward > 0)
            {
                hasVfxPlayed = true;
                CurrencyVFXManager.Instance.PlayCurrencyVFX(
                    startScreenPos: spawnPosition,
                    actualAmount: coinReward,
                    type: CurrencyVFXManager.CurrencyType.Coin,
                    style: CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: () => RefreshShop()
                );
            }

            if (!hasVfxPlayed) RefreshShop();
        }
    }

    private void OnBuyClicked(string productId)
    {
        ShowLoading();

        ShopManager.PurchaseProduct(productId, "", (result) =>
        {
            HideLoading();

            // 🔥 اینجا فقط ارورها رو هندل می‌کنیم، چون موفقیت‌ها در HandleGlobalPurchaseSuccess پخش میشن
            if (!result.success)
            {
                string userFriendlyError = GetUserFriendlyError(result.errorMessage);
                ShowErrorPopup(userFriendlyError);
            }
        });
    }

    private void ShowLoading()
    {
        if (loadingOverlay) loadingOverlay.SetActive(true);
    }

    private void HideLoading()
    {
        if (loadingOverlay) loadingOverlay.SetActive(false);
    }

    private void ShowErrorPopup(string message)
    {
        if (errorPopup == null) return;

        errorMessageText.text = message;
        errorPopup.SetActive(true);

        errorPopup.transform.localScale = Vector3.one * 0.95f;
        LeanTween.scale(errorPopup, Vector3.one, 0.2f).setEaseOutQuart();
    }

    private void CloseErrorPopup()
    {
        LeanTween.scale(errorPopup, Vector3.one * 0.95f, 0.15f).setEaseInQuart().setOnComplete(() =>
        {
            errorPopup.SetActive(false);
        });
    }

    private void ShowSuccessPopup()
    {
        if (successPopup == null) return;

        successPopup.SetActive(true);
        successPopup.transform.localScale = Vector3.one * 0.95f;
        LeanTween.scale(successPopup, Vector3.one, 0.2f).setEaseOutQuart();
    }

    private void CloseSuccessPopup()
    {
        LeanTween.scale(successPopup, Vector3.one * 0.95f, 0.15f).setEaseInQuart().setOnComplete(() =>
        {
            successPopup.SetActive(false);
        });
    }

    private void OnClearStuckPurchasesClicked()
    {
        SetStatus("در حال بررسی و بازیابی خریدهای معلق...");
        ShopManager.RecoverPendingPurchases();
    }

    private string GetUserFriendlyError(string rawError)
    {
        if (string.IsNullOrEmpty(rawError)) return "خطای ناشناخته‌ای رخ داد.";
        if (rawError.Contains("User canceled")) return "عملیات خرید لغو شد.";
        if (rawError.Contains("Billing not supported")) return "خرید درون‌برنامه‌ای روی دستگاه شما پشتیبانی نمی‌شود.";
        if (rawError.Contains("timeout")) return "ارتباط با سرور زمان‌بر شد. لطفاً اینترنت خود را بررسی کنید.";

        if (rawError.Contains("صبر کنید")) return rawError;

        return "خطا در انجام عملیات:\n" + rawError;
    }

    private int GetCashRewardAmount(string productId)
    {
        if (productId == "gem1") return 60;
        if (productId == "gem2") return 150;
        if (productId == "gem3") return 1200;
        if (productId == "gem4") return 60;
        if (productId == "gem5") return 150;
        if (productId == "gem6") return 1200;

        if (productId == "bundle1") return 10;
        if (productId == "bundle2") return 16;
        if (productId == "bundle3") return 5;

        if (productId == "booster_silver") return 3;
        if (productId == "booster_gold") return 10;

        return 0;
    }

    private int GetCoinRewardAmount(string productId)
    {
        if (productId == "bundle1") return 2000;
        if (productId == "bundle2") return 8000;
        if (productId == "bundle3") return 1500;

        return 0;
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        Debug.Log($"[ShopUI] {message}");
    }

    private void ShowBoosterPopup()
    {
        if (boosterSuccessPanel == null) return;

        // فعال کردن آبجکت‌های خاص داخل پنل
        if (boosterObjectsToEnable != null)
        {
            foreach (var obj in boosterObjectsToEnable)
            {
                if (obj != null) obj.SetActive(true);
            }
        }

        boosterSuccessPanel.SetActive(true);
        boosterSuccessPanel.transform.localScale = Vector3.one * 0.95f;
        LeanTween.scale(boosterSuccessPanel, Vector3.one, 0.2f).setEaseOutQuart();
    }

    private void CloseBoosterPopup()
    {
        if (boosterSuccessPanel == null) return;

        LeanTween.scale(boosterSuccessPanel, Vector3.one * 0.95f, 0.15f).setEaseInQuart().setOnComplete(() =>
        {
            boosterSuccessPanel.SetActive(false);

            if (boosterObjectsToEnable != null)
            {
                foreach (var obj in boosterObjectsToEnable)
                {
                    if (obj != null) obj.SetActive(false);
                }
            }
        });
    }
}