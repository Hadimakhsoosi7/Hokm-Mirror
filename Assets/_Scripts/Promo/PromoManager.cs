using System;
using Tetra;

public static class PromoManager
{
    public static void Redeem(string code, Action<int, int> onSuccess, Action<string> onError)
    {
        if (!TetraServer.IsOnline)
        {
            onError?.Invoke("خطا در ارتباط با سرور.");
            return;
        }

        TetraServer.Redeem.Use(code.Trim(), result =>
        {
            switch (result?.Status)
            {
                case TetraServer.Redeem.Status.Success:
                    int coins = result.FlexData?["CoinsAdded"].asIntDef(0) ?? 0;
                    int cash = result.FlexData?["CashAdded"].asIntDef(0) ?? 0;
                    CurrencyManager.Refresh(() =>
                    {
                        if (coins < 0 || cash < 0 || (coins == 0 && cash == 0))
                            onError?.Invoke("واریز جایزه تأیید نشد. موجودی خود را بررسی کنید.");
                        else
                            onSuccess?.Invoke(coins, cash);
                    });
                    break;
                case TetraServer.Redeem.Status.UnValid:
                    onError?.Invoke("کد وارد شده معتبر نیست.");
                    break;
                case TetraServer.Redeem.Status.Finished:
                    onError?.Invoke("ظرفیت استفاده از این کد تمام شده است.");
                    break;
                case TetraServer.Redeem.Status.ExpiredTime:
                    onError?.Invoke("مهلت استفاده از این کد تمام شده است.");
                    break;
                default:
                    onError?.Invoke("این کد قبلاً استفاده شده یا دریافت جایزه ممکن نیست.");
                    break;
            }
        });
    }
}
