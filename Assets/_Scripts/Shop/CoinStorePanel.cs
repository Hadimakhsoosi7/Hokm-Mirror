using UnityEngine;
using System;

public class CoinStorePanel : MonoBehaviour
{
    // رفنرس به دکمه یا کارت فروشگاه برای نقطه شروع پرواز سکه‌ها
    [Tooltip("نقطه‌ای که می‌خواهید سکه‌ها از آنجا به بیرون بپرند")]
    public RectTransform package1Transform;
    public RectTransform package2Transform;
    public RectTransform package3Transform;

    public void OnBuyPackage1Clicked()
    {
        TryBuyPackage(1, 5, 3200, package1Transform.position);
    }

    public void OnBuyPackage2Clicked()
    {
        TryBuyPackage(2, 15, 10000, package2Transform.position);
    }

    public void OnBuyPackage3Clicked()
    {
        TryBuyPackage(3, 30, 22500, package3Transform.position);
    }

    private void TryBuyPackage(int packageId, int costCash, int coinReward, Vector3 spawnPosition)
    {
        NotEnoughCurrencyManager.Instance.ShowStoreConfirmation(coinReward, costCash,
            onConfirm: () =>
            {
                CurrencyManager.BuyCoinPackage(packageId,
                    () =>
                    {
                        Debug.Log($"[CoinStorePanel] Successfully purchased package {packageId}.");

                        // 🔥 جادوی انیمیشن اینجا اتفاق می‌افتد 🔥
                        // ما تعداد سکه واقعی رو می‌دیم، خودش می‌دونه چطور گرافیکش رو هندل کنه
                        CurrencyVFXManager.Instance.PlayCurrencyVFX(
                            startScreenPos: spawnPosition,
                            actualAmount: coinReward, // ۳۲۰۰
                            type: CurrencyVFXManager.CurrencyType.Coin, // نوع سکه
                            style: CurrencyVFXManager.AnimStyle.Burst, // استایل پخش شدن
                            onAllTokensReached: () =>
                            {
                                // وقتی همه سکه‌ها رسیدن بالا، عدد کلاینت رو آپدیت کن یا صدای "جیرینگ" نهایی رو پخش کن
                                Debug.Log("All visual coins reached the UI target!");
                            }
                        );
                    },
                    (errorMsg) =>
                    {
                        Debug.LogError($"[CoinStorePanel] Failed to purchase: {errorMsg}");
                    }
                );
            },
            onGoToStoreClicked: () =>
            {
                Debug.Log("[CoinStorePanel] Opening IAP Cash Store...");
            }
        );
    }
}