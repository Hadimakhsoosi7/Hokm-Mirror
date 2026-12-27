using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class NotEnoughCurrencyManager : MonoBehaviour
{
    public static NotEnoughCurrencyManager Instance;

    private const int COIN_PER_CASH = 600;

    [Header("Panel 1: Pay With Cash (Coin Shortage)")]
    [SerializeField] private GameObject payWithCashPanel;
    [SerializeField] private TMP_Text payWithCashTitleText;
    [SerializeField] private TextMeshProUGUI coinShortageText;
    [SerializeField] private TextMeshProUGUI cashCostText;
    [SerializeField] private Button confirmPayWithCashButton;
    private bool paymentTitleOverridden;
    private string originalPaymentTitle;
    private readonly List<MonoBehaviour> suspendedTitleComponents = new List<MonoBehaviour>();

    private void Update()
    {
        if (paymentTitleOverridden && (!payWithCashPanel || !payWithCashPanel.activeInHierarchy))
        {
            RestorePaymentTitle();
        }
    }

    private void OnDisable()
    {
        RestorePaymentTitle();
    }

    private void SetPaymentTitle(string title)
    {
        RestorePaymentTitle();
        if (title == null || !payWithCashTitleText) return;
        originalPaymentTitle = payWithCashTitleText is RTLTMPro.RTLTextMeshPro rtl ? rtl.OriginalText : payWithCashTitleText.text;
        foreach (var component in payWithCashTitleText.GetComponents<MonoBehaviour>())
        {
            if (component == payWithCashTitleText || !component.enabled) continue;
            suspendedTitleComponents.Add(component);
            component.enabled = false;
        }
        paymentTitleOverridden = true;
        WritePaymentTitle(title);
    }

    private void WritePaymentTitle(string title)
    {
        if (!payWithCashTitleText) return;
        if (payWithCashTitleText is RTLTMPro.RTLTextMeshPro rtl) { rtl.text = title; rtl.UpdateText(); }
        else payWithCashTitleText.text = title;
    }

    private void RestorePaymentTitle()
    {
        if (!paymentTitleOverridden) return;
        paymentTitleOverridden = false;
        WritePaymentTitle(originalPaymentTitle);
        foreach (var component in suspendedTitleComponents) if (component) component.enabled = true;
        suspendedTitleComponents.Clear();
    }

    [Header("Panel 2: Go To Store (Not Enough Cash)")]
    [SerializeField] private GameObject goToStorePanel;
    [SerializeField] private Button openStoreButton;

    [Header("Panels to Close On Store Panel")]
    [Tooltip("پنل‌هایی که فقط وقتی اخطار رفتن به فروشگاه باز میشه، باید بسته بشن")]
    [SerializeField] private List<GameObject> panelsToCloseOnStorePanel; 

    [Header("Panels to Close Automatically")]
    [Tooltip("هر پنلی که این تو بندازی، موقع باز شدن اخطار کمبود پول، خودکار بسته میشه (مثل پنل آواتارها)")]
    [SerializeField] private List<GameObject> panelsToCloseOnPopup; // <--- این لیست اضافه شد

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
    }

    public void HandleCoinShortage(int requiredCoins, Action<int> onPayWithCashConfirmed, Action onGoToStoreClicked,
        int? confirmedCoinBalance = null, int? confirmedCashBalance = null)
    {
        int currentCoins = confirmedCoinBalance ?? CurrencyManager.Coin;
        int shortage = requiredCoins - currentCoins;
        GameLog.Log("[CurrencyPopup] requested=" + requiredCoins + " coin=" + currentCoins +
            " cash=" + (confirmedCashBalance ?? CurrencyManager.Cash) + " shortage=" + shortage);

        if (shortage <= 0) return;

        CloseRegisteredPanels(); // <--- پنل‌های ثبت شده (مثل آواتار) رو می‌بندیم

        int requiredCash = Mathf.CeilToInt((float)shortage / COIN_PER_CASH);
        int currentCash = confirmedCashBalance ?? CurrencyManager.Cash;

        if (currentCash >= requiredCash)
        {
            ShowPayWithCashPanel(requiredCash, shortage, onPayWithCashConfirmed);
        }
        else
        {
            ShowGoToStorePanel(onGoToStoreClicked);
        }
    }

    public void HandleCashShortage(int requiredCash, Action onGoToStoreClicked, bool serverConfirmedShortage = false)
    {
        int currentCash = CurrencyManager.Cash;
        // A server rejection can arrive before the local wallet has synchronized.
        if (!serverConfirmedShortage && currentCash >= requiredCash) return;

        CloseRegisteredPanels(); // <--- پنل‌های ثبت شده (مثل آواتار) رو می‌بندیم

        ShowGoToStorePanel(onGoToStoreClicked);
    }

    // متد جدید برای بستن پنل‌های مزاحم
    private void CloseRegisteredPanels()
    {
        if (panelsToCloseOnPopup == null || panelsToCloseOnPopup.Count == 0) return;

        foreach (var pnl in panelsToCloseOnPopup)
        {
            if (pnl != null && pnl.activeSelf)
            {
                AutoPanelAnimator animator = pnl.GetComponent<AutoPanelAnimator>();
                if (animator != null)
                {
                    animator.ClosePanel();
                }
                else
                {
                    pnl.SetActive(false);
                }
            }
        }
    }

    public bool ConfirmCashPayment(int requiredCash, string description, Action onConfirm, string title = null)
    {
        if (requiredCash <= 0 || payWithCashPanel == null || confirmPayWithCashButton == null) return false;
        if (!CurrencyManager.HasEnoughCash(requiredCash))
        {
            HandleCashShortage(requiredCash, null);
            return false;
        }

        // Reuse the scene's payment popup without closing the caller.
        ShowPayWithCashPanel(requiredCash, 0, _ => onConfirm?.Invoke(), description, title);
        return true;
    }

    private void ShowPayWithCashPanel(int requiredCash, int coinShortage, Action<int> onConfirm, string description = null, string title = null)
    {
        SetPaymentTitle(title);
        if (coinShortageText != null)
            coinShortageText.text = description ?? $"{coinShortage} سکه کم داری!";

        if (cashCostText != null) cashCostText.text = requiredCash.ToString();

        if (confirmPayWithCashButton != null)
        {
            bool submitted = false;
            confirmPayWithCashButton.interactable = true;
            confirmPayWithCashButton.onClick.RemoveAllListeners();
            confirmPayWithCashButton.onClick.AddListener(() =>
            {
                if (submitted) return;
                submitted = true;
                confirmPayWithCashButton.interactable = false;
                onConfirm?.Invoke(requiredCash);
                ClosePayWithCashPanel();
            });
        }

        if (payWithCashPanel != null) AutoPanelAnimator.OpenPopup(payWithCashPanel);
        else Debug.LogError("[CurrencyPopup] PayWithCashPanel reference is missing.", this);
    }

    private void ShowGoToStorePanel(Action onGoToStoreClicked)
    {
        if (panelsToCloseOnStorePanel != null && panelsToCloseOnStorePanel.Count > 0)
        {
            foreach (var pnl in panelsToCloseOnStorePanel)
            {
                if (pnl != null && pnl.activeSelf)
                {
                    AutoPanelAnimator animator = pnl.GetComponent<AutoPanelAnimator>();
                    if (animator != null)
                    {
                        animator.ClosePanel();
                    }
                    else
                    {
                        pnl.SetActive(false);
                    }
                }
            }
        }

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

        if (goToStorePanel != null) AutoPanelAnimator.OpenPopup(goToStorePanel);
        else Debug.LogError("[CurrencyPopup] GoToStorePanel reference is missing.", this);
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
                AutoPanelAnimator.ClosePopup(payWithCashPanel);
            }
            if (!payWithCashPanel.activeInHierarchy)
            {
                RestorePaymentTitle();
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
                AutoPanelAnimator.ClosePopup(goToStorePanel);
            }
        }
    }

    public void ShowStoreConfirmation(int coinAmount, int cashCost, Action onConfirm, Action onGoToStoreClicked)
    {
        int currentCash = CurrencyManager.Cash;

        CloseRegisteredPanels(); // <--- اینجا هم پنل‌های مزاحم رو می‌بندیم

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
