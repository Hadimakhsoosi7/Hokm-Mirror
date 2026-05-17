using UnityEngine;

public class CoinStorePanel : MonoBehaviour
{
    public void OnBuyPackage1Clicked()
    {
        TryBuyPackage(1, 20);
    }

    public void OnBuyPackage2Clicked()
    {
        TryBuyPackage(2, 100);
    }

    public void OnBuyPackage3Clicked()
    {
        TryBuyPackage(3, 200);
    }

    private void TryBuyPackage(int packageId, int costCash)
    {
        CurrencyManager.BuyCoinPackage(packageId,
            () =>
            {
                Debug.Log($"[CoinStorePanel] Successfully purchased package {packageId}.");
            },
            (errorMsg) =>
            {
                Debug.LogError($"[CoinStorePanel] Failed to purchase package {packageId}: {errorMsg}");

                if (errorMsg.Contains("اسکناس") || errorMsg.Contains("Insufficient"))
                {
                    NotEnoughCurrencyManager.Instance.HandleCashShortage(costCash, () =>
                    {
                        Debug.Log("[CoinStorePanel] Opening IAP Cash Store...");
                    });
                }
            }
        );
    }
}