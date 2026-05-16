using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NotEnoughCurrencyManager : MonoBehaviour
{
    public static NotEnoughCurrencyManager Instance;

    private const int COIN_PER_CASH = 600; // نرخ تبدیل: هر 1 کش = 600 سکه

    [Header("Pay With Cash Panel (Coin Shortage)")]
    [SerializeField] private GameObject payWithCashPanel;
    [SerializeField] private TextMeshProUGUI payWithCashTitle;
    [SerializeField] private TextMeshProUGUI payWithCashMessage;
    [SerializeField] private Button confirmPayWithCashButton; // دکمه تایید پرداخت با کش

    [Header("Go To Store Panel (Both Empty)")]
    [SerializeField] private GameObject goToStorePanel;
    [SerializeField] private TextMeshProUGUI goToStoreTitle;
    [SerializeField] private TextMeshProUGUI goToStoreMessage;

    [Header("Cash Panel (Direct Cash Shortage)")]
    [SerializeField] private GameObject cashPanel;
    [SerializeField] private TextMeshProUGUI cashPanelTitle;
    [SerializeField] private TextMeshProUGUI cashPanelMessage;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        // غیرفعال کردن همه پنل‌ها در ابتدا
        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
        if (cashPanel != null) cashPanel.SetActive(false);
    }

    // --- منطق اصلی چک کردن سکه و اسکناس ---

    /// <summary>
    /// بررسی می‌کند که آیا کاربر سکه دارد یا خیر. اگر نداشت، چک می‌کند کش دارد یا خیر.
    /// </summary>
    /// <param name="requiredCoins">تعداد کل سکه مورد نیاز برای خرید</param>
    /// <param name="onPayWithCashConfirmed">کال‌بکی که اگر کاربر تایید کرد با کش پرداخت کند، اجرا می‌شود</param>
    public void HandleCoinShortage(int requiredCoins, Action<int> onPayWithCashConfirmed)
    {
        int currentCoins = CurrencyManager.Coin;
        int shortage = requiredCoins - currentCoins;

        if (shortage <= 0) return; // موجودی کافی است، اصلا نیازی به این پنل نبود!

        // محاسبه کش مورد نیاز (با رند کردن به بالا. مثلا اگر 650 سکه کم داشت، میشه 2 کش)
        int requiredCash = Mathf.CeilToInt((float)shortage / COIN_PER_CASH);
        int currentCash = CurrencyManager.Cash;

        if (currentCash >= requiredCash)
        {
            // کش کافی دارد -> نمایش پنل تبدیل
            ShowPayWithCashPanel(requiredCash, shortage, onPayWithCashConfirmed);
        }
        else
        {
            // کش هم ندارد -> نمایش پنل فروشگاه
            ShowGoToStorePanel();
        }
    }

    // --- توابع باز کردن پنل‌ها ---

    private void ShowPayWithCashPanel(int requiredCash, int coinShortage, Action<int> onConfirm)
    {
        if (payWithCashTitle != null) payWithCashTitle.text = "سکه ناکافی!";
        if (payWithCashMessage != null)
            payWithCashMessage.text = $"شما {coinShortage} سکه کم دارید.\nآیا می‌خواهید با پرداخت {requiredCash} اسکناس (Cash) این مبلغ را جبران کنید؟";

        // تنظیم دکمه تایید
        if (confirmPayWithCashButton != null)
        {
            confirmPayWithCashButton.onClick.RemoveAllListeners();
            confirmPayWithCashButton.onClick.AddListener(() =>
            {
                onConfirm?.Invoke(requiredCash); // ارسال تعداد کش کسر شده به عنوان خروجی
                ClosePayWithCashPanel();
            });
        }

        if (payWithCashPanel != null) payWithCashPanel.SetActive(true);
    }

    public void ShowGoToStorePanel(string message = "سکه و اسکناس شما کافی نیست! برای ادامه باید از فروشگاه خرید کنید.", string title = "موجودی ناکافی")
    {
        if (goToStoreTitle != null) goToStoreTitle.text = title;
        if (goToStoreMessage != null) goToStoreMessage.text = message;

        if (goToStorePanel != null) goToStorePanel.SetActive(true);
    }

    public void ShowCashPanel(string message = "اسکناس (Cash) کافی نیست!", string title = "اخطار")
    {
        if (cashPanelTitle != null) cashPanelTitle.text = title;
        if (cashPanelMessage != null) cashPanelMessage.text = message;

        if (cashPanel != null) cashPanel.SetActive(true);
    }

    // --- توابع بستن پنل‌ها ---

    public void ClosePayWithCashPanel()
    {
        if (payWithCashPanel != null) payWithCashPanel.SetActive(false);
    }

    public void CloseGoToStorePanel()
    {
        if (goToStorePanel != null) goToStorePanel.SetActive(false);
    }

    public void CloseCashPanel()
    {
        if (cashPanel != null) cashPanel.SetActive(false);
    }
}