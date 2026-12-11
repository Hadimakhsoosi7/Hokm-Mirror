using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Tetra;

namespace Hokm.Clans
{
    public static class ClanAccessClient
    {
        private static string account;
        private static readonly HashSet<string> claimedGifts = new HashSet<string>();
        private static readonly HashSet<string> claimingGifts = new HashSet<string>();
        public static bool Allowed { get; private set; }
        public static int CreateCostCoin { get; private set; } = 2000;
        public static int GoldenPassClanGiftCoin { get; private set; } = 500;
        public static string Message { get; private set; } = "در حال دریافت وضعیت اتحاد…";
        public static string LastCreateCode { get; private set; }
        public static int? LastCreateCoinBalance { get; private set; }
        public static int? LastCreateCashBalance { get; private set; }

        public static int? GetJoinUnlockLevel()
        {
            if (!TetraServer.IsOnline) return null;

            var entity = TetraServer.EntityManager.GetEntity(ServerEntities.ClanAccess, ServerEntities.Manager);
            if (entity == null || !entity.HasProperty("MinLevel") || !entity["Enabled"].AsBoolDef(true)) return null;

            return Math.Max(1, entity["MinLevel"].AsInt);
        }

        public static void Reset()
        {
            account = TetraServer.AccountId;
            Allowed = false;
            Message = "در حال دریافت وضعیت اتحاد…";
            LastCreateCode = null;
            LastCreateCoinBalance = LastCreateCashBalance = null;
            claimedGifts.Clear();
            claimingGifts.Clear();
        }

        public static bool IsGiftClaimed(string giftId)
        {
            if (string.IsNullOrEmpty(giftId)) return false;
            if (claimedGifts.Contains(giftId)) return true;
            try
            {
                string list = TetraServer.ClientFlexData["ClanGifts"]["Claimed"].asStringDef(",");
                int separator = giftId.LastIndexOf('|');
                string signature = separator >= 0 ? giftId.Substring(separator + 1) : giftId;
                return !string.IsNullOrEmpty(list) && list.Contains("," + signature + ",");
            }
            catch
            {
                return false;
            }
        }

        public static bool IsGiftExpired(string giftId)
        {
            if (string.IsNullOrEmpty(giftId)) return false;
            string[] parts = giftId.Split('|');
            return parts.Length == 6 &&
                   long.TryParse(parts[4], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long expiresTicks) &&
                   expiresTicks <= DateTime.UtcNow.Ticks;
        }

        public static bool IsGiftClaiming(string giftId) => !string.IsNullOrEmpty(giftId) && claimingGifts.Contains(giftId);

        public static async Task<ClanResult<int>> ClaimGoldenPassGift(string giftId, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(giftId))
                return ClanResult<int>.Fail("شناسهٔ جایزه نامعتبر است.");
            if (IsGiftClaimed(giftId))
                return ClanResult<int>.Fail("این جایزه قبلاً دریافت شده است.");
            if (!claimingGifts.Add(giftId))
                return ClanResult<int>.Fail("درخواست دریافت جایزه در حال انجام است.");

            try
            {
                var input = new JObject { ["GiftId"] = giftId };
                var result = await Call("ClaimGoldenPassGift", cancellation, Tetra.Data.FlexData.Parse(input.ToString()));
                if (!result.Success) return ClanResult<int>.Fail(result.Error);

                string status = (string)result.Value["Status"];
                string code = (string)result.Value["Code"];

                if (status == "Success")
                {
                    claimedGifts.Add(giftId);
                    int rewardCoins = Math.Max(0, (int?)result.Value["RewardCoin"] ?? GoldenPassClanGiftCoin);
                    return ClanResult<int>.Ok(rewardCoins);
                }

                if (code == "AlreadyClaimed")
                {
                    claimedGifts.Add(giftId);
                }

                return ClanResult<int>.Fail(ErrorText(code));
            }
            finally
            {
                claimingGifts.Remove(giftId);
            }
        }

        public static async Task Refresh(CancellationToken cancellation)
        {
            if (account != TetraServer.AccountId) Reset();
            string requestedAccount = account;
            var result = await Call("GetStatus", cancellation);
            if (requestedAccount != TetraServer.AccountId) return;
            if (!result.Success) { Allowed = false; Message = result.Error; return; }
            var data = result.Value;
            if ((string)data["Status"] != "Success")
            { Allowed = false; Message = ErrorText((string)data["Code"]); return; }
            CreateCostCoin = Math.Max(0, (int?)data["CreateCostCoin"] ?? 2000);
            GoldenPassClanGiftCoin = Math.Max(0, (int?)data["GoldenPassClanGiftCoin"] ?? 500);
            var claimedArray = data["ClaimedGifts"] as JArray;
            if (claimedArray != null)
            {
                foreach (var token in claimedArray)
                {
                    string id = (string)token;
                    if (!string.IsNullOrEmpty(id)) claimedGifts.Add(id);
                }
            }
            Allowed = (bool?)data["Allowed"] == true;
            string code = (string)data["Code"];
            Message = code == "LevelRequired"
                ? (int?)data["MinLevel"] is int minLevel
                    ? "بخش اتحاد از سطح " + minLevel + " در دسترس قرار می‌گیرد."
                    : ErrorText(code)
                : (string)data["ClosedMessage"] ?? "بخش اتحاد به‌زودی در دسترس قرار می‌گیرد.";
        }

