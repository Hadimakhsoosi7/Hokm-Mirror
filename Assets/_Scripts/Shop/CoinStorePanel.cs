using UnityEngine;
using System;

public class CoinStorePanel : MonoBehaviour
{
    public void OnBuyPackage1Clicked()
    {
        // فرض می‌کنیم پکیج 1 مقدار 12000 سکه میده (طبق نرخ 600 تایی)
        TryBuyPackage(1, 5, 3200);
    }

    public void OnBuyPackage2Clicked()
    {
        TryBuyPackage(2, 15, 10000);
    }

    public void OnBuyPackage3Clicked()
    {
        TryBuyPackage(3, 30, 22500);
    }

    private void TryBuyPackage(int packageId, int costCash, int coinReward)
    {
        // 1. اول پنل تاییدیه رو از منیجر باز می‌کنیم
        NotEnoughCurrencyManager.Instance.ShowStoreConfirmation(coinReward, costCash,
            // 2. اگر کاربر دکمه تایید (سبز) رو زد، این بلاک اجرا میشه
            onConfirm: () =>
            {
                CurrencyManager.BuyCoinPackage(packageId,
                    () =>
                    {
                        Debug.Log($"[CoinStorePanel] Successfully purchased package {packageId}.");
                    },
                    (errorMsg) =>
                    {
                        Debug.LogError($"[CoinStorePanel] Failed to purchase package {packageId}: {errorMsg}");
                        // اگر در حین خرید خطایی رخ داد
                    }
                );
            },
            // 3. اگر کش کافی نداشت و خواست بره فروشگاه IAP
            onGoToStoreClicked: () =>
            {
                Debug.Log("[CoinStorePanel] Opening IAP Cash Store...");
            }
        );
    }
}