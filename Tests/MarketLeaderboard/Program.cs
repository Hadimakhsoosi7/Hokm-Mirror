using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TetraEngine.Data;
using TetraEngine.Runtime;
using Backend = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager;

public static class Program
{
    private static int checks;
    private static readonly MarketEntityCode Market = new MarketEntityCode();
    private static readonly PaymentActivity Payment = new PaymentActivity();
    private static void Check(bool condition, string name) { checks++; if (!condition) throw new Exception("FAILED: " + name); }
    private static User NewUser(bool enabled = true)
    {
        var user = new User();
        var settings = new Entity(); settings.Properties["Enabled"] = new Prop { AsBool = enabled };
        user.Entities["MarketLeaderboard>BazaarLeadersConfig"] = settings;
        user.Entities["MarketLeaderboard>BazaarLeadersService"] = new Entity { Handler = (method, args) => { Market.RecordPurchase((User)args[0], (Purchase)args[1], (int)args[2]); return null; } };
        user.ClientFlexData["Resource"]["Cash"].asInt = 200;
        user.ClientFlexData["Resource"]["Coin"].asInt = 300;
        return user;
    }
    private static Purchase Buy(User user, string product, string order = null)
    {
        var purchase = new Purchase { AccountId = user.Id, OrderId = order ?? Guid.NewGuid().ToString(), ProductId = product, Gateway = "test" };
        Payment.OnValidPurchase(user, purchase);
        return purchase;
    }
    private static float Score(User user, string board = "market_weekly_2026-10-24") { return Backend.Instance.Boards[board][user.Id].score; }
    private static JObject State(User user) { return JObject.Parse(user.ServerFlexData["MarketLeaderboard"]["StateJson"].asString); }
    private static JObject Read(User user, string type = "market_weekly")
    {
        var response = new RPCResponse(); var request = new FlexData(); request["Type"].asString = type;
        Market.Global(response, user, request); return response.Value;
    }
    private static string Week(DateTime utc, int offset = 0) { return (string)typeof(MarketEntityCode).GetMethod("BoardId", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Market, new object[] { utc, offset }); }
    public static void Main()
    {
        int[] amounts = { 15, 35, 80, 180, 400, 900 };
        for (int i = 0; i < 6; i++)
        {
            var user = NewUser(); var purchase = Buy(user, "gem" + (i+1));
            Check(Score(user) == amounts[i], "actual cash scored gem" + (i+1));
            Check(user.ClientFlexData["Resource"]["Cash"].asInt == 200 + amounts[i], "gem reward preserved");
            Market.RecordPurchase(user, purchase, amounts[i]);
            Check(Score(user) == amounts[i], "order retry is idempotent");
        }
        var shopper = NewUser(); var first = Buy(shopper, "gem1"); Buy(shopper, "gem6");
        Check(Score(shopper) == 915, "purchases accumulate");
        shopper.ClientFlexData["Resource"]["Cash"].asInt = 0;
        Check(Score(shopper) == 915, "spending never reduces purchase score");
        Parallel.For(0, 20, i => Market.RecordPurchase(shopper,
            new Purchase { AccountId = shopper.Id, OrderId = "parallel-" + i, ProductId = "gem1" }, 15));
        Check(Score(shopper) == 1215, "concurrent orders do not lose increments");
        Parallel.For(0, 20, i => Market.RecordPurchase(shopper, first, 15));
        Check(Score(shopper) == 1215, "concurrent duplicate callbacks do not inflate score");

        foreach (string product in new[] { "bundle1", "bundle2", "bundle3", "goldenpath2", "booster_bronze", "booster_silver", "booster_gold", "Specialoffer", "unknown" })
        {
            var original = NewUser(); var updated = NewUser();
            var p = new Purchase { ProductId = product, AccountId = original.Id, OrderId = Guid.NewGuid().ToString() };
            new OriginalPaymentActivity().OnValidPurchase(original, p);
            p.AccountId = updated.Id; Payment.OnValidPurchase(updated, p);
            Check(JToken.DeepEquals(original.ClientFlexData.ToJObject(), updated.ClientFlexData.ToJObject()), "non-gem wallet unchanged: " + product);
            Check(JToken.DeepEquals(original.ProfileFlexData.ToJObject(), updated.ProfileFlexData.ToJObject()), "non-gem profile unchanged: " + product);
            Check(!Backend.Instance.Boards.Values.Any(b => b.ContainsKey(updated.Id)), "non-gem excluded: " + product);
        }
        var off = NewUser(false); Buy(off, "gem6");
        Check(!Backend.Instance.Boards.Values.Any(b => b.ContainsKey(off.Id)), "disabled purchase excluded");
        off.Entities["MarketLeaderboard>BazaarLeadersConfig"]["Enabled"].AsBool = true;
        Buy(off, "gem1"); Check(Score(off) == 15, "activation does not backfill earlier purchases");
        var noConfig = NewUser(); noConfig.Entities.Remove("MarketLeaderboard>BazaarLeadersConfig"); Buy(noConfig, "gem1");
        Check(!Backend.Instance.Boards.Values.Any(b => b.ContainsKey(noConfig.Id)), "missing settings defaults disabled");

        var recovering = NewUser(); Backend.Instance.FailNext = true; var retry = Buy(recovering, "gem2");
        Check(userCash(recovering) == 235, "publishing failure does not fail delivered purchase");
        Check((bool)State(recovering)["Weeks"]["market_weekly_2026-10-24"]["Pending"], "failed publish durable pending");
        Read(recovering); Check(Score(recovering) == 35, "read retries pending score");
        Backend.Instance.WriteThenFail = true; Buy(recovering, "gem1");
        Check(Score(recovering) == 50, "ambiguous write applied once");
        Read(recovering); Check(Score(recovering) == 50, "retry overwrites absolute total without duplication");
        Market.RecordPurchase(recovering, retry, 35); Check(Score(recovering) == 50, "older receipt cannot regress total");

        var saturdayUtc = new DateTime(2026, 10, 23, 19, 30, 0, DateTimeKind.Utc);
        Check(Week(saturdayUtc.AddTicks(-1)) == "market_weekly_2026-10-17", "Friday last tick uses old week");
        Check(Week(saturdayUtc) == "market_weekly_2026-10-24", "Saturday midnight uses new week at UTC+4:30");
        Check(Week(saturdayUtc.AddDays(7)) == "market_weekly_2026-10-31", "next Saturday resets");
        Check(Week(saturdayUtc, -1) == "market_weekly_2026-10-17", "previous week ID");
        for (int day = 0; day < 7; day++) Check(Week(saturdayUtc.AddDays(day).AddHours(12)) == "market_weekly_2026-10-24", "same week day " + day);
        MarketClock.UtcNow = new DateTime(2026, 10, 30, 19, 30, 0, DateTimeKind.Utc);
        Buy(shopper, "gem2"); Check(Score(shopper, "market_weekly_2026-10-31") == 35, "new week starts from zero");
        Market.RecordPurchase(shopper, first, 15);
        Check(Score(shopper, "market_weekly_2026-10-31") == 35 && Score(shopper) == 1215, "old order never moves to new week");
        var current = Read(shopper); var previous = Read(shopper, "previous_market_weekly");
        Check((string)current["LeaderboardId"] == "market_weekly_2026-10-31", "current response correct");
        Check((string)previous["LeaderboardId"] == "market_weekly_2026-10-24", "previous response correct");
        Check((string)current["StartsAtUtc"] == "2026-10-30T19:30:00Z" && (string)current["EndsAtUtc"] == "2026-11-06T19:30:00Z", "reset dates use accepted server clock");
        Check((string)current["Title"] == "بزرگان بازار" && (string)current["ScoreUnit"] == "Cash", "response identifies purchased banknotes");
        Check(((JArray)previous["rows"]).All(row => row["PlayerInfo"]?["AccountId"] != null && row["Score"] != null), "existing client row shape");
        var scores = ((JArray)previous["rows"]).Select(row => (int)row["Score"]).ToArray();
        Check(scores.SequenceEqual(scores.OrderByDescending(x => x)), "largest buyers rank first");
        Check(typeof(MarketEntityCode).GetMethod("RecordPurchase").GetCustomAttributes(typeof(RPC), false).Length == 0, "client cannot call scoring as RPC");
        MarketClock.UtcNow = MarketClock.UtcNow.AddDays(14);
        Check(((JArray)Read(shopper)["rows"]).Count == 0, "empty future week returns empty rows");
        Console.WriteLine(checks + " market leaderboard checks passed.");
    }
    private static int userCash(User user) { return user.ClientFlexData["Resource"]["Cash"].asInt; }
}
