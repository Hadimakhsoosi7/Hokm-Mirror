using System;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Tetra;

namespace Hokm.Clans
{
    public static class ClanAccessClient
    {
        private static string account;
        public static bool Allowed { get; private set; }
        public static int CreateCostCoin { get; private set; } = 2000;
        public static string Message { get; private set; } = "در حال دریافت وضعیت اتحاد…";
        public static string LastCreateCode { get; private set; }
        public static int? LastCreateCoinBalance { get; private set; }
        public static int? LastCreateCashBalance { get; private set; }

        public static void Reset()
        {
            account = TetraServer.AccountId;
            Allowed = false;
            Message = "در حال دریافت وضعیت اتحاد…";
            LastCreateCode = null;
            LastCreateCoinBalance = LastCreateCashBalance = null;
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
            Allowed = (bool?)data["Allowed"] == true;
            Message = (string)data["Code"] == "LevelRequired"
                ? "بخش اتحاد از سطح " + ((int?)data["MinLevel"] ?? 2) + " در دسترس قرار می‌گیرد."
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
                case "CreatePending": return "نتیجهٔ درخواست ساخت در حال بررسی است؛ درخواست دوباره ارسال نشود.";
                case "CreateFailed": return "اتحاد ساخته نشد و هزینه بازگردانده شد.";
                default: return "درخواست اتحاد انجام نشد. اتصال و تنظیمات سرور بررسی شود.";
            }
        }

        private static async Task<ClanResult<JObject>> Call(string method, CancellationToken cancellation, params object[] args)
        {
            if (!TetraServer.IsOnline) return ClanResult<JObject>.Fail("اتصال به سرور برقرار نیست.");
            string requestedAccount = TetraServer.AccountId;
            var entity = TetraServer.EntityManager.GetEntity("ClanAccess", "Manager");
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
