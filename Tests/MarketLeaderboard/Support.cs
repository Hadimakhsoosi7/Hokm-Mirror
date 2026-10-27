using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

public static class MarketClock { public static DateTime UtcNow = new DateTime(2026, 10, 27, 10, 0, 0, DateTimeKind.Utc); }
public static class Debug { public static readonly List<string> Logs = new List<string>(); public static void Log(object value) { Logs.Add(value.ToString()); } }
namespace TetraEngine.Data
{
    public class FlexData
    {
        private object value;
        private readonly Dictionary<string, FlexData> children = new Dictionary<string, FlexData>();
        public FlexData this[string key] { get { if (!children.ContainsKey(key)) children[key] = new FlexData(); return children[key]; } set { children[key] = value; } }
        public string asString { get { return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture); } set { this.value = value; } }
        public string asStringDef(string fallback) { return value == null ? fallback : asString; }
        public int asInt { get { return value == null ? 0 : Convert.ToInt32(value); } set { this.value = value; } }
        public int asIntDef(int fallback) { return value == null ? fallback : asInt; }
        public bool asBool { get { return value != null && Convert.ToBoolean(value); } set { this.value = value; } }
        public float asFloat { get { return value == null ? 0 : Convert.ToSingle(value); } set { this.value = value; } }
        public float asFloatDef(float fallback) { return value == null ? fallback : asFloat; }
        public DateTime asDatetime { get { return (DateTime)value; } set { this.value = value; } }
        public DateTime asDatetimeDef(DateTime fallback) { return value == null ? fallback : asDatetime; }
        public JObject ToJObject() { var result = new JObject(); foreach (var item in children) { var child = item.Value; result[item.Key] = child.value != null ? new JValue(child.value) : child.ToJObject(); } return result; }
        public void Merge(FlexData other) { foreach (var item in other.children) { if (item.Value.value != null) this[item.Key].value = item.Value.value; else this[item.Key].Merge(item.Value); } }
    }
}
namespace TetraEngine.Runtime
{
    public class RuntimeBridge {}
    [AttributeUsage(AttributeTargets.Method)] public class RPC : Attribute {}
    public class RPCResponse { public JObject Value; public void Echo(object data) { Value = data is TetraEngine.Data.FlexData ? ((TetraEngine.Data.FlexData)data).ToJObject() : (JObject)data; } }
    public class Prop { public bool AsBool; }
    public class Entity
    {
        public readonly Dictionary<string, Prop> Properties = new Dictionary<string, Prop>();
        public Prop this[string name] { get { return Properties[name]; } }
        public Func<string, object[], object> Handler;
        public object Invoke(string name, object[] args) { return Handler(name, args); }
    }
    public class User
    {
        public string Id = Guid.NewGuid().ToString(), UniqueId = "unique", Nickname = "Player";
        public readonly TetraEngine.Data.FlexData ClientFlexData = new TetraEngine.Data.FlexData(), ProfileFlexData = new TetraEngine.Data.FlexData(), ServerFlexData = new TetraEngine.Data.FlexData();
        public readonly Dictionary<string, Entity> Entities = new Dictionary<string, Entity>();
        public Entity GetEntity(string name, string group) { Entity result; return Entities.TryGetValue(group + ">" + name, out result) ? result : null; }
        public int Commits;
        public void CommitServerFlexData(TetraEngine.Data.FlexData diff) { ServerFlexData.Merge(diff); Commits++; }
        public void Analytics(string name, float value, string product, string gateway) {}
    }
    public class Purchase { public string ProductId, OrderId, AccountId, Gateway; public double PriceIRR; }
    public class CustomLeaderboardRow { public string entityId, metaData; public float score; public int deltaRank; }
    public class CustomLeaderboard
    {
        private readonly string name;
        public CustomLeaderboard(string name) { this.name = name; }
        public void TopList(int count, Action<List<CustomLeaderboardRow>> callback)
        {
            var backend = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            callback(backend.Boards[name].Values.OrderByDescending(row => row.score).ThenBy(row => row.entityId).Take(count).ToList());
        }
    }
    public static class CustomLeaderboardManager
    {
        public static void Get(string name, Action<CustomLeaderboard> callback)
        {
            callback(TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance.Boards.ContainsKey(name) ? new CustomLeaderboard(name) : null);
        }
    }
}
namespace TetraGameServerEngine.modules.custom_leaderboard.logic
{
    public class CustomLeaderboardManager
    {
        public static readonly CustomLeaderboardManager Instance = new CustomLeaderboardManager();
        public readonly Dictionary<string, Dictionary<string, TetraEngine.Runtime.CustomLeaderboardRow>> Boards = new Dictionary<string, Dictionary<string, TetraEngine.Runtime.CustomLeaderboardRow>>();
        public bool FailNext, WriteThenFail;
        public Task SetValue(string board, string id, float score, string metadata)
        {
            if (FailNext) { FailNext = false; throw new Exception("simulated failure"); }
            if (!Boards.ContainsKey(board)) Boards[board] = new Dictionary<string, TetraEngine.Runtime.CustomLeaderboardRow>();
            Boards[board][id] = new TetraEngine.Runtime.CustomLeaderboardRow { entityId = id, score = score, metaData = metadata };
            if (WriteThenFail) { WriteThenFail = false; throw new Exception("simulated ambiguous result"); }
            return Task.CompletedTask;
        }
    }
}
