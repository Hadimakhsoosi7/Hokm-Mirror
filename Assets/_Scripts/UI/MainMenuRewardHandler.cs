using UnityEngine;
using System.Collections;
using System;

[DefaultExecutionOrder(-1000)]
public class MainMenuRewardHandler : MonoBehaviour
{
    private bool hasPendingRewards;
    private bool isWin;
    private int coinReward;
    private int xpReward;
    private int trophyChange;
    private CurrencyUI currencyUI;
    private ProgressUI progressUI;

    private void Awake()
    {
        if (!RewardTransitionData.HasPendingRewards) return;

        hasPendingRewards = true;
        isWin = RewardTransitionData.IsWin;
        coinReward = RewardTransitionData.Coins;
        xpReward = RewardTransitionData.XP;
        trophyChange = RewardTransitionData.Trophies;

        // Consume the transition immediately, but prepare the old values during
        // Awake so the final server values are never visible for a frame first.
        RewardTransitionData.HasPendingRewards = false;

        currencyUI = FindFirstObjectByType<CurrencyUI>(FindObjectsInactive.Include);
        progressUI = FindFirstObjectByType<ProgressUI>(FindObjectsInactive.Include);

        if (isWin && coinReward > 0)
            currencyUI?.PrepareMatchCoinReward(CurrencyManager.Coin, coinReward);

        if (xpReward > 0)
            progressUI?.PrepareMatchXpReward(ProgressManager.XP, xpReward);

        if (isWin && trophyChange > 0)
            progressUI?.PrepareMatchTrophyReward(ProgressManager.Trophy, trophyChange);
    }

    private void Start()
    {
        if (hasPendingRewards)
            StartCoroutine(PlayPendingRewardsVFX());
    }

    private IEnumerator PlayPendingRewardsVFX()
    {
        // یک تاخیر کوتاه می‌گذاریم تا ترانزیشن پنل‌های منوی اصلی کامل شود و صفحه آرام بگیرد
        yield return new WaitForSeconds(0.6f);

        // نقطه شروع پرواز جوایز (مرکز صفحه)
        Vector3 startPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;

        if (vfx == null)
        {
            GameLog.LogWarning("[MainMenuRewardHandler] CurrencyVFXManager was not found.");
            currencyUI?.SetMatchCoinRewardProgress(1f);
            progressUI?.SetMatchXpRewardProgress(1f);
            progressUI?.SetMatchTrophyRewardProgress(1f);
            ShowRatePanelAfterWin();
            yield break;
        }

        if (isWin)
        {
            int pendingAnimations = (trophyChange > 0 ? 1 : 0) +
                                    (xpReward > 0 ? 1 : 0) +
                                    (coinReward > 0 ? 1 : 0);
            Action onRewardReached = () =>
            {
                if (--pendingAnimations == 0) ShowRatePanelAfterWin();
            };
            if (pendingAnimations == 0) ShowRatePanelAfterWin();

            // پخش انیمیشن کاپ
            if (trophyChange > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    trophyChange,
                    CurrencyVFXManager.CurrencyType.Trophy,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => progressUI?.SetMatchTrophyRewardProgress(progress));
            }
            
            // پخش انیمیشن XP
            if (xpReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
            
            // پخش انیمیشن سکه‌ها
            if (coinReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    coinReward,
                    CurrencyVFXManager.CurrencyType.Coin,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => currencyUI?.SetMatchCoinRewardProgress(progress));
            }
        }
        else
        {
            // در صورت باخت، معمولاً فقط XP داده می‌شود
            if (xpReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
        }
    }

    private void ShowRatePanelAfterWin()
    {
        if (!isWin) return;
        var rateManager = FindFirstObjectByType<RateManager>();
        rateManager?.CheckAndShowRatePanel();
    }
}
