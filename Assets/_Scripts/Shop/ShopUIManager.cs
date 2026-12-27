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

    [Header("Booster Status Link")]
    [SerializeField] private BoosterStatusUI boosterStatusUI;

    void Start()
    {
        ShopManager.OnProductsLoaded += OnProductsLoaded;
        ShopManager.OnPurchaseCompleted += HandleGlobalPurchaseSuccess;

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
        ShopManager.OnProductsLoaded -= OnProductsLoaded;
        ShopManager.OnPurchaseCompleted -= HandleGlobalPurchaseSuccess;

        if (clearStuckPurchasesButton != null) clearStuckPurchasesButton.onClick.RemoveListener(OnClearStuckPurchasesClicked);
        if (closeErrorButton != null) closeErrorButton.onClick.RemoveListener(CloseErrorPopup);
        if (closeSuccessButton != null) closeSuccessButton.onClick.RemoveListener(CloseSuccessPopup);
    }

    void OnEnable()
    {
        FooterMenu.TabChanged += SyncShop;
        SyncShop();
        RefreshShop();
    }

    private void SyncShop()
    {
        if (FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab == 0)
            PlayerEngagementAnalytics.OpenShop();
        else
            PlayerEngagementAnalytics.EndShop("close");
    }

    private void OnDisable()
    {
        FooterMenu.TabChanged -= SyncShop;
        PlayerEngagementAnalytics.EndShop("close");
    }

    private void InitializeSlots()
    {
        if (shopConfig == null) return;

        if (productSlots == null) return;

        foreach (var slot in productSlots)
        {
            if (slot == null) continue;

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
        if (productSlots == null || products == null) return;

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

            // 🔥 وقتی خرید موفق بود، به جای ساخت پنل تکراری، همون پنل اصلی رو باز می‌کنیم
            if (result.productId.StartsWith("booster_"))
            {
                if (boosterStatusUI != null)
                {
                    boosterStatusUI.OpenPopup();
                }
            }

            // Cash/coin packs: show the purchase panel; its claim button flies the reward to the header.
            else if (GetCashRewardAmount(result.productId) > 0 || GetCoinRewardAmount(result.productId) > 0)
            {
                int cash = GetCashRewardAmount(result.productId);
                int coin = GetCoinRewardAmount(result.productId);

                // The header hides the reward from the refreshed balance, so wait for that balance first.
                CurrencyManager.Refresh(() =>
                {
                    bool shown = PurchaseRewardPanelUI.EnqueueLocal(cash, coin);
                    if (this == null) return;
                    if (shown) RefreshShop();
                    else PlayPurchaseVfx(result);
                });
                return;
            }

            PlayPurchaseVfx(result);
        }
    }

    private void PlayPurchaseVfx(ShopManager.PurchaseResult result)
    {
        {
            var clickedSlot = productSlots?.Find(slot => slot != null && slot.TargetProductId == result.productId);
            Vector3 spawnPosition = clickedSlot != null ? clickedSlot.transform.position : new Vector3(Screen.width / 2f, Screen.height / 2f, 0);

            int cashReward = GetCashRewardAmount(result.productId);
            int coinReward = GetCoinRewardAmount(result.productId);
            bool hasVfxPlayed = false;
            CurrencyUI currencyUI = FindObjectOfType<CurrencyUI>();

            if (cashReward > 0)
            {
                hasVfxPlayed = true;
                if (CurrencyVFXManager.Instance != null)
                {
                    currencyUI?.PrepareCashReward(CurrencyManager.Cash, cashReward);
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(
                        startScreenPos: spawnPosition,
                        actualAmount: cashReward,
                        type: CurrencyVFXManager.CurrencyType.Cash,
                        style: CurrencyVFXManager.AnimStyle.Burst,
                        onAllTokensReached: () => RefreshShop(),
                        onProgress: progress => currencyUI?.SetCashRewardProgress(progress)
                    );
                }
                else
                {
                    RefreshShop(); 
                }
            }

            if (coinReward > 0)
            {
                hasVfxPlayed = true;
                if (CurrencyVFXManager.Instance != null)
                {
                    currencyUI?.PrepareMatchCoinReward(CurrencyManager.Coin, coinReward);
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(
                        startScreenPos: spawnPosition,
                        actualAmount: coinReward,
                        type: CurrencyVFXManager.CurrencyType.Coin,
                        style: CurrencyVFXManager.AnimStyle.Burst,
                        onAllTokensReached: () => RefreshShop(),
                        onProgress: progress => currencyUI?.SetMatchCoinRewardProgress(progress)
                    );
                }
                else
                {
                    RefreshShop(); 
                }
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

    internal static int GetCashRewardAmount(string productId)
    {
        if (productId == "gem1") return 15;
        if (productId == "gem2") return 35;
        if (productId == "gem3") return 80;
        if (productId == "gem4") return 180;
        if (productId == "gem5") return 400;
        if (productId == "gem6") return 900;

        if (productId == "bundle1") return 10;
        if (productId == "bundle2") return 20;
        if (productId == "bundle3") return 25;

        if (productId == "booster_silver") return 3;
        if (productId == "booster_gold") return 10;

        return 0;
    }

    internal static int GetCoinRewardAmount(string productId)
    {
        if (productId == "bundle1") return 2000;
        if (productId == "bundle2") return 10000;
        if (productId == "bundle3") return 5000;

        return 0;
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        GameLog.Log($"[ShopUI] {message}");
    }
}
