using UnityEngine;
using TMPro;

public class CurrencyUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private TextMeshProUGUI cashText;

    private void OnEnable()
    {
        CurrencyManager.OnCoinChanged += UpdateCoinUI;
        CurrencyManager.OnCashChanged += UpdateCashUI;
        Refresh();
    }

    private void OnDisable()
    {
        CurrencyManager.OnCoinChanged -= UpdateCoinUI;
        CurrencyManager.OnCashChanged -= UpdateCashUI;
    }

    private void Refresh()
    {
        UpdateCoinUI(CurrencyManager.Coin);
        UpdateCashUI(CurrencyManager.Cash);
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
