using System;
using Tetra;

public static class PromoManager
{
    public static void Redeem(string code, Action<int, int> onSuccess, Action<string> onError)
    {
        bool reported = false;
        void Finish(string result, string reason = null)
        {
            if (reported) return;
            reported = true;
            AnalyticsManager.Track("promo_result", new { schema_v = 2, result, reason });
        }
        AnalyticsManager.Track("promo_result", new { schema_v = 2, result = "started" });
        if (!TetraServer.IsOnline)
        {
            Finish("failed", "network");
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
                    bool granted = coins >= 0 && cash >= 0 && (coins > 0 || cash > 0);
                    if (granted) PlayerEngagementAnalytics.ExpectWallet("promo", coins, cash);
                    Finish(granted ? "success" : "unknown");
                    CurrencyManager.Refresh(() =>
                    {
                        if (coins < 0 || cash < 0 || (coins == 0 && cash == 0))
                            onError?.Invoke("واریز جایزه تأیید نشد. موجودی خود را بررسی کنید.");
                        else
                            onSuccess?.Invoke(coins, cash);
                    });
                    break;
                case TetraServer.Redeem.Status.UnValid:
                    Finish("failed", "invalid");
                    onError?.Invoke("کد وارد شده معتبر نیست.");
                    break;
                case TetraServer.Redeem.Status.Finished:
                    Finish("failed", "full");
                    onError?.Invoke("ظرفیت استفاده از این کد تمام شده است.");
                    break;
                case TetraServer.Redeem.Status.ExpiredTime:
                    Finish("failed", "expired");
                    onError?.Invoke("مهلت استفاده از این کد تمام شده است.");
                    break;
                default:
                    Finish("failed", "unknown");
                    onError?.Invoke("این کد قبلاً استفاده شده یا دریافت جایزه ممکن نیست.");
                    break;
            }
        });
    }
}
