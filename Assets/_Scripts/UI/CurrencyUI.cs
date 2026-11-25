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
    private bool isMatchCoinRewardAnimating;
    private int matchCoinAnimationStart;
    private int matchCoinAnimationTarget;
    private bool isCashRewardAnimating;
    private int cashAnimationStart;
    private int cashAnimationTarget;
    private bool isDailyCoinRewardAnimating;
    private int dailyCoinAnimationStart;
    private int dailyCoinAnimationTarget;
    private bool isDailyCashRewardAnimating;
    private int dailyCashAnimationStart;
    private int dailyCashAnimationTarget;

    private void OnEnable()
    {
        CurrencyManager.OnCoinChanged += UpdateCoinUI;
        CurrencyManager.OnCashChanged += UpdateCashUI;

        CurrencyManager.Init();
        UpdateCoinUI(CurrencyManager.Coin);
        UpdateCashUI(CurrencyManager.Cash);

        CurrencyManager.Refresh(() =>
        {
            if (this == null || !isActiveAndEnabled) return;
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

        // Purchases/gifts waiting in the reward panel are shown only when the player claims them.
        amount = Mathf.Max(0, amount - PurchaseRewardPanelUI.HeldCoin);

        // While the post-match tokens are flying, server refreshes may update the
        // target but must not reveal it before the tokens reach the counter.
        if (isMatchCoinRewardAnimating)
        {
            if (amount > matchCoinAnimationTarget)
                matchCoinAnimationTarget = amount;
            return;
        }

        if (isDailyCoinRewardAnimating)
        {
            if (amount > dailyCoinAnimationTarget)
                dailyCoinAnimationTarget = amount;
            return;
        }

        // اگر بازی تازه اجرا شده یا پول خرج شده (عدد کم شده) -> فورا آپدیت کن
        if (currentDisplayedCoins == -1 || amount < currentDisplayedCoins)
        {
            LeanTween.cancel(coinText.gameObject);
            currentDisplayedCoins = amount;
            coinText.text = FormatNumber(currentDisplayedCoins);
            return;
        }

        if (amount == currentDisplayedCoins)
        {
            // A delayed count-up may still be scheduled for a value that is now held back.
            LeanTween.cancel(coinText.gameObject);
            return;
        }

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

    public void PrepareMatchCoinReward(int finalAmount, int rewardAmount)
    {
        if (coinText == null || rewardAmount <= 0) return;

        LeanTween.cancel(coinText.gameObject);
        matchCoinAnimationTarget = Mathf.Max(0, finalAmount - PurchaseRewardPanelUI.HeldCoin);
        matchCoinAnimationStart = Mathf.Max(0, matchCoinAnimationTarget - rewardAmount);
        currentDisplayedCoins = matchCoinAnimationStart;
        coinText.text = FormatNumber(currentDisplayedCoins);
        isMatchCoinRewardAnimating = true;
    }

    public void SetMatchCoinRewardProgress(float progress)
    {
        if (!isMatchCoinRewardAnimating || coinText == null) return;

        progress = Mathf.Clamp01(progress);
        currentDisplayedCoins = Mathf.RoundToInt(Mathf.Lerp(
            matchCoinAnimationStart,
            matchCoinAnimationTarget,
            progress));
        coinText.text = FormatNumber(currentDisplayedCoins);

        if (progress >= 1f)
        {
            currentDisplayedCoins = matchCoinAnimationTarget;
            coinText.text = FormatNumber(currentDisplayedCoins);
            isMatchCoinRewardAnimating = false;
        }
    }

    public void PrepareCashReward(int finalAmount, int rewardAmount)
    {
        if (cashText == null || rewardAmount <= 0) return;

        LeanTween.cancel(cashText.gameObject);
        cashAnimationTarget = Mathf.Max(0, finalAmount - PurchaseRewardPanelUI.HeldCash);
        cashAnimationStart = Mathf.Max(0, cashAnimationTarget - rewardAmount);
        currentDisplayedCash = cashAnimationStart;
        cashText.text = FormatNumber(currentDisplayedCash);
        isCashRewardAnimating = true;
    }

    public void SetCashRewardProgress(float progress)
    {
        if (!isCashRewardAnimating || cashText == null) return;

        progress = Mathf.Clamp01(progress);
        currentDisplayedCash = Mathf.RoundToInt(Mathf.Lerp(cashAnimationStart, cashAnimationTarget, progress));
        cashText.text = FormatNumber(currentDisplayedCash);

        if (progress >= 1f)
        {
            currentDisplayedCash = cashAnimationTarget;
            cashText.text = FormatNumber(currentDisplayedCash);
            isCashRewardAnimating = false;
        }
    }

    private void UpdateCashUI(int amount)
    {
        if (cashText == null) return;

        // Purchases/gifts waiting in the reward panel are shown only when the player claims them.
        amount = Mathf.Max(0, amount - PurchaseRewardPanelUI.HeldCash);

        // Server refreshes must not reveal the reward before the tokens reach the counter.
        if (isCashRewardAnimating)
        {
            if (amount > cashAnimationTarget)
                cashAnimationTarget = amount;
            return;
        }

        if (isDailyCashRewardAnimating)
        {
            if (amount > dailyCashAnimationTarget)
                dailyCashAnimationTarget = amount;
            return;
        }

        // اگر اسکناس خرج شده یا تازه بازی لود شده
        if (currentDisplayedCash == -1 || amount < currentDisplayedCash)
        {
            LeanTween.cancel(cashText.gameObject);
            currentDisplayedCash = amount;
            cashText.text = FormatNumber(currentDisplayedCash);
            return;
        }

        if (amount == currentDisplayedCash)
        {
            // A delayed count-up may still be scheduled for a value that is now held back.
            LeanTween.cancel(cashText.gameObject);
            return;
        }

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

    public void PrepareDailyReward(int coinReward, int cashReward)
    {
        if (coinReward > 0 && coinText != null)
        {
            LeanTween.cancel(coinText.gameObject);
            dailyCoinAnimationTarget = Mathf.Max(0, CurrencyManager.Coin - PurchaseRewardPanelUI.HeldCoin);
            dailyCoinAnimationStart = Mathf.Max(0, dailyCoinAnimationTarget - coinReward);
            currentDisplayedCoins = dailyCoinAnimationStart;
            coinText.text = FormatNumber(currentDisplayedCoins);
            isDailyCoinRewardAnimating = true;
        }

        if (cashReward > 0 && cashText != null)
        {
            LeanTween.cancel(cashText.gameObject);
            dailyCashAnimationTarget = Mathf.Max(0, CurrencyManager.Cash - PurchaseRewardPanelUI.HeldCash);
            dailyCashAnimationStart = Mathf.Max(0, dailyCashAnimationTarget - cashReward);
            currentDisplayedCash = dailyCashAnimationStart;
            cashText.text = FormatNumber(currentDisplayedCash);
            isDailyCashRewardAnimating = true;
        }
    }

    public void SetDailyRewardProgress(CurrencyVFXManager.CurrencyType type, float progress)
    {
        progress = Mathf.Clamp01(progress);

        if (type == CurrencyVFXManager.CurrencyType.Coin && isDailyCoinRewardAnimating && coinText != null)
        {
            currentDisplayedCoins = Mathf.RoundToInt(Mathf.Lerp(
                dailyCoinAnimationStart, dailyCoinAnimationTarget, progress));
            coinText.text = FormatNumber(currentDisplayedCoins);
            if (progress >= 1f) isDailyCoinRewardAnimating = false;
        }
        else if (type == CurrencyVFXManager.CurrencyType.Cash && isDailyCashRewardAnimating && cashText != null)
        {
            currentDisplayedCash = Mathf.RoundToInt(Mathf.Lerp(
                dailyCashAnimationStart, dailyCashAnimationTarget, progress));
            cashText.text = FormatNumber(currentDisplayedCash);
            if (progress >= 1f) isDailyCashRewardAnimating = false;
        }
    }

    private string FormatNumber(int num)
    {
        if (num >= 1_000_000) return (num / 1_000_000f).ToString("0.#") + "M";

        return num.ToString("N0");
    }
}
