using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "StoreManager.PaymentActivity"
public class PaymentActivity : RuntimeBridge
{
    private static readonly System.DateTime GoldenPathSolarCutoverUtc =
        new System.DateTime(2026, 10, 22, 19, 30, 0, System.DateTimeKind.Utc);

    private string GetGoldenPathSeasonId(System.DateTime nowUtc)
    {
        if (nowUtc < GoldenPathSolarCutoverUtc)
            return nowUtc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        System.DateTime iranTime = nowUtc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        return "IR-" + calendar.GetYear(iranTime).ToString("0000") + "-" +
               calendar.GetMonth(iranTime).ToString("00");
    }

    private string GetDailyKey()
    {
        return "daily_" + DateTime.UtcNow.ToString("yyyy-MM-dd");
    }

    private string GetWeeklyKey()
    {
        DateTime now = DateTime.UtcNow;
        int diff = (7 + (now.DayOfWeek - DayOfWeek.Monday)) % 7;
        DateTime startOfWeek = now.Date.AddDays(-1 * diff);
        return "weekly_" + startOfWeek.ToString("yyyy-MM-dd");
    }

    public TetraEngine.Runtime.PaymentConfig GetPaymentConfig(User user, Purchase purchase)
    {
        if (purchase.BuildName != "Direct_Android")
            return null;

        var config = new TetraEngine.Data.FlexData();
        config["merchantID"].asString = "87fdebf4-e42c-4c36-9c6a-ac11f5551ddf";
        config["isSandbox"].asBool = false;

        return new TetraEngine.Runtime.PaymentConfig
        {
            gateway = "zarinpal",
            baseUrl = "https://sv1.hokmbaz.ir",
            config = config
        };
    }

    public void OnStartPurchase(User user, Purchase purchase)
    {
        string pid = purchase.ProductId;

        if (purchase.ProductId == "Specialoffer")
        {
            bool isOneTimePurchase = true; // از Entity SpecialOffer/Manager بخوانید

            if (isOneTimePurchase &&
                user.ClientFlexData["SpecialOffer"]["Purchased"].asIntDef(0) == 1)
            {
                throw new Exception("این آفر قبلاً توسط شما خریداری شده است.");
            }
        }

        if (pid == "booster_bronze")
        {
            DateTime lastBronze = user.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetimeDef(DateTime.MinValue);
            if ((DateTime.UtcNow - lastBronze).TotalHours < 6)
            {
                throw new Exception("شما باید ۶ ساعت برای خرید مجدد این بوستر صبر کنید.");
            }
        }
        else if (pid == "booster_silver")
        {
            DateTime lastSilver = user.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetimeDef(DateTime.MinValue);
            if ((DateTime.UtcNow - lastSilver).TotalHours < 12)
            {
                throw new Exception("شما باید ۱۲ ساعت برای خرید مجدد این بوستر صبر کنید.");
            }
        }
        else if (pid == "booster_gold")
        {
            DateTime lastGold = user.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetimeDef(DateTime.MinValue);
            if ((DateTime.UtcNow - lastGold).TotalHours < 24)
            {
                throw new Exception("شما باید ۲۴ ساعت برای خرید مجدد این بوستر صبر کنید.");
            }
        }
    }

    public void OnCompletedPurchase(User user, Purchase purchase)
    {

    }

    public void OnUnValidPurchase(User user, Purchase purchase)
    {

    }

