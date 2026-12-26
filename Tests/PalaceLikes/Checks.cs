public static class Checks
{
    public static PalaceLikesProbe Service = new PalaceLikesProbe();
    public static LeaderboardProbe Board = new LeaderboardProbe();
    private static int assertions;
    private static readonly TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager Store=TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
    private static void Check(bool value,string label){assertions++;if(!value)throw new System.Exception(label);}
    private static User NewUser(string id,int completion)
    {
        var user=new User{Id=id};user.ProfileFlexData["Stats"]["PalaceCompletionPercent"].asInt=completion;UserManager.Users[id]=user;return user;
    }
    private static async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> Call(User viewer,string id,bool like)
    {
        var response=new RPCResponse();if(like)Service.Like(response,viewer,id);else Service.GetStatus(response,viewer,id);
        var finished=await System.Threading.Tasks.Task.WhenAny(response.Completion.Task,System.Threading.Tasks.Task.Delay(5000));
        Check(finished==response.Completion.Task,"RPC completed");return await response.Completion.Task;
    }
    public static void Run(){RunAsync().GetAwaiter().GetResult();}
    private static async System.Threading.Tasks.Task RunAsync()
    {
        var owner=NewUser("owner",50);var a=NewUser("a",0);var b=NewUser("b",0);var locked=NewUser("locked",5);
        var state=await Call(a,owner.Id,false);Check((long)state["Count"]==0 && (bool)state["CanLike"],"Empty eligible palace");
        Check((string)(await Call(owner,owner.Id,true))["Code"]=="OwnPalace","Reject self-like");
        Check((string)(await Call(a,"missing",true))["Code"]=="NotFound","Reject missing account");
        Check((string)(await Call(a,locked.Id,true))["Code"]=="PalaceUnavailable","Reject unavailable palace");
        var first=await Call(a,owner.Id,true);Check((long)first["Count"]==1 && (bool)first["LikedByMe"] && !(bool)first["CanLike"],"First like acknowledged");
        Check(Store.LedgerWrites==1,"First like persisted once");
        for(int i=0;i<5;i++){state=await Call(a,owner.Id,true);Check((long)state["Count"]==1 && !(bool)state["Added"],"Duplicate remains one");}
        Check(Store.LedgerWrites==1,"Duplicates never rewrite the private ledger");
        Service=new PalaceLikesProbe();state=await Call(a,owner.Id,false);Check((bool)state["LikedByMe"] && (long)state["Count"]==1,"Restart reads durable deduplication");
        var concurrent=new System.Collections.Generic.List<System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject>>();
        for(int i=0;i<25;i++)concurrent.Add(Call(b,owner.Id,true));
        await System.Threading.Tasks.Task.WhenAll(concurrent);state=await Call(a,owner.Id,false);Check((long)state["Count"]==2,"Concurrent same-account taps add one");
        concurrent.Clear();for(int i=0;i<30;i++)concurrent.Add(Call(NewUser("v"+i,0),owner.Id,true));
        await System.Threading.Tasks.Task.WhenAll(concurrent);state=await Call(owner,owner.Id,false);Check((long)state["Count"]==32 && !(bool)state["CanLike"],"Concurrent different users retained");
        UserManager.Users["OWNER_ALIAS"]=owner;state=await Call(a,"OWNER_ALIAS",true);Check((long)state["Count"]==32,"Aliases deduplicate by canonical account");
        var second=NewUser("second",30);state=await Call(a,second.Id,true);Check((long)state["Count"]==1,"One like allowed on another palace");
        var c=NewUser("c",0);Store.FailBeforeLedger=true;state=await Call(c,second.Id,true);Check((string)state["Status"]=="Error","Failed durable write returns error");
        state=await Call(c,second.Id,true);Check((long)state["Count"]==2,"Retry after failed write adds once");
        var d=NewUser("d",0);Store.FailAfterLedger=true;state=await Call(d,second.Id,true);Check((string)state["Status"]=="Error","Ambiguous storage acknowledgement returns error");
        state=await Call(d,second.Id,true);Check((long)state["Count"]==3 && !(bool)state["Added"],"Retry after committed lost acknowledgement never double counts");
        var repair=NewUser("repair",60);Store.FailPublic=true;state=await Call(a,repair.Id,true);Check((long)state["Count"]==1,"Ranking outage does not lose the like");
        Check(!Store.Rows.ContainsKey("palace_likes_all_time/repair"),"Projection failure simulated");Store.FailPublic=false;
        state=await Call(b,repair.Id,false);Check(Store.Rows.ContainsKey("palace_likes_all_time/repair"),"Viewing palace repairs its ranking");
        var corrupt=NewUser("corrupt",40);Store.Rows["palace_likes_ledger_v1/corrupt"]=new StoredRow{Id=corrupt.Id,Metadata="not json"};
        state=await Call(a,corrupt.Id,true);Check((string)state["Status"]=="Error" && Store.Rows["palace_likes_ledger_v1/corrupt"].Metadata=="not json","Corrupt ledger fails closed without resetting voters");
        var row=Store.Rows["palace_likes_all_time/owner"];var metadata=Newtonsoft.Json.Linq.JObject.Parse(row.Metadata);
        Check((long)metadata["PalaceLikes"]==32 && metadata["Voters"]==null && metadata["PalaceCoinsSpent"]==null,"Ranking metadata is exact and excludes private voters");
        Store.Rows.Clear();
        for(int i=0;i<65;i++)await Board.SetPalaceLikesScore("rank"+i,1000-i,Board.CreatePalaceLikesMetadata(NewUser("rank"+i,50)));
        var response=new RPCResponse();Board.Read(response,UserManager.Users["rank60"],"palace_likes_all_time");var board=await response.Completion.Task;
        Check(((Newtonsoft.Json.Linq.JArray)board["rows"]).Count==50,"All-time top 50");Check((int)board["MyRank"]==61 && (long)board["MyScore"]==940,"Own rank outside top 50");
        Check((string)board["Type"]=="palace_likes" && (string)board["ScoreUnit"]=="Like","All-time palace response contract");
        response=new RPCResponse();Board.Read(response,UserManager.Users["rank0"],"palace_likes_all_time");board=await response.Completion.Task;Check((int)board["MyRank"]==1,"Own rank in podium");
        await Board.SetPalaceLikesScore("exact",16777217,Board.CreatePalaceLikesMetadata(NewUser("exact",40)));
        response=new RPCResponse();Board.Read(response,UserManager.Users["exact"],"palace_likes_all_time");board=await response.Completion.Task;
        Check((long)board["rows"][0]["Score"]==16777217,"Exact integer survives float leaderboard storage");
        Store.Rows.Clear();response=new RPCResponse();Board.Read(response,a,"palace_likes_all_time");board=await response.Completion.Task;Check(((Newtonsoft.Json.Linq.JArray)board["rows"]).Count==0 && (long)board["MyScore"]==0,"Empty leaderboard contract");
        await Store.SetValue("rich_all_time",a.Id,100,"{\"PalaceCoinsSpent\":123,\"Nickname\":\"A\"}");
        response=new RPCResponse();Board.Read(response,a,"rich_all_time");board=await response.Completion.Task;Check((long)board["rows"][0]["Score"]==123 && (string)board["Type"]=="rich","Rich leaderboard behavior preserved");
        System.Console.WriteLine(assertions+" palace likes server checks passed.");
    }
}
