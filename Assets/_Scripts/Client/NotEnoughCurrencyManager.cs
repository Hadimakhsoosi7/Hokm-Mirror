using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NotEnoughCurrencyManager : MonoBehaviour
{
    public static NotEnoughCurrencyManager Instance;

    private const int COIN_PER_CASH = 600;

    [Header("Panel 1: Pay With Cash (Coin Shortage)")]
    [SerializeField] private GameObject payWithCashPanel;
    [SerializeField] private TextMeshProUGUI coinShortageText;
    [SerializeField] private TextMeshProUGUI cashCostText;
    [SerializeField] private Button confirmPayWithCashButton;

    [Header("Panel 2: Go To Store (Not Enough Cash)")]
    [SerializeField] private GameObject goToStorePanel;
    [SerializeField] private Button openStoreButton;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
    }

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
        if (payWithCashPanel != null)
        {
            AutoPanelAnimator animator = payWithCashPanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                payWithCashPanel.SetActive(false);
            }
        }
    }

    public void CloseGoToStorePanel()
    {
        if (goToStorePanel != null)
        {
            AutoPanelAnimator animator = goToStorePanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                goToStorePanel.SetActive(false);
            }
        }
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