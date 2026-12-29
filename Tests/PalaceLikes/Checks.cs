public static class Checks
{
    public static PalaceLikesProbe Service = new PalaceLikesProbe();
    public static LeaderboardProbe Board = new LeaderboardProbe();
    private static int assertions;
    private static readonly TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager Store=TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
    private static void Check(bool value,string label){assertions++;if(!value)throw new System.Exception(label);}
    private static User NewUser(string id,int completion)
    {
        var user=new User{Id=id,UniqueId="uid-"+id};user.ProfileFlexData["Stats"]["PalaceCompletionPercent"].asInt=completion;user.ClientFlexData["Resource"]["Cash"].asInt=100;UserManager.Users[id]=user;return user;
    }
    private static async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> Call(User viewer,string id,bool like)
    {
        var response=new RPCResponse();
        if(like)
        {
            var status=await Call(viewer,id,false);
            if((string)status["Status"]!="Success")return status;
            var request=new FlexData();request["AccountId"].asString=id;request["Liked"].asBool=true;request["Revision"].asString=((long)status["Revision"]).ToString();
            Service.SetLike(response,viewer,request);
        }
        else Service.GetStatus(response,viewer,id);
        var finished=await System.Threading.Tasks.Task.WhenAny(response.Completion.Task,System.Threading.Tasks.Task.Delay(5000));
        Check(finished==response.Completion.Task,"RPC completed");return await response.Completion.Task;
    }
    private static async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> Set(User viewer,string id,bool liked,long revision,int? quantity=null)
    {
        var response=new RPCResponse();var request=new FlexData();request["AccountId"].asString=id;request["Liked"].asBool=liked;request["Revision"].asString=revision.ToString();if(quantity.HasValue)request["Quantity"].asString=quantity.Value.ToString();Service.SetLike(response,viewer,request);
        var finished=await System.Threading.Tasks.Task.WhenAny(response.Completion.Task,System.Threading.Tasks.Task.Delay(5000));Check(finished==response.Completion.Task,"Paid RPC completed");return await response.Completion.Task;
    }
    public static void Run(){RunAsync().GetAwaiter().GetResult();}
    private static async System.Threading.Tasks.Task RunAsync()
    {
        var owner=NewUser("owner",50);var a=NewUser("a",0);var b=NewUser("b",0);var locked=NewUser("locked",5);
        var state=await Call(a,owner.Id,false);Check((long)state["Count"]==0 && (bool)state["CanLike"],"Empty eligible palace");
        Check((string)(await Call(owner,owner.Id,true))["Code"]=="OwnPalace","Reject self-like");
        Check((string)(await Call(a,"missing",true))["Code"]=="NotFound","Reject missing account");
        Check((string)(await Call(a,locked.Id,true))["Code"]=="PalaceUnavailable","Reject unavailable palace");
        var first=await Call(a,owner.Id,true);Check((long)first["Count"]==1 && (bool)first["LikedByMe"] && (bool)first["CanLike"],"First like acknowledged");
        Check(Store.LedgerWrites==1,"First like persisted once");
        for(int i=0;i<5;i++){state=await Set(a,owner.Id,true,0);Check((long)state["Count"]==1 && !(bool)state["Changed"],"Duplicate remains one");}
        Check(Store.LedgerWrites==1,"Duplicates never rewrite the private ledger");
        Check(a.ClientFlexData["Resource"]["Cash"].asInt==99 && a.Debits==1,"One debit through the real Avatar helper, including duplicate retries");
        Check(a.ClientFlexData["Resource"]["CashChange"].asString.Contains("Palace Like") && a.ClientFlexData["CashHistory"]["Recent"].asString.Contains("Palace Like"),"Existing CashChange and CashHistory receive the like spend");
        Service=new PalaceLikesProbe();state=await Call(a,owner.Id,false);Check((bool)state["LikedByMe"] && (long)state["Count"]==1,"Restart reads durable deduplication");
        var concurrent=new System.Collections.Generic.List<System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject>>();
        for(int i=0;i<25;i++)concurrent.Add(Set(b,owner.Id,true,0));
        await System.Threading.Tasks.Task.WhenAll(concurrent);state=await Call(a,owner.Id,false);Check((long)state["Count"]==2,"Concurrent same-account taps add one");
        Check(b.Debits==1 && b.ClientFlexData["Resource"]["Cash"].asInt==99,"Concurrent duplicate taps debit once");
        concurrent.Clear();for(int i=0;i<30;i++)concurrent.Add(Call(NewUser("v"+i,0),owner.Id,true));
        await System.Threading.Tasks.Task.WhenAll(concurrent);state=await Call(owner,owner.Id,false);Check((long)state["Count"]==32 && !(bool)state["CanLike"],"Concurrent different users retained");
        UserManager.Users["OWNER_ALIAS"]=owner;state=await Set(a,"OWNER_ALIAS",true,0);Check((long)state["Count"]==32,"Aliases deduplicate by canonical account");
        var second=NewUser("second",30);state=await Call(a,second.Id,true);Check((long)state["Count"]==1,"One like allowed on another palace");
        var c=NewUser("c",0);Store.FailBeforeLedger=true;state=await Call(c,second.Id,true);Check((string)state["Status"]=="Error","Failed durable write returns error");
        state=await Set(c,second.Id,true,0);Check((long)state["Count"]==2,"Retry after failed write adds once");
        Check(c.Debits==1,"Storage outage recovery never charges twice");
        var d=NewUser("d",0);Store.FailAfterLedger=true;state=await Call(d,second.Id,true);Check((string)state["Status"]=="Error","Ambiguous storage acknowledgement returns error");
        state=await Set(d,second.Id,true,0);Check((long)state["Count"]==3 && !(bool)state["Changed"],"Retry after committed lost acknowledgement never double counts");
        Check(d.Debits==1,"Committed lost acknowledgement never debits twice");
        var repair=NewUser("repair",60);Store.FailPublic=true;state=await Call(a,repair.Id,true);Check((long)state["Count"]==1,"Ranking outage does not lose the like");
        Check(!Store.Rows.ContainsKey("palace_likes_all_time/repair"),"Projection failure simulated");Store.FailPublic=false;
        state=await Call(b,repair.Id,false);Check(Store.Rows.ContainsKey("palace_likes_all_time/repair"),"Viewing palace repairs its ranking");
        var corrupt=NewUser("corrupt",40);Store.Rows["palace_likes_ledger_v1/corrupt"]=new StoredRow{Id=corrupt.Id,Metadata="not json"};
        state=await Call(a,corrupt.Id,true);Check((string)state["Status"]=="Error" && Store.Rows["palace_likes_ledger_v1/corrupt"].Metadata=="not json","Corrupt ledger fails closed without resetting voters");
        var row=Store.Rows["palace_likes_all_time/owner"];var metadata=Newtonsoft.Json.Linq.JObject.Parse(row.Metadata);
        Check((long)metadata["PalaceLikes"]==32 && metadata["Voters"]==null && metadata["PalaceCoinsSpent"]==null,"Ranking metadata is exact and excludes private voters");
        await PaymentChecks();
        await RepeatedLikeChecks();
        await QuantityChecks();
        await VariablePriceChecks();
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
        response=new RPCResponse();Board.Read(response,b,"rich_all_time");board=await response.Completion.Task;Check((long)board["rows"][0]["Score"]==123 && (string)board["Type"]=="rich","Rich leaderboard behavior preserved");
        await LeaderboardChecks();
        System.Console.WriteLine(assertions+" palace likes server checks passed.");
    }
    private static async Task<JObject> FetchBoard(User viewer, string board, int page = 1)
    {
        var response = new RPCResponse();
        Board.Read(response, viewer, board, page);
        var reply = response.Completion.Task;
        Check(await Task.WhenAny(reply, Task.Delay(5000)) == reply, "Leaderboard reply deadline");
        Check(response.EchoAttempts == 1, "Exactly one reply");
        return await reply;
    }

    private static async Task LeaderboardChecks()
    {
        const string rich = "rich_all_time";
        const string popular = "palace_likes_all_time";
        Store.Rows.Clear();
        var users = new List<User>();
        for (int index = 0; index < 115; index++)
        {
            var player = NewUser("player" + index, 50);
            player.UniqueId = (1000 + index).ToString();
            player.ProfileFlexData["Progress"]["AccountXP"].asInt = index + 120;
            int score = 1000 - index;
            player.ServerFlexData["GachaSafe"]["InventoryJson"].asString = new JObject { { "PalaceCoinsSpent", score } }.ToString();
            users.Add(player);
            foreach (string id in new[] { rich, popular })
            {
                Store.Rows[id + "/" + player.Id] = new StoredRow {
                    Id = player.Id, Score = score, Metadata = new JObject { { "UniqueId", player.UniqueId } }.ToString()
                };
            }
        }

        var hidden = new[] { 0, 2, 49, 50, 51, 85, 114 };
        var visible = users.Where((user, i) => !hidden.Contains(i)).ToList();
        Entity.Exclusions.asString = " #1000,1002, 1049,1050\u060C1051,1085,1114,1000,,missing ";
        int before = UserManager.UniqueLookups;
        foreach (string board in new[] { popular, rich })
        {
            CustomLeaderboard.RankBase = board == popular ? 0 : 1;
            var viewer = users[100];
            viewer.Version = board == popular ? 1.84 : 1.80;
            for (int page = 1; page <= 3; page++)
            {
                var result = await FetchBoard(viewer, board, page);
                var rows = (JArray)result["rows"];
                int offset = (page - 1) * 50;
                Check(rows.Count == Math.Min(50, visible.Count - offset), "Filtered page is full up to the last row");
                Check(rows.Select(row => (string)row["PlayerInfo"]["AccountId"])
                    .SequenceEqual(visible.Skip(offset).Take(50).Select(player => player.Id)), "Exact order across hidden boundaries");
                Check(rows.Select(row => (int)row["Rank"]).SequenceEqual(Enumerable.Range(offset + 1, rows.Count)), "Continuous ranks");
                if (page != 1) continue;
                Check((int)result["TotalRows"] == visible.Count, "Only ranked exclusions affect the total");
                Check((int)result["MyRank"] == visible.IndexOf(viewer) + 1 && (long)result["MyScore"] == 900, "Own rank outside page");
                var xp = rows[0]["PlayerInfo"]["AccountXP"];
                Check(viewer.Version >= 1.81 ? (int)xp == 121 : xp == null, "Real XP path respects the client version");
            }
            var excluded = await FetchBoard(users[0], board);
            Check((bool)excluded["SelfExcluded"] && (int?)excluded["MyRank"] == null, "Excluded requester has no rank");
            Check(!excluded["rows"].Any(row => (string)row["PlayerInfo"]["AccountId"] == users[0].Id), "Own sync cannot reinsert an excluded row");
            Check(Store.Rows[board + "/" + users[0].Id].Score == 1000, "Exclusion keeps the original score");
        }
        Check(UserManager.UniqueLookups - before == hidden.Count(i => i >= 50) + 1, "Only unresolved IDs need a shared account lookup");
        int lookupCount = UserManager.UniqueLookups;
        Entity.Exclusions.asString = "1001";
        var changed = await FetchBoard(users[0], popular);
        Check((int)changed["MyRank"] == 1 && (int)changed["TotalRows"] == 114, "Edited list applies immediately");
        Check(UserManager.UniqueLookups == lookupCount, "First page exclusions need no account lookup");
        Entity.Exclusions.asString = "";
        var reset = await FetchBoard(users[1], popular);
        Check((int)reset["MyRank"] == 2 && (int)reset["TotalRows"] == 115, "Clearing exclusions restores ranks");
        Entity.Exclusions.asString = string.Join(",", users.Take(56).Select(user => user.UniqueId));
        var many = await FetchBoard(users[56], popular);
        Check((int)many["MyRank"] == 1 && many["rows"].Count() == 50, "More than one hidden page");
        var last = await FetchBoard(users[56], popular, 2);
        Check(last["rows"].Count() == 9 && (string)last["rows"][0]["PlayerInfo"]["AccountId"] == users[106].Id, "Second page after 56 exclusions");

        Entity.FailLeaderboardConfig = true;
        Debug.FailLogging = true;
        foreach (string board in new[] { rich, popular })
        {
            var failed = await FetchBoard(users[1], board);
            Check((string)failed["Status"] == "Error" && !failed["rows"].Any(), "Config fault cannot leak unfiltered rows");
            var closed = new RPCResponse { ThrowOnEcho = true };
            Board.Read(closed, users[1], board);
            Check(closed.EchoAttempts == 1, "Config failure plus disconnect and logger failure");
        }
        foreach (string board in new[] { "daily", "weekly", "monthly", "previous_monthly" })
        {
            var regular = await FetchBoard(users[1], board);
            Check(regular["Status"] == null && regular["SelfExcluded"] == null, "Other boards ignore the settings");
        }
        Entity.FailLeaderboardConfig = false;
        Entity.Exclusions.asString = "1000";
        foreach (double version in new[] { 1.80, 1.84 })
        {
            users[1].Version = version;
            var closed = new RPCResponse { ThrowOnEcho = true };
            Board.Read(closed, users[1], popular);
            await Task.Delay(100);
            Check(closed.EchoAttempts == 1, "Disconnected reader is never retried");
        }
        Debug.FailLogging = false;
        CustomLeaderboard.FailPages = true;
        Check((string)(await FetchBoard(users[1], rich))["Status"] == "Error", "Page exception contained");
        CustomLeaderboard.FailPages = false;
        CustomLeaderboard.DelayPage = true;
        var pending = new RPCResponse();
        Board.Read(pending, users[1], popular);
        var reply = pending.Completion.Task;
        Check(await Task.WhenAny(reply, Task.Delay(4000)) == reply && (string)reply.Result["Status"] == "Error", "Missing page callback times out");
        CustomLeaderboard.DelayPage = false;
        CustomLeaderboard.DelayedPage(new List<CustomLeaderboardRow>());
        await Task.Delay(50);
        Check(pending.EchoAttempts == 1, "Late page callback cannot send another reply");
        Entity.Exclusions.asString = "1092";
        UserManager.DropUniqueCallbacks = true;
        Check((string)(await FetchBoard(users[1], popular))["Status"] == "Error", "Missing lookup callback times out");
        UserManager.DropUniqueCallbacks = false;
        var recovered = await FetchBoard(users[1], popular);
        Check((int)recovered["TotalRows"] == 114, "A failed lookup is retried on the next request");

        // A concurrent refresh can outlive its configuration. Keep both snapshots independent.
        Entity.Exclusions.asString = "1055";
        UserManager.DelayUniqueCallback = true;
        int lookups = UserManager.UniqueLookups;
        var requests = new List<RPCResponse>();
        for (int i = 0; i < 12; i++)
        {
            var rpc = new RPCResponse();
            requests.Add(rpc);
            Board.Read(rpc, users[1], i % 2 == 0 ? rich : popular, 2);
        }
        Check(UserManager.UniqueLookups == lookups + 1, "Concurrent requests share the same lookup");
        UserManager.DelayUniqueCallback = false;
        Entity.Exclusions.asString = "1056";
        var latest = await FetchBoard(users[1], popular, 2);
        Check((string)latest["rows"][5]["PlayerInfo"]["UniqueId"] == "1055", "Changed configuration applies while a lookup is pending");
        var callback = UserManager.PendingLookup;
        await Task.Run(() => { callback(users[55]); callback(users[56]); });
        var completed = Task.WhenAll(requests.Select(rpc => rpc.Completion.Task));
        Check(await Task.WhenAny(completed, Task.Delay(4000)) == completed, "Concurrent reads completed");
        Check(completed.Result.All(data => (string)data["rows"][5]["PlayerInfo"]["UniqueId"] == "1056"),
            "Duplicate callback cannot replace the original lookup");
        Check(requests.All(rpc => rpc.EchoAttempts == 1), "One reply for every concurrent read");
    }

    private static async System.Threading.Tasks.Task PaymentChecks()
    {
        var owner=NewUser("paid-owner",50);var payer=NewUser("paid-payer",0);
        payer.ClientFlexData["Resource"]["Cash"].asInt=2;
        var state=await Set(payer,owner.Id,true,0);
        Check((bool)state["LikedByMe"] && !(bool)state["CanUnlike"] && (long)state["Revision"]==1,"Paid like is permanent and has a server revision");
        state=await Set(payer,owner.Id,false,1);
        Check((string)state["Code"]=="LikeIsPermanent","Old or modified clients cannot withdraw a like");
        state=await Call(payer,owner.Id,false);Check((bool)state["LikedByMe"] && (long)state["Count"]==1 && (long)state["Revision"]==1,"Rejected withdrawal preserves count and revision");
        Check(payer.ClientFlexData["Resource"]["Cash"].asInt==1 && payer.Debits==1,"Rejected withdrawal never refunds or charges");
        Check((long)Newtonsoft.Json.Linq.JObject.Parse(Store.Rows["palace_likes_all_time/"+owner.Id].Metadata)["PalaceLikes"]==1,"Permanent ranking never loses the vote");
        state=await Set(payer,owner.Id,true,0);Check((bool)state["LikedByMe"] && (bool)state["AlreadyLiked"] && payer.Debits==1,"Delayed original like returns already-liked without charging again");
        state=await Set(payer,owner.Id,true,1);Check(!(bool)state["AlreadyLiked"] && (bool)state["Changed"] && (long)state["Count"]==2 && (long)state["Revision"]==2 && payer.Debits==2 && payer.ClientFlexData["Resource"]["Cash"].asInt==0,"A fresh repeated like costs one more banknote and increments count");
        Service=new PalaceLikesProbe();state=await Set(payer,owner.Id,true,1);Check((long)state["Count"]==2 && payer.Debits==2,"Retry deduplication survives service restart");
        payer.ClientFlexData["Resource"]["Cash"].asInt=0;
        state=await Set(payer,NewUser("insufficient-owner",50).Id,true,0);Check((string)state["Code"]=="InsufficientCash" && payer.Debits==2,"Insufficient cash rejects a new palace like");
        state=await Call(payer,owner.Id,false);Check((long)state["Count"]==2 && (bool)state["LikedByMe"],"Insufficient cash never removes previously paid likes");
        var oldResponse=new RPCResponse();Service.Like(oldResponse,payer,owner.Id);state=await oldResponse.Completion.Task;Check((string)state["Code"]=="PaymentConfirmationRequired","Legacy free client cannot bypass payment or be silently charged");
        var single=NewUser("one-banknote",0);single.ClientFlexData["Resource"]["Cash"].asInt=1;
        var other=NewUser("paid-owner-2",50);
        var raced=await System.Threading.Tasks.Task.WhenAll(Set(single,owner.Id,true,0),Set(single,other.Id,true,0));
        Check(raced.Count(x=>(string)x["Status"]=="Success")==1 && single.Debits==1 && single.ClientFlexData["Resource"]["Cash"].asInt==0,"Two different palaces cannot spend the same banknote");
        var before=NewUser("debit-before",0);Entity.FailDebitBefore=true;state=await Set(before,other.Id,true,0);Check((string)state["Status"]=="Error" && before.Debits==0,"Failed debit does not create a vote");
        state=await Set(before,other.Id,true,0);Check((bool)state["LikedByMe"] && before.Debits==1,"Retry after pre-debit failure pays once");
        var after=NewUser("debit-after",0);Entity.FailDebitAfter=true;state=await Set(after,other.Id,true,0);Check((string)state["Status"]=="Error" && after.Debits==1,"Ambiguous debit leaves a recoverable journal");
        new AvatarProbe().DeductCashInternal(after,5,"Buy Avatar");
        state=await Call(after,other.Id,false);Check((bool)state["LikedByMe"] && after.Debits==1 && after.ClientFlexData["Resource"]["Cash"].asInt==94,"Recovery after another purchase preserves balance and finishes only the paid like");
        var legacyOwner=NewUser("legacy-owner",50);var legacy=NewUser("legacy-voter",0);
        Store.Rows["palace_likes_ledger_v1/"+legacyOwner.Id]=new StoredRow {Id=legacyOwner.Id,Score=1,Metadata="{\"Version\":1,\"Voters\":[\"legacy-voter\"]}"};
        state=await Call(legacy,legacyOwner.Id,false);Check((bool)state["LikedByMe"] && (long)state["Revision"]==1 && legacy.Debits==0,"Existing free V1 likes are preserved without retroactive charge");
        state=await Set(legacy,legacyOwner.Id,false,1);Check((string)state["Code"]=="LikeIsPermanent" && legacy.Debits==0,"Migrated V1 like cannot be removed");
        state=await Set(legacy,legacyOwner.Id,true,1);Check((long)state["Count"]==2 && (bool)state["Changed"] && legacy.Debits==1,"A legacy liker can buy another like while keeping the old free one");
        var toggleOwner=NewUser("toggle-owner",50);var toggle=NewUser("toggle-voter",0);
        Store.Rows["palace_likes_ledger_v1/"+toggleOwner.Id]=new StoredRow {Id=toggleOwner.Id,Score=0,Metadata="{\"Version\":2,\"Voters\":[],\"Revisions\":{\"toggle-voter\":2}}"};
        toggle.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asString="{\"toggle-owner\":{\"Revision\":2,\"Liked\":false,\"BeforeCash\":100,\"AfterCash\":100,\"Paid\":true}}";
        state=await Call(toggle,toggleOwner.Id,false);Check((bool)state["LikedByMe"] && (long)state["Count"]==1 && toggle.Debits==0,"Withdrawn V2 vote is restored permanently from retained history without payment");
        Check(toggle.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asString=="{}","Pending old withdrawal is discarded without removing a permanent vote");
        Check((int)Newtonsoft.Json.Linq.JObject.Parse(Store.Rows["palace_likes_ledger_v1/"+toggleOwner.Id].Metadata)["Version"]==4,"Counted V4 migration is persisted in the existing ledger");
        state=await Set(toggle,toggleOwner.Id,true,2);Check((bool)state["Changed"] && toggle.Debits==1 && (long)state["Count"]==2,"Historical restored vote supports a new separately paid like");
    }

    private static async System.Threading.Tasks.Task RepeatedLikeChecks()
    {
        var owner=NewUser("repeat-owner",50);var payer=NewUser("repeat-payer",0);
        for(int i=0;i<5;i++)
        {
            var result=await Set(payer,owner.Id,true,i);
            Check((long)result["Count"]==i+1 && (long)result["Revision"]==i+1 && (bool)result["CanLike"],"Each fresh repeat adds one paid like and stays eligible");
        }
        Check(payer.Debits==5 && payer.ClientFlexData["Resource"]["Cash"].asInt==95,"Five likes cost exactly five banknotes");
        var ledger=Newtonsoft.Json.Linq.JObject.Parse(Store.Rows["palace_likes_ledger_v1/"+owner.Id].Metadata);
        Check(((Newtonsoft.Json.Linq.JArray)ledger["Voters"]).Count==1 && (long)ledger["Counts"][payer.Id]==5,"One liker can contribute multiple likes in the existing ledger");
        Check((long)Newtonsoft.Json.Linq.JObject.Parse(Store.Rows["palace_likes_all_time/"+owner.Id].Metadata)["PalaceLikes"]==5,"Public ranking uses total likes rather than unique voters");
        var retries=new System.Collections.Generic.List<System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject>>();
        for(int i=0;i<20;i++)retries.Add(Set(payer,owner.Id,true,5));
        await System.Threading.Tasks.Task.WhenAll(retries);
        Check(payer.Debits==6 && (long)(await Call(payer,owner.Id,false))["Count"]==6,"Concurrent retries of a repeated purchase still debit and increment once");
        Store.FailBeforeLedger=true;
        var failed=await Set(payer,owner.Id,true,6);
        Check((string)failed["Status"]=="Error" && payer.Debits==7,"A repeated purchase can leave a paid pending journal");
        var recovered=await Set(payer,owner.Id,true,6);
        Check((long)recovered["Count"]==7 && payer.Debits==7,"Recovery of a repeated paid like does not double charge or lose its increment");
        Store.FailAfterLedger=true;
        failed=await Set(payer,owner.Id,true,7);
        Check((string)failed["Status"]=="Error" && payer.Debits==8,"Lost acknowledgement after repeated like commit");
        recovered=await Set(payer,owner.Id,true,7);
        Check((long)recovered["Count"]==8 && payer.Debits==8,"Lost acknowledgement retry preserves the repeated like exactly once");
        var legacyOwner=NewUser("v3-owner",50);var legacy=NewUser("v3-payer",0);
        Store.Rows["palace_likes_ledger_v1/"+legacyOwner.Id]=new StoredRow {Id=legacyOwner.Id,Score=1,Metadata="{\"Version\":3,\"Voters\":[\"v3-payer\"],\"Revisions\":{\"v3-payer\":1}}"};
        recovered=await Call(legacy,legacyOwner.Id,false);
        Check((long)recovered["Count"]==1 && legacy.Debits==0,"Permanent V3 votes migrate without payment or count loss");
        recovered=await Set(legacy,legacyOwner.Id,true,1);
        Check((long)recovered["Count"]==2 && legacy.Debits==1,"A migrated V3 voter can buy a new like");
        var corrupt=NewUser("bad-counts",50);
        Store.Rows["palace_likes_ledger_v1/"+corrupt.Id]=new StoredRow {Id=corrupt.Id,Metadata="{\"Version\":4,\"Voters\":[\"repeat-payer\"],\"Revisions\":{\"repeat-payer\":1},\"Counts\":{\"repeat-payer\":-1}}"};
        failed=await Set(payer,corrupt.Id,true,1);
        Check((string)failed["Status"]=="Error" && payer.Debits==8,"Invalid repeated-count metadata fails before charging");
    }

    private static async System.Threading.Tasks.Task QuantityChecks()
    {
        var owner=NewUser("quantity-owner",50);var payer=NewUser("quantity-payer",0);
        var result=await Set(payer,owner.Id,true,0,5);
        Check((int)result["Protocol"]==4 && (long)result["Count"]==5 && (long)result["Revision"]==1,"Selected quantity adds five likes in one operation");
        Check(payer.Debits==1 && payer.ClientFlexData["Resource"]["Cash"].asInt==95,"Five likes make one five-cash debit through Avatar");
        result=await Set(payer,owner.Id,true,0,99);
        Check((long)result["Count"]==5 && payer.Debits==1 && payer.ClientFlexData["Resource"]["Cash"].asInt==95,"Replaying a quantity request with another quantity cannot pay or add again");
        result=await Set(payer,owner.Id,true,1,3);
        Check((long)result["Count"]==8 && payer.Debits==2 && payer.ClientFlexData["Resource"]["Cash"].asInt==92,"Next confirmed quantity uses its own exact cost");
        Store.FailBeforeLedger=true;result=await Set(payer,owner.Id,true,2,4);
        Check((string)result["Status"]=="Error" && payer.Debits==3 && payer.ClientFlexData["Resource"]["Cash"].asInt==88,"A failed batch write keeps a recoverable four-cash payment");
        result=await Call(payer,owner.Id,false);
        Check((long)result["Count"]==12 && (long)result["Revision"]==3 && payer.Debits==3,"Status recovery commits the whole paid quantity without another debit");
        Store.FailAfterLedger=true;result=await Set(payer,owner.Id,true,3,6);
        Check((string)result["Status"]=="Error" && payer.Debits==4,"Lost acknowledgement after quantity commit");
        result=await Set(payer,owner.Id,true,3,6);
        Check((long)result["Count"]==18 && payer.Debits==4 && payer.ClientFlexData["Resource"]["Cash"].asInt==82,"Retry of committed quantity neither increments nor charges twice");
        var concurrent=new System.Collections.Generic.List<System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject>>();
        for(int i=0;i<12;i++)concurrent.Add(Set(payer,owner.Id,true,4,2));
        await System.Threading.Tasks.Task.WhenAll(concurrent);
        result=await Call(payer,owner.Id,false);
        Check((long)result["Count"]==20 && payer.Debits==5 && payer.ClientFlexData["Resource"]["Cash"].asInt==80,"Concurrent quantity retries commit and charge once");
        var row=Newtonsoft.Json.Linq.JObject.Parse(Store.Rows["palace_likes_all_time/"+owner.Id].Metadata);
        Check((long)row["PalaceLikes"]==20,"Leaderboard publishes the sum of all selected quantities");
        result=await Set(payer,owner.Id,true,5,81);
        Check((string)result["Code"]=="InsufficientCash" && payer.Debits==5,"Insufficient cash rejects the entire quantity without a partial debit");
        foreach(int invalid in new[]{0,-1,int.MinValue})
        {
            result=await Set(payer,owner.Id,true,5,invalid);
            Check((string)result["Code"]=="InvalidRequest" && payer.Debits==5,"Non-positive quantity is rejected before payment");
        }
        result=await Set(payer,owner.Id,true,5,int.MaxValue);
        Check((string)result["Code"]=="InsufficientCash" && payer.Debits==5,"Maximum integer quantity never overflows into a cheap payment");
        var response=new RPCResponse();var request=new FlexData();request["AccountId"].asString=owner.Id;request["Liked"].asBool=true;request["Revision"].asString="5";request["Quantity"].asString="1.5";Service.SetLike(response,payer,request);
        result=await response.Completion.Task;Check((string)result["Code"]=="InvalidRequest" && payer.Debits==5,"Fractional quantity is rejected");
    }

    private static async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> Priced(User viewer,string id,long? revision=null,int quantity=1,string unitCost=null)
    {
        var service=new PricedPalaceLikesProbe();var response=new RPCResponse();
        if(!revision.HasValue)service.GetStatus(response,viewer,id);
        else
        {
            var request=new FlexData();request["AccountId"].asString=id;request["Liked"].asBool=true;request["Revision"].asString=revision.Value.ToString();request["Quantity"].asString=quantity.ToString();
            if(unitCost!=null)request["UnitCost"].asString=unitCost;
            service.SetLike(response,viewer,request);
        }
        var completed=await System.Threading.Tasks.Task.WhenAny(response.Completion.Task,System.Threading.Tasks.Task.Delay(5000));Check(completed==response.Completion.Task,"Variable-price RPC completed");return await response.Completion.Task;
    }
    private static async System.Threading.Tasks.Task VariablePriceChecks()
    {
        var owner=NewUser("priced-owner",50);var payer=NewUser("priced-payer",0);
        var result=await Priced(payer,owner.Id);
        Check((int)result["LikeCost"]==3 && (bool)result["CanLike"],"Configured server price is returned to the client");
        result=await Priced(payer,owner.Id,0,5);
        Check((string)result["Code"]=="PriceChanged" && payer.Debits==0,"A legacy one-cash quote cannot silently pay a changed price");
        result=await Priced(payer,owner.Id,0,5,"3");
        Check((long)result["Count"]==5 && payer.ClientFlexData["Resource"]["Cash"].asInt==85 && payer.Debits==1,"Five hearts at server price three charge exactly fifteen");
        result=await Priced(payer,owner.Id,0,5,"1");
        Check((long)result["Count"]==5 && payer.Debits==1,"Old committed quote still deduplicates after price changes");
        result=await Priced(payer,owner.Id,1,2,"1");
        Check((string)result["Code"]=="PriceChanged" && payer.Debits==1,"An open popup with stale price is rejected before payment");
        result=await Priced(payer,owner.Id,1,2,"3");
        Check((long)result["Count"]==7 && payer.ClientFlexData["Resource"]["Cash"].asInt==79,"Reconfirmation at the new price charges the displayed total");
        result=await Priced(payer,owner.Id,2,int.MaxValue,"3");Check((string)result["Code"]=="InvalidRequest" && payer.Debits==2,"Configured price cannot overflow total cash");
        foreach(bool legacy in new[]{false,true})
        {
            var target=NewUser(legacy?"legacy-price-owner":"pending-price-owner",50);var voter=NewUser(legacy?"legacy-price-voter":"pending-price-voter",0);
            Store.FailBeforeLedger=true;var failed=await Set(voter,target.Id,true,0,4);
            Check((string)failed["Status"]=="Error" && voter.ClientFlexData["Resource"]["Cash"].asInt==96,"Pending payment retains the old confirmed four-cash total");
            if(legacy)
            {
                var payments=Newtonsoft.Json.Linq.JObject.Parse(voter.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asString);
                ((Newtonsoft.Json.Linq.JObject)payments[target.Id]).Remove("UnitCost");voter.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asString=payments.ToString();
            }
            result=await Priced(voter,target.Id);
            Check((long)result["Count"]==4 && voter.Debits==1 && voter.ClientFlexData["Resource"]["Cash"].asInt==96,"Price changes preserve both old and new pending journals without charging again");
            result=await Priced(voter,target.Id,1,2,"3");
            Check((long)result["Count"]==6 && voter.ClientFlexData["Resource"]["Cash"].asInt==90,"Next purchase uses the new price after pending recovery");
        }
    }
}
