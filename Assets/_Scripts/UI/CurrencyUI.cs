using UnityEngine;
using TMPro;
using Tetra;

public class CurrencyUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private TextMeshProUGUI cashText;

    [Header("Daily Reward")]
    [SerializeField] private DailyRewardUI dailyRewardUI;

    private int currentDisplayedCoins = -1;
    private int currentDisplayedCash = -1;

    private void OnEnable()
    {
        CurrencyManager.OnCoinChanged += UpdateCoinUI;
        CurrencyManager.OnCashChanged += UpdateCashUI;

        CurrencyManager.Init();

        CurrencyManager.Refresh(() =>
        {
            InitializeDailyReward();
        });
    }

    private void OnDisable()
    {
        CurrencyManager.OnCoinChanged -= UpdateCoinUI;
        CurrencyManager.OnCashChanged -= UpdateCashUI;

        if (DailyRewardManager.Instance != null)
        {
            DailyRewardManager.Instance.OnRewardAvailable -= OnDailyRewardAvailable;
        }
    }

    private void InitializeDailyReward()
    {
        if (DailyRewardManager.Instance == null) return;

        DailyRewardManager.Instance.OnRewardAvailable -= OnDailyRewardAvailable;
        DailyRewardManager.Instance.OnRewardAvailable += OnDailyRewardAvailable;

        DailyRewardManager.Instance.Initialize();
    }

    private void OnDailyRewardAvailable()
    {
        if (dailyRewardUI != null)
            dailyRewardUI.TryAutoOpen();
    }

    public void OpenDailyRewardManual()
    {
        if (dailyRewardUI != null)
            dailyRewardUI.TryAutoOpen();
    }

    private void UpdateCoinUI(int amount)
    {
        if (coinText == null) return;

        // اگر بازی تازه اجرا شده یا پول خرج شده (عدد کم شده) -> فورا آپدیت کن
        if (currentDisplayedCoins == -1 || amount < currentDisplayedCoins)
        {
            LeanTween.cancel(coinText.gameObject);
            currentDisplayedCoins = amount;
            coinText.text = FormatNumber(currentDisplayedCoins);
            return;
        }

        if (amount == currentDisplayedCoins) return;

        // ذخیره عدد فعلی برای شروع انیمیشن
        int startAmount = currentDisplayedCoins;

        // متوقف کردن هر انیمیشن قبلی روی نوار سکه
        LeanTween.cancel(coinText.gameObject);

        // استفاده از delayedCall برای جلوگیری از باگ صفر شدن عدد
        LeanTween.delayedCall(coinText.gameObject, 0.8f, () =>
        {
            LeanTween.value(coinText.gameObject, startAmount, amount, 0.5f)
                .setOnUpdate((float val) =>
                {
                    currentDisplayedCoins = Mathf.RoundToInt(val);
                    coinText.text = FormatNumber(currentDisplayedCoins);
                });
        });
    }

    private void UpdateCashUI(int amount)
    {
        if (cashText == null) return;

        // اگر اسکناس خرج شده یا تازه بازی لود شده
        if (currentDisplayedCash == -1 || amount < currentDisplayedCash)
        {
            LeanTween.cancel(cashText.gameObject);
            currentDisplayedCash = amount;
            cashText.text = FormatNumber(currentDisplayedCash);
            return;
        }

        if (amount == currentDisplayedCash) return;

        int startAmount = currentDisplayedCash;
        LeanTween.cancel(cashText.gameObject);

        LeanTween.delayedCall(cashText.gameObject, 0.8f, () =>
        {
            LeanTween.value(cashText.gameObject, startAmount, amount, 0.5f)
                .setOnUpdate((float val) =>
                {
                    currentDisplayedCash = Mathf.RoundToInt(val);
                    cashText.text = FormatNumber(currentDisplayedCash);
                });
        });
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";
        if (num >= 100_000) return (num / 1_000f).ToString("0.#") + "K";
        return num.ToString("N0");
    }
}