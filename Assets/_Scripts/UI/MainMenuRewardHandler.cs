using UnityEngine;
using System.Collections;

public class MainMenuRewardHandler : MonoBehaviour
{
    private void Start()
    {
        // اگر جایزه‌ای از سین بازی برای ما ارسال شده بود
        if (RewardTransitionData.HasPendingRewards)
        {
            StartCoroutine(PlayPendingRewardsVFX());
        }
    }

    private IEnumerator PlayPendingRewardsVFX()
    {
        bool isWin = RewardTransitionData.IsWin;
        int coinReward = RewardTransitionData.Coins;
        int xpReward = RewardTransitionData.XP;
        int trophyChange = RewardTransitionData.Trophies;

        // بلافاصله فلگ را خاموش می‌کنیم تا دفعات بعدی که کاربر به منو می‌آید انیمیشن تکرار نشود
        RewardTransitionData.HasPendingRewards = false;

        // یک تاخیر کوتاه می‌گذاریم تا ترانزیشن پنل‌های منوی اصلی کامل شود و صفحه آرام بگیرد
        yield return new WaitForSeconds(0.6f);

        // نقطه شروع پرواز جوایز (مرکز صفحه)
        Vector3 startPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;
        CurrencyUI currencyUI = FindFirstObjectByType<CurrencyUI>();
        ProgressUI progressUI = FindFirstObjectByType<ProgressUI>();

        if (vfx == null)
        {
            Debug.LogWarning("[MainMenuRewardHandler] CurrencyVFXManager was not found.");
            yield break;
        }

        if (isWin)
        {
            // پخش انیمیشن کاپ
            if (trophyChange > 0)
            {
                progressUI?.PrepareMatchTrophyReward(ProgressManager.Trophy, trophyChange);
                vfx.PlayCurrencyVFX(
                    startPos,
                    trophyChange,
                    CurrencyVFXManager.CurrencyType.Trophy,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onProgress: progress => progressUI?.SetMatchTrophyRewardProgress(progress));
            }
            
            // پخش انیمیشن XP
            if (xpReward > 0)
            {
                progressUI?.PrepareMatchXpReward(ProgressManager.XP, xpReward);
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
            
            // پخش انیمیشن سکه‌ها
            if (coinReward > 0)
            {
                currencyUI?.PrepareMatchCoinReward(CurrencyManager.Coin, coinReward);
                vfx.PlayCurrencyVFX(
                    startPos,
                    coinReward,
                    CurrencyVFXManager.CurrencyType.Coin,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onProgress: progress => currencyUI?.SetMatchCoinRewardProgress(progress));
            }
        }
        else
        {
            // در صورت باخت، معمولاً فقط XP داده می‌شود
            if (xpReward > 0)
            {
                progressUI?.PrepareMatchXpReward(ProgressManager.XP, xpReward);
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
        }
    }
}
