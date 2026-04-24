using UnityEngine;
using TMPro;
using Tetra;

public class CurrencyUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private TextMeshProUGUI cashText;

    [Header("Daily Reward")]
    [SerializeField] private DailyRewardUI dailyRewardUI;

    private void OnEnable()
    {
        CurrencyManager.OnCoinChanged += UpdateCoinUI;
        CurrencyManager.OnCashChanged += UpdateCashUI;

        TetraServer.CheckSyncClientFlexData(() =>
        {
            CurrencyManager.Init();

            UpdateCoinUI(CurrencyManager.Coin);
            UpdateCashUI(CurrencyManager.Cash);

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
        if (coinText != null)
            coinText.text = FormatNumber(amount);
    }

    private void UpdateCashUI(int amount)
    {
        if (cashText != null)
            cashText.text = FormatNumber(amount);
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";
        if (num >= 1_000) return (num / 1_000f).ToString("0.#") + "K";
        return num.ToString("N0"); 
    }
}