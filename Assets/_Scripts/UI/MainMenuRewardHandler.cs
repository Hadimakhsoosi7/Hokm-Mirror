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
        // بلافاصله فلگ را خاموش می‌کنیم تا دفعات بعدی که کاربر به منو می‌آید انیمیشن تکرار نشود
        RewardTransitionData.HasPendingRewards = false;

        // یک تاخیر کوتاه می‌گذاریم تا ترانزیشن پنل‌های منوی اصلی کامل شود و صفحه آرام بگیرد
        yield return new WaitForSeconds(0.6f);

        // نقطه شروع پرواز جوایز (مرکز صفحه)
        Vector3 startPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);

        if (RewardTransitionData.IsWin)
        {
            // پخش انیمیشن کاپ
            if (RewardTransitionData.Trophies > 0)
                CurrencyVFXManager.Instance.PlayCurrencyVFX(startPos, 15, CurrencyVFXManager.CurrencyType.Trophy, CurrencyVFXManager.AnimStyle.Fountain);
            
            // پخش انیمیشن XP
            if (RewardTransitionData.XP > 0)
                CurrencyVFXManager.Instance.PlayCurrencyVFX(startPos, 15, CurrencyVFXManager.CurrencyType.XP, CurrencyVFXManager.AnimStyle.Burst);
            
            // پخش انیمیشن سکه‌ها
            if (RewardTransitionData.Coins > 0)
                CurrencyVFXManager.Instance.PlayCurrencyVFX(startPos, 20, CurrencyVFXManager.CurrencyType.Coin, CurrencyVFXManager.AnimStyle.Burst);
        }
        else
        {
            // در صورت باخت، معمولاً فقط XP داده می‌شود
            if (RewardTransitionData.XP > 0)
            {
                CurrencyVFXManager.Instance.PlayCurrencyVFX(startPos, 10, CurrencyVFXManager.CurrencyType.XP, CurrencyVFXManager.AnimStyle.Fountain);
            }
        }
    }
}