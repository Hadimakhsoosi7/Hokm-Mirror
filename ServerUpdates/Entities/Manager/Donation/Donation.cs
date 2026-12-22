public class EntityCode
{
    private const int DAILY_DONATION_LIMIT = 3000;
    private const double RECEIVE_LIMIT_MIN_VERSION = 1.73;
    private const string RECIPIENT_LIMIT_ERROR_CODE = "RecipientDailyLimitReached";

    private bool RequireModernLevel(RPCResponse response, User user)
    {
        if (user.Version < 1.81) return true;
        var config = user.GetEntity("Main", "GachaConfig");
        var thresholds = config == null ? new string[0] : config["AccountXpThresholds"].AsString.Split(',');
        int requiredXp;
        if (thresholds.Length >= 7 && int.TryParse(thresholds[6], out requiredXp) &&
            user.ProfileFlexData["Progress"]["AccountXP"].asIntDef(0) >= requiredXp) return true;

        SendError(response, "اهدای سکه از لول حساب ۷ باز می‌شود.");
        return false;
    }

    [RPC]
    public void ClaimGift(RPCResponse response, User user, FlexData request)
    {
        string giftId = request["GiftId"].asString;

        int amount = user.ClientFlexData["Donation"]["Inbox"][giftId]["Amount"].asIntDef(0);

        if (amount <= 0)
        {
            SendError(response, "این هدیه پیدا نشد یا قبلاً دریافت شده است.");
            return;
        }

        user.ClientFlexData["Donation"]["Inbox"][giftId]["Amount"].asInt = 0;

        AddCoinInternal(user, amount, "Claim_Gift");

        var res = new Newtonsoft.Json.Linq.JObject();
        res["Status"] = "Success";
        res["Amount"] = amount;
        res["GiftId"] = giftId;
        response.Echo(res);
    }

    [RPC]
    public void GetDonationInfo(RPCResponse response, User user)
    {
        if (!RequireModernLevel(response, user)) return;
        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);

        ResetDailySentAmountIfNeeded(user);

        int dailySent = user.ClientFlexData["Donation"]["DailySentAmount"].asIntDef(0);
        int remainingQuota = System.Math.Max(0, DAILY_DONATION_LIMIT - dailySent);

        var infoResponse = new Newtonsoft.Json.Linq.JObject();
        infoResponse["Status"] = "Success";
        infoResponse["CurrentCoin"] = currentCoins;
        infoResponse["RemainingQuota"] = remainingQuota;
        infoResponse["Pkg1_Amount"] = 100;
        infoResponse["Pkg2_Amount"] = 500;
        infoResponse["Pkg3_Amount"] = 1000;

        response.Echo(infoResponse);
    }

    [RPC]
    public void SendCoin(RPCResponse response, User user, FlexData request)
    {
        string targetAccountId = request["TargetAccountId"].asString;
        int packageId = request["PackageId"].asInt;

        if (string.IsNullOrEmpty(targetAccountId) || targetAccountId == user.UniqueId)
        {
            SendError(response, "کاربر گیرنده نامعتبر است.");
            return;
        }

        int amountToDonate = GetPackageAmount(packageId);
        if (amountToDonate <= 0)
        {
            SendError(response, "بسته انتخابی نامعتبر است.");
            return;
        }

        if (!RequireModernLevel(response, user)) return;
        if (user.Version < 1.81 && user.ProfileFlexData["Progress"]["XP"].asIntDef(0) < 299)
        {
            SendError(response, "برای اهدای سکه باید حداقل 150 امتیاز تجربه (XP) داشته باشید.");
            return;
        }

        ResetDailySentAmountIfNeeded(user);

        int dailySent = user.ClientFlexData["Donation"]["DailySentAmount"].asIntDef(0);
        if (dailySent + amountToDonate > DAILY_DONATION_LIMIT)
        {
            int remainingQuota = System.Math.Max(0, DAILY_DONATION_LIMIT - dailySent);
            SendError(response, "شما به سقف اهدای روزانه رسیده‌اید. سهمیه باقی‌مانده امروز: " + remainingQuota.ToString() + " سکه.");
            return;
        }

        int currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        if (currentCoins < amountToDonate)
        {
            SendError(response, "موجودی سکه شما کافی نیست.");
            return;
        }

        UserManager.Get(targetAccountId, (targetUser) =>
        {
            if (targetUser == null)
            {
                SendError(response, "کاربر گیرنده پیدا نشد.");
                return;
            }

            // این محدودیت فقط برای درخواست‌هایی فعال است که از کلاینت 1.74 یا بالاتر می‌آیند.
            bool shouldApplyReceiveLimit = user.Version > RECEIVE_LIMIT_MIN_VERSION;
            int targetDailyReceived = 0;

            if (shouldApplyReceiveLimit)
            {
                ResetDailyReceivedAmountIfNeeded(targetUser);
                targetDailyReceived = targetUser.ClientFlexData["Donation"]["DailyReceivedAmount"].asIntDef(0);

                if (targetDailyReceived + amountToDonate > DAILY_DONATION_LIMIT)
                {
                    int targetRemainingQuota = System.Math.Max(0, DAILY_DONATION_LIMIT - targetDailyReceived);
                    SendError(
                        response,
                        "محدودیت دریافت سکه روزانه کاربر به پایان رسیده است.",
                        RECIPIENT_LIMIT_ERROR_CODE,
                        targetRemainingQuota);
                    return;
                }
            }

            // چون دریافت کاربر مقصد async است، وضعیت فرستنده را درست قبل از کسر دوباره بررسی می‌کنیم.
            ResetDailySentAmountIfNeeded(user);
            dailySent = user.ClientFlexData["Donation"]["DailySentAmount"].asIntDef(0);
            currentCoins = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);

            if (dailySent + amountToDonate > DAILY_DONATION_LIMIT)
            {
                int remainingQuota = System.Math.Max(0, DAILY_DONATION_LIMIT - dailySent);
                SendError(response, "شما به سقف اهدای روزانه رسیده‌اید. سهمیه باقی‌مانده امروز: " + remainingQuota.ToString() + " سکه.");
                return;
            }

            if (currentCoins < amountToDonate)
            {
                SendError(response, "موجودی سکه شما کافی نیست.");
                return;
            }

            user.ClientFlexData["Resource"]["Coin"].asInt = currentCoins - amountToDonate;
            user.ClientFlexData["Donation"]["DailySentAmount"].asInt = dailySent + amountToDonate;

            if (shouldApplyReceiveLimit)
            {
                // سهمیه هنگام ایجاد هدیه مصرف می‌شود تا Inboxهای Claim‌نشده نتوانند سقف را دور بزنند.
                targetUser.ClientFlexData["Donation"]["DailyReceivedAmount"].asInt = targetDailyReceived + amountToDonate;
            }

            string giftId = System.Guid.NewGuid().ToString("N");

            string customName = user.ClientFlexData["Meta"]["Nickname"].asString;
            string senderName = string.IsNullOrEmpty(customName) ? user.Nickname : customName;

            string realAvatar = user.ClientFlexData["Avatar"]["SelectedAvatar"].asString;
            string senderAvatar = string.IsNullOrEmpty(realAvatar) ? "Avatar01" : realAvatar;

            targetUser.ClientFlexData["Donation"]["Inbox"][giftId]["SenderId"].asString = user.Id;
            targetUser.ClientFlexData["Donation"]["Inbox"][giftId]["SenderName"].asString = senderName;
            targetUser.ClientFlexData["Donation"]["Inbox"][giftId]["SenderAvatar"].asString = senderAvatar;
            targetUser.ClientFlexData["Donation"]["Inbox"][giftId]["Amount"].asInt = amountToDonate;

            try {
                user.GetEntity("Guinness", "Manager").Invoke("RecordGift", new object[] { user, giftId, amountToDonate });
            } catch (System.Exception error) { Debug.Log("Guinness gift " + error.Message); }

            user.Analytics("drain_resource", amountToDonate, "coin_donation_sent_pkg_" + packageId.ToString());
            targetUser.Analytics("receive_gift_pending", amountToDonate, "from_" + user.UniqueId);

            var successResponse = new Newtonsoft.Json.Linq.JObject();
            successResponse["Status"] = "Success";
            successResponse["DonatedAmount"] = amountToDonate;
            successResponse["NewBalance"] = currentCoins - amountToDonate;
            successResponse["RemainingDailyQuota"] = DAILY_DONATION_LIMIT - (dailySent + amountToDonate);
            response.Echo(successResponse);
        });
    }

    private int GetPackageAmount(int packageId)
    {
        if (packageId == 1) return 100;
        if (packageId == 2) return 500;
        if (packageId == 3) return 1000;
        return 0;
    }

    private string GetTodayKey()
    {
        return System.DateTime.UtcNow.AddMinutes(270).ToString("yyyy-MM-dd");
    }

    private void ResetDailySentAmountIfNeeded(User user)
    {
        string today = GetTodayKey();
        string lastDate = user.ClientFlexData["Donation"]["LastDate"].asString;

        if (lastDate == today) return;

        user.ClientFlexData["Donation"]["LastDate"].asString = today;
        user.ClientFlexData["Donation"]["DailySentAmount"].asInt = 0;
    }

    private void ResetDailyReceivedAmountIfNeeded(User user)
    {
        string today = GetTodayKey();
        string lastDate = user.ClientFlexData["Donation"]["ReceivedLastDate"].asString;

        if (lastDate == today) return;

        user.ClientFlexData["Donation"]["ReceivedLastDate"].asString = today;
        user.ClientFlexData["Donation"]["DailyReceivedAmount"].asInt = 0;
    }

    private void SendError(RPCResponse response, string message, string errorCode = null, int? remainingQuota = null)
    {
        var errorResponse = new Newtonsoft.Json.Linq.JObject();
        errorResponse["Status"] = "Error";
        errorResponse["Message"] = message;

        if (!string.IsNullOrEmpty(errorCode))
            errorResponse["ErrorCode"] = errorCode;

        if (remainingQuota.HasValue)
            errorResponse["RemainingRecipientQuota"] = remainingQuota.Value;

        response.Echo(errorResponse);
    }

    private void AddCoinInternal(User user, int amount, string reason)
    {
        if (amount < 0) return;

        user.Analytics("source_resource", amount, "coin_" + reason);

        long current = user.ClientFlexData["Resource"]["Coin"].asIntDef(0);
        if (current + amount > int.MaxValue)
            user.ClientFlexData["Resource"]["Coin"].asInt = int.MaxValue;
        else
            user.ClientFlexData["Resource"]["Coin"].asInt = (int)(current + amount);
    }
}