using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

public class RPCAttribute : Attribute { }
public class RPCResponse
{
    public readonly TaskCompletionSource<JObject> Completion = new TaskCompletionSource<JObject>();
    public void Echo(object value) { if (!Completion.TrySetResult((JObject)value)) throw new Exception("Duplicate RPC reply"); }
}
public class FlexData
{
    private readonly Dictionary<string,FlexData> fields = new Dictionary<string,FlexData>();
    public FlexData this[string name] { get { if (!fields.ContainsKey(name)) fields[name] = new FlexData(); return fields[name]; } }
    public string asString;
    public int asInt;
    public bool asBool;
    public string asStringDef(string fallback) { return asString ?? fallback; }
    public int asIntDef(int fallback) { return asInt; }
    public bool asBoolDef(bool fallback) { return asBool; }
}
public class User
{
    public string Id;
    public double Version = 1.80;
    public FlexData ProfileFlexData = new FlexData();
    public FlexData ClientFlexData = new FlexData();
    public FlexData ServerFlexData = new FlexData();
    public int Debits;
    public void Analytics(string name,int amount,string reason) { }
    public Entity GetEntity(string name,string group) { return new Entity(name); }
}
public static class UserManager
{
    public static readonly ConcurrentDictionary<string,User> Users = new ConcurrentDictionary<string,User>();
    public static void Get(string id,Action<User> callback) { User user; Users.TryGetValue(id,out user); callback(user); }
}
public class Entity
{
    public static bool FailDebitBefore, FailDebitAfter;
    private readonly string name;
    public Entity(string value) { name=value; }
    public object Invoke(string method,object[] args)
    {
        if(name=="Leaderboard" && method=="CreatePalaceLikesMetadata") return Checks.Board.CreatePalaceLikesMetadata((User)args[0]);
        if(name=="Leaderboard" && method=="SetPalaceLikesScore") return Checks.Board.SetPalaceLikesScore((string)args[0],(long)args[1],(string)args[2]);
        if(name=="PalaceLikes" && method=="SyncLeaderboard") return Checks.Service.SyncLeaderboard((User)args[0]);
        if(name=="Avatar" && method=="DeductCashInternal")
        {
            if(FailDebitBefore){FailDebitBefore=false;throw new Exception("Payment transport failed");}
            var user=(User)args[0];new AvatarProbe().DeductCashInternal(user,(int)args[1],(string)args[2]);user.Debits++;
            if(FailDebitAfter){FailDebitAfter=false;throw new Exception("Lost debit acknowledgement");}
            return null;
        }
        throw new Exception("Unexpected server invocation "+name+"."+method);
    }
}
public static class Debug { public static void Log(object value) { } }
public class StoredRow { public string Id, Metadata; public float Score; }
namespace TetraGameServerEngine.modules.custom_leaderboard.logic
{
    public class CustomLeaderboardManager
    {
        public static readonly CustomLeaderboardManager Instance = new CustomLeaderboardManager();
        public System.Threading.Tasks.Task<long> GetEntriesCount(string board)
        {
            return System.Threading.Tasks.Task.FromResult((long)Sorted(board).Count);
        }
        public readonly ConcurrentDictionary<string,StoredRow> Rows = new ConcurrentDictionary<string,StoredRow>();
        public bool FailBeforeLedger, FailAfterLedger, FailPublic;
        public int LedgerWrites;
        public Task<string> GetMetaData(string board,string id)
        {
            StoredRow row;return Task.FromResult(Rows.TryGetValue(board+"/"+id,out row)?row.Metadata:null);
        }
        public async Task SetValue(string board,string id,float score,string metadata)
        {
            await Task.Delay(1);
            bool ledger=board=="palace_likes_ledger_v1";
            if(ledger && FailBeforeLedger) {FailBeforeLedger=false;throw new Exception("Storage unavailable");}
            if(!ledger && FailPublic)throw new Exception("Projection unavailable");
            Rows[board+"/"+id]=new StoredRow {Id=id,Score=score,Metadata=metadata};
            if(ledger)Interlocked.Increment(ref LedgerWrites);
            if(ledger && FailAfterLedger) {FailAfterLedger=false;throw new Exception("Lost storage acknowledgement");}
        }
        public List<StoredRow> Sorted(string board)
        {
            return Rows.Where(p=>p.Key.StartsWith(board+"/",StringComparison.Ordinal)).Select(p=>p.Value).OrderByDescending(r=>r.Score).ThenBy(r=>r.Id,StringComparer.Ordinal).ToList();
        }
    }
}
public class CustomLeaderboardRow {public string entityId,metaData;public int rank,deltaRank;public float score;}
public class CustomLeaderboard
{
    private readonly string board;
    public CustomLeaderboard(string id){board=id;}
    private List<CustomLeaderboardRow> Rows()
    {
        return TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance.Sorted(board).Select((r,i)=>new CustomLeaderboardRow {entityId=r.Id,metaData=r.Metadata,score=r.Score,rank=i}).ToList();
    }
    public void TopList(int count,Action<List<CustomLeaderboardRow>> callback){callback(Rows().Take(count).ToList());}
    public void GetPagination(int page,int size,Action<List<CustomLeaderboardRow>> callback)
    {
        callback(Rows().Skip((page-1)*size).Take(size).ToList());
    }
    public void GetItem(string id,Action<CustomLeaderboardRow> callback){callback(Rows().FirstOrDefault(r=>r.entityId==id));}
}
public static class CustomLeaderboardManager
{
    public static void Get(string id,Action<CustomLeaderboard> callback)
    {
        callback(TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance.Sorted(id).Count==0?null:new CustomLeaderboard(id));
    }
}
public partial class LeaderboardProbe
{
    private string GenerateLeaderboardMetaData(User user,long coins)
    {
        return new JObject {{"Nickname","Player "+user.Id},{"UniqueId",user.Id},{"PalaceCoinsSpent",coins},{"ProfileFlexData",new JObject()}}.ToString();
    }
    private void EchoLeaderboardWithAccountXp(RPCResponse response,JObject result,JArray rows){response.Echo(result);}
    private JObject RichResult(){return new JObject {{"Type","rich"},{"MyRank",null},{"MyScore",null}};}
    public void Read(RPCResponse response,User user,string board){ReadPlayerLeaderboard(response,user,board);}
    public void Open(RPCResponse response,User user){OpenPalaceLikesLeaderboard(response,user);}
}