        public static async Task<ClanResult<bool>> Create(ClanCommand command, CancellationToken cancellation)
        {
            LastCreateCode = null;
            LastCreateCoinBalance = LastCreateCashBalance = null;
            var input = new JObject {
                ["RequestId"] = command.RequestId, ["Name"] = command.Name,
                ["Description"] = command.Description ?? "", ["Visibility"] = (int)command.Visibility,
                ["MinimumScore"] = command.MinimumScore, ["EmblemIndex"] = command.EmblemIndex ?? 0,
                ["QuotedCost"] = command.QuotedCost
            };
            var result = await Call("Create", cancellation, Tetra.Data.FlexData.Parse(input.ToString()));
            if (!result.Success) return ClanResult<bool>.Fail(result.Error);
            string code = (string)result.Value["Code"];
            LastCreateCode = code;
            LastCreateCoinBalance = (int?)result.Value["CurrentCoin"];
            LastCreateCashBalance = (int?)result.Value["CurrentCash"];
            return (string)result.Value["Status"] == "Success" ? ClanResult<bool>.Ok(true)
                : ClanResult<bool>.Fail(ErrorText(code));
        }

        public static string ErrorText(string code)
        {
            switch (code)
            {
                case "AllianceDisabled": return "بخش اتحاد موقتاً در دسترس نیست.";
                case "LevelRequired": return "سطح لازم برای استفاده از بخش اتحاد کسب نشده است.";
                case "InsufficientCoin": return "سکهٔ کافی برای ساخت اتحاد موجود نیست.";
                case "PriceChanged": return "هزینهٔ ساخت تغییر کرده است؛ دوباره بررسی شود.";
                case "AlreadyInAlliance": return "ابتدا از اتحاد فعلی خارج شوید.";
                case "CreateLevelRequired": return "ساخت اتحاد در سطح ۵ حساب باز می‌شود.";
                case "CreatePending": return "نتیجهٔ درخواست ساخت در حال بررسی است؛ درخواست دوباره ارسال نشود.";
                case "CreateFailed": return "اتحاد ساخته نشد و هزینه بازگردانده شد.";
                case "AlreadyClaimed": return "این جایزه را قبلاً دریافت کرده‌اید.";
                case "CannotClaimOwnGift": return "خریدار اشتراک نمی‌تواند هدیهٔ خودش را دریافت کند.";
                case "GiftNotFound": return "این هدیه دیگر معتبر نیست.";
                case "GiftExpired": return "مهلت دریافت این هدیه تمام شده است.";
                case "GiftLimitReached": return "فعلاً نمی‌توانید هدیهٔ بیشتری دریافت کنید؛ بعداً دوباره تلاش کنید.";
                case "NotInClan": return "برای دریافت این هدیه باید عضو فعال اتحاد باشید.";
                default: return "درخواست اتحاد انجام نشد. اتصال و تنظیمات سرور بررسی شود.";
            }
        }

        private static async Task<ClanResult<JObject>> Call(string method, CancellationToken cancellation, params object[] args)
        {
            if (!TetraServer.IsOnline) return ClanResult<JObject>.Fail("اتصال به سرور برقرار نیست.");
            string requestedAccount = TetraServer.AccountId;
            var entity = TetraServer.EntityManager.GetEntity(ServerEntities.ClanAccess, ServerEntities.Manager);
            if (entity == null) return ClanResult<JObject>.Fail("سرویس اتحاد در سرور نصب نشده است.");
            var completion = new TaskCompletionSource<ClanResult<JObject>>();
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                using (timeout.Token.Register(() => completion.TrySetResult(ClanResult<JObject>.Fail("دریافت پاسخ اتحاد انجام نشد."))))
                {
                    try
                    {
                        entity.RPC(method, callback => {
                            if (completion.Task.IsCompleted) return;
                            if (requestedAccount != TetraServer.AccountId)
                            { completion.TrySetResult(ClanResult<JObject>.Fail("حساب کاربری تغییر کرده است.")); return; }
                            try { completion.TrySetResult(callback.Success
                                ? ClanResult<JObject>.Ok(JObject.Parse(callback.Value))
                                : ClanResult<JObject>.Fail("اجرای سرویس اتحاد انجام نشد.")); }
                            catch { completion.TrySetResult(ClanResult<JObject>.Fail("پاسخ سرویس اتحاد نامعتبر است.")); }
                        }, args);
                    }
                    catch { completion.TrySetResult(ClanResult<JObject>.Fail("ارتباط با سرویس اتحاد انجام نشد.")); }
                    return await completion.Task;
                }
            }
        }
    }
}
