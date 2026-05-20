using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NotEnoughCurrencyManager : MonoBehaviour
{
    public static NotEnoughCurrencyManager Instance;

    private const int COIN_PER_CASH = 600; // نرخ تبدیل: هر 1 کش = 600 سکه

    [Header("Panel 1: Pay With Cash (Coin Shortage)")]
    [SerializeField] private GameObject payWithCashPanel;
    [SerializeField] private TextMeshProUGUI coinShortageText; // متنی که وسط پنل میگه مثلا "1252 سکه؟"
    [SerializeField] private TextMeshProUGUI cashCostText; // عدد کش روی دکمه سبز رنگ
    [SerializeField] private Button confirmPayWithCashButton; // دکمه سبز رنگ برای تایید

    [Header("Panel 2: Go To Store (Not Enough Cash)")]
    [SerializeField] private GameObject goToStorePanel;
    [SerializeField] private Button openStoreButton; // دکمه "خرید اسکناس"

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        // غیرفعال کردن پنل‌ها در ابتدا
        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
    }

    // --- منطق اصلی چک کردن سکه و اسکناس ---

    /// <summary>
    /// بررسی می‌کند که آیا کاربر سکه دارد یا خیر. اگر نداشت، چک می‌کند کش دارد یا خیر.
    /// </summary>
    /// <param name="requiredCoins">تعداد کل سکه مورد نیاز برای خرید</param>
    /// <param name="onPayWithCashConfirmed">کال‌بکی که اگر کاربر تایید کرد با کش پرداخت کند، اجرا می‌شود</param>
    /// <param name="onGoToStoreClicked">کال‌بکی که اگر کاربر دکمه خرید اسکناس رو زد، اجرا میشه تا فروشگاه باز بشه</param>
    public void HandleCoinShortage(int requiredCoins, Action<int> onPayWithCashConfirmed, Action onGoToStoreClicked)
    {
        int currentCoins = CurrencyManager.Coin;
        int shortage = requiredCoins - currentCoins;

        if (shortage <= 0) return; 

        int requiredCash = Mathf.CeilToInt((float)shortage / COIN_PER_CASH);
        int currentCash = CurrencyManager.Cash;

        if (currentCash >= requiredCash)
        {
            ShowPayWithCashPanel(requiredCash, shortage, onPayWithCashConfirmed);
        }
        else
        {
            ShowGoToStorePanel(onGoToStoreClicked);
        }
    }

    public void HandleCashShortage(int requiredCash, Action onGoToStoreClicked)
    {
        int currentCash = CurrencyManager.Cash;
        if (currentCash >= requiredCash) return;

        ShowGoToStorePanel(onGoToStoreClicked);
    }

    // --- توابع باز کردن پنل‌ها ---

    private void ShowPayWithCashPanel(int requiredCash, int coinShortage, Action<int> onConfirm)
    {
        if (coinShortageText != null)
            coinShortageText.text = $"{coinShortage} سکه؟";

        if (cashCostText != null)
            cashCostText.text = requiredCash.ToString();

        if (confirmPayWithCashButton != null)
        {
            confirmPayWithCashButton.onClick.RemoveAllListeners();
            confirmPayWithCashButton.onClick.AddListener(() =>
            {
                onConfirm?.Invoke(requiredCash);
                ClosePayWithCashPanel();
            });
        }

        if (payWithCashPanel != null) payWithCashPanel.SetActive(true);
    }

    private void ShowGoToStorePanel(Action onGoToStoreClicked)
    {
        if (openStoreButton != null)
        {
            openStoreButton.onClick.RemoveAllListeners();
            openStoreButton.onClick.AddListener(() =>
            {
                onGoToStoreClicked?.Invoke();

                if (FooterMenu.Instance != null)
                {
                    FooterMenu.Instance.OnShopClicked();
                }

                CloseGoToStorePanel();
            });
        }

        if (goToStorePanel != null) goToStorePanel.SetActive(true);
    }

    public void ClosePayWithCashPanel()
    {
        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
    }

    public void CloseGoToStorePanel()
    {
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
    }

    public void ShowStoreConfirmation(int coinAmount, int cashCost, Action onConfirm, Action onGoToStoreClicked)
    {
        int currentCash = CurrencyManager.Cash;

        if (currentCash >= cashCost)
        {
            ShowPayWithCashPanel(cashCost, coinAmount, (cash) =>
            {
                onConfirm?.Invoke();
            });
        }
        else
        {
            ShowGoToStorePanel(onGoToStoreClicked);
        }
    }
}