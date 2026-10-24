// Compile with the project's real FlexData.cs, CurrencyManager.cs and ProgressManager.cs.
// Transport and Unity logging are replaced; FlexData event propagation is real.
using System;
using Tetra.Data;

namespace UnityEngine { public static class Debug { public static void Log(object x) {} public static void LogError(object x) {} } }
namespace UnityEngine.Networking { }
namespace Tetra.Core { public class SString { public string Value; public SString(string value) { Value = value; } } }
namespace Tetra.Data
{
    public class RPCCallBack { public bool Success = true; public string Value = "{}"; public string Error = ""; }
    public class Entity
    {
        public string group, name;
        public void RPC(string method, Action<RPCCallBack> callback, params object[] args) { callback?.Invoke(new RPCCallBack()); }
    }
}
namespace Tetra
{
    public static class TetraServer
    {
        public static string AccountId = "A";
        public static System.Globalization.CultureInfo formatCultureInfo = System.Globalization.CultureInfo.InvariantCulture;
        public static FlexData ClientFlexData = new FlexData(), ProfileFlexData = new FlexData();
        public static event Action OnLoginToServer;
        public static void Login() { OnLoginToServer?.Invoke(); }
        public static void CheckSyncClientFlexData(Action done) { done(); }
        public static void CheckSyncProfileFlexData(Action done) { done(); }
        public static class EntityManager { public static Entity GetEntity(string a, string b) { return new Entity(); } }
    }
}

public static class ClientDataRegression
{
    private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
    public static void Main()
    {
        var resources = Tetra.TetraServer.ClientFlexData["Resource"];
        var progress = Tetra.TetraServer.ProfileFlexData["Progress"];
        resources["Coin"].asInt = 700; resources["Cash"].asInt = 20;
        progress["XP"].asInt = 200; progress["Trophy"].asInt = 10;
        CurrencyManager.Init(); ProgressManager.Init();
        int coin = -1, xp = -1, trophy = -1, coinEvents = 0;
        CurrencyManager.OnCoinChanged += n => { coin = n; coinEvents++; };
        ProgressManager.OnXpChanged += n => xp = n;
        ProgressManager.OnTrophyChanged += n => trophy = n;
        resources["Coin"].asInt = 650;
        progress["XP"].asInt = 350; progress["Trophy"].asInt = 9;
        Check(coin == 650 && xp == 350 && trophy == 9, "Container event must read changed child, not container.asInt");
        Tetra.TetraServer.ClientFlexData = new FlexData();
        Tetra.TetraServer.ProfileFlexData = new FlexData();
        Check(CurrencyManager.Coin == 650 && ProgressManager.XP == 350 && ProgressManager.Trophy == 9, "Missing sync values must retain last valid values");
        Tetra.TetraServer.Login();
        CurrencyManager.Init(); ProgressManager.Init(); CurrencyManager.Init(); ProgressManager.Init();
        int before = coinEvents;
        Tetra.TetraServer.ClientFlexData["Resource"]["Coin"].asInt = 600;
        Tetra.TetraServer.ProfileFlexData["Progress"]["XP"].asInt = 400;
        Tetra.TetraServer.ProfileFlexData["Progress"]["Trophy"].asInt = 0;
        Check(coin == 600 && xp == 400 && trophy == 0, "Reconnect must observe replacement domains and accept real zero");
        Check(coinEvents == before + 1, "Repeated menu Init must not duplicate subscriptions");
        resources["Coin"].asInt = 1; progress["XP"].asInt = 1;
        Check(coin == 600 && xp == 400, "Old domain callbacks must be detached");
        Tetra.TetraServer.AccountId = "B";
        Tetra.TetraServer.ClientFlexData = new FlexData(); Tetra.TetraServer.ProfileFlexData = new FlexData();
        Check(CurrencyManager.Coin == 0 && ProgressManager.XP == 0 && ProgressManager.Trophy == 0, "New account must not inherit previous cached balances");
        Console.WriteLine("PASS: actual FlexData child events, missing-data cache, reconnect rebinding, real zero, no duplicate events, detached old domains, account isolation.");
    }
}