    public void OnValidPurchase(User user, Purchase purchase)
    {
        user.Analytics("IRRPurchase",(float)purchase.PriceIRR,purchase.ProductId,purchase.Gateway);

        switch (purchase.ProductId)
        {
            case "bundle1"://ashrafi
                user.ClientFlexData["Resource"]["Coin"].asInt += 2000;
                user.ClientFlexData["Resource"]["Cash"].asInt += 10;
                break;
            case "bundle2"://aghazin
                user.ClientFlexData["Resource"]["Coin"].asInt += 20000;
                user.ClientFlexData["Resource"]["Cash"].asInt += 35;
                user.ClientFlexData["Inventory"]["AghazinBought"].asInt = 1;
                break;
            case "bundle3"://afsane
                user.ClientFlexData["Resource"]["Coin"].asInt += 5000;
                user.ClientFlexData["Resource"]["Cash"].asInt += 25;
                break;
            case "goldenpath2":
                string currentSeason = GetGoldenPathSeasonId(DateTime.UtcNow);
                string savedSeason = user.ClientFlexData["GoldenPath"]["SeasonId"].asString;

                if (savedSeason != currentSeason)
                {
                    user.ClientFlexData["GoldenPath"]["SeasonId"].asString = currentSeason;
                    user.ClientFlexData["GoldenPath"]["HandsWon"].asInt = 0;
                    user.ClientFlexData["GoldenPath"]["ClaimedFree"].asString = ",";
                    user.ClientFlexData["GoldenPath"]["ClaimedPremium"].asString = ",";
                }

                user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 1;
                
                
                try { var clanAccess = user.GetEntity("ClanAccess", "Manager"); if (clanAccess != null) clanAccess.Invoke("AnnounceGoldenPassPurchase", new object[] { user, purchase.OrderId }); } catch (System.Exception e) { Debug.Log("ClanGoldenPassGift announce failed: " + e.Message); }

                break;

            case "gem1":
                user.ClientFlexData["Resource"]["Cash"].asInt += 15;
                RecordMarketPurchase(user, purchase, 15);
                break;
            case "gem2":
                user.ClientFlexData["Resource"]["Cash"].asInt += 35;
                RecordMarketPurchase(user, purchase, 35);
                break;
            case "gem3":
                user.ClientFlexData["Resource"]["Cash"].asInt += 80;
                RecordMarketPurchase(user, purchase, 80);
                break;
            case "gem4":
                user.ClientFlexData["Resource"]["Cash"].asInt += 180;
                RecordMarketPurchase(user, purchase, 180);
                break;
            case "gem5":
                user.ClientFlexData["Resource"]["Cash"].asInt += 400;
                RecordMarketPurchase(user, purchase, 400);
                break;
            case "gem6":
                user.ClientFlexData["Resource"]["Cash"].asInt += 900;
                RecordMarketPurchase(user, purchase, 900);
                break;

            case "booster_bronze":
                ApplyBooster(user, durationHours: 6, multiplier: 1.5f, cashGift: 0);
                ApplyBooster(user, durationHours: 7, multiplier: 1.5f, cashGift: 0);
                user.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetime = DateTime.UtcNow;
                break;

            case "booster_silver":
                ApplyBooster(user, durationHours: 12, multiplier: 1.5f, cashGift: 3);
                ApplyBooster(user, durationHours: 13, multiplier: 1.5f, cashGift: 3);
                user.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetime = DateTime.UtcNow;
                break;

            case "booster_gold":
                ApplyBooster(user, durationHours: 24, multiplier: 2.5f, cashGift: 10);
                ApplyBooster(user, durationHours: 25, multiplier: 2.5f, cashGift: 10);
                user.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetime = DateTime.UtcNow;
                break;
            case "Specialoffer":
                {
                    // این دو مقدار را از Entity SpecialOffer/Manager بخوانید
                    int rewardCoins = 10000;
                    int rewardCash  = 20;

                    user.ClientFlexData["Resource"]["Coin"].asInt += rewardCoins;
                    user.ClientFlexData["Resource"]["Cash"].asInt += rewardCash;

                    bool isOneTimePurchase = true; // از Entity بخوانید

                    if (isOneTimePurchase)
                    {
                        user.ClientFlexData["SpecialOffer"]["Purchased"].asInt = 1;
                    }

                    break;
                }
            default:
                break;
        }
    }

    private void ApplyBooster(User user, int durationHours, float multiplier, int cashGift)
    {
        if (cashGift > 0)
        {
            user.ClientFlexData["Resource"]["Cash"].asInt += cashGift;
        }

        DateTime now = DateTime.UtcNow;
        DateTime currentExpiry = user.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(now);

        DateTime baseTime = currentExpiry > now ? currentExpiry : now;
        DateTime newExpiry = baseTime.AddHours(durationHours);

        user.ClientFlexData["Booster"]["ExpiryTime"].asDatetime = newExpiry;

        float currentMultiplier = user.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1.0f);
        if (multiplier > currentMultiplier || currentExpiry <= now)
        {
            user.ClientFlexData["Booster"]["Multiplier"].asFloat = multiplier;
        }
    }

    private void RecordMarketPurchase(User user, Purchase purchase, int awardedCash)
    {
        try
        {
            var manager = user.GetEntity("BazaarLeadersService", "MarketLeaderboard");
            if (manager != null)
                manager.Invoke("RecordPurchase", new object[] { user, purchase, awardedCash });
        }
        catch (System.Exception error)
        {
            // Leaderboard availability must not turn a delivered purchase into a payment failure.
            Debug.Log("MarketLeaderboard record failed: " + purchase.OrderId + " / " + error.Message);
        }
    }
}
}