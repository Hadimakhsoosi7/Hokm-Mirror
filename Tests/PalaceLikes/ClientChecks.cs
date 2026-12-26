public static class ClientChecks
{
    private static int assertions;
    private static void Check(bool value,string label){assertions++;if(!value)throw new System.Exception(label);}
    private static void Tick(ProfilePalaceLikesUI ui)=>typeof(ProfilePalaceLikesUI).GetMethod("Update",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(ui,null);
    private static string State(string id,long count,bool liked=false,bool own=false,bool available=true)=>new Newtonsoft.Json.Linq.JObject{{"Status","Success"},{"AccountId",id},{"Count",count},{"LikedByMe",liked},{"CanLike",!liked&&!own&&available},{"Available",available}}.ToString();
    private static Tetra.Request Last=>Tetra.TetraServer.Requests[Tetra.TetraServer.Requests.Count-1];
    private static ProfilePalaceLikesUI UI(out UnityEngine.UI.Button button,out TMPro.TMP_Text label)
    {
        var ui=new ProfilePalaceLikesUI();button=new UnityEngine.UI.Button();label=new TMPro.TMP_Text();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(ProfilePalaceLikesUI).GetField("likeButton",flags).SetValue(ui,button);typeof(ProfilePalaceLikesUI).GetField("countText",flags).SetValue(ui,label);return ui;
    }
    public static void Run()
    {
        Tetra.TetraServer.Requests.Clear();
        UnityEngine.UI.Button button;TMPro.TMP_Text label;var ui=UI(out button,out label);
        ui.Show("palace");Check(Last.Method=="GetStatus"&&Last.Entity=="PalaceLikes","Status RPC uses dedicated entity");Check(!button.interactable,"Disabled while loading");
        Last.Reply(State("palace",0));Check(label.text=="…","Callback never mutates Unity UI before Update");Tick(ui);Check(button.interactable&&label.text=="۰","Initial live count and eligibility");
        int requests=Tetra.TetraServer.Requests.Count;button.Click();button.onClick.Invoke();Check(Tetra.TetraServer.Requests.Count==requests+1&&Last.Method=="Like","Rapid taps send one RPC");
        int changed=0;PalaceLikesClient.Changed+=()=>changed++;var like=Last;like.Reply(State("palace",1,true));like.Reply(State("palace",1,true));Tick(ui);Check(changed==1,"Duplicate transport callback delivered once");Check(label.text=="۱"&&!button.interactable,"Confirmed like disables button");
        ui.Show("owner");Last.Reply(State("owner",4,false,true));Tick(ui);Check(!button.interactable&&label.text=="۴","Owner sees total but cannot like");
        ui.Show("A");var old=Last;ui.Show("B");var current=Last;current.Reply(State("B",7));old.Reply(State("A",99));Tick(ui);Check(label.text=="۷","Stale response cannot overwrite newer queued response");
        ui.Clear();Check(!ui.gameObject.activeSelf&&!button.interactable,"Clear hides and disables likes UI");old.Reply(State("A",999));ui.Show("C");Last.Reply(State("C",2));Tick(ui);Check(label.text=="۲","Closed profile callbacks never leak to next profile");
        button.Click();Last.Reply(null,false);Tick(ui);Check(Last.Method=="GetStatus"&&!button.interactable,"Lost like reply triggers reconciliation");Last.Reply(State("C",3,true));Tick(ui);Check(label.text=="۳"&&!button.interactable,"Reconciliation learns committed like without incrementing locally");
        ui.Show("timeout");Last.Reply(State("timeout",0));Tick(ui);button.Click();UnityEngine.Time.unscaledTime+=16;Tick(ui);Check(Last.Method=="GetStatus","Like timeout also re-reads server state");Last.Reply(State("timeout",1,true));Tick(ui);Check(label.text=="۱","Timeout reconciliation count");
        ui.Show("network");Last.Reply(null,false);Tick(ui);Check(label.text=="—"&&button.interactable,"Fetch failure offers a status retry");button.Click();Check(Last.Method=="GetStatus","Retry on unknown state does not send a like");Last.Reply(State("network",0,false,false,false));Tick(ui);Check(!ui.gameObject.activeSelf,"Unavailable palace hides likes UI");
        PalaceLikeState parsed=null;PalaceLikesClient.GetStatus("bad",v=>parsed=v);Last.Reply("not json");Check(!parsed.Success,"Malformed reply rejected");PalaceLikesClient.GetStatus("bad",v=>parsed=v);Last.Reply(State("bad",-1));Check(!parsed.Success,"Negative count rejected");
        Tetra.TetraServer.EntityManager.Disabled=true;PalaceLikesClient.GetStatus("bad",v=>parsed=v);Check(!parsed.Success,"Missing server entity fails gracefully");Tetra.TetraServer.EntityManager.Disabled=false;
        Check(PalaceLikesClient.FormatCount(12345)=="۱۲,۳۴۵","Persian count formatting");
        var manager=new Tetra.LeaderboardManager();typeof(Tetra.LeaderboardManager).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(manager,null);
        int updates=0;manager.OnPalaceLikesLeaderboardUpdated+=()=>updates++;
        manager.FetchPalaceLikesLeaderboard();var first=Last;manager.FetchPalaceLikesLeaderboard();var second=Last;
        Check(((Tetra.Data.FlexData)second.Payload)["Type"].asString=="palace_likes","Permanent palace leaderboard request type");
        second.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":8,\"PlayerInfo\":{\"AccountId\":\"new\",\"Nickname\":\"N\"}}]}");first.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":99,\"PlayerInfo\":{\"AccountId\":\"old\"}}]}");
        Check(manager.PalaceLikesRows.Count==1&&manager.PalaceLikesRows[0].AccountId=="new"&&updates==1,"Latest leaderboard request wins");
        manager.FetchRichLeaderboard();var rich=Last;manager.FetchPalaceLikesLeaderboard();var popular=Last;
        rich.Reply("{\"rows\":[{\"Rank\":1,\"Score\":123,\"PlayerInfo\":{\"AccountId\":\"rich\"}}]}");popular.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":4,\"PlayerInfo\":{\"AccountId\":\"popular\"}}]}");
        Check(manager.RichRows[0].AccountId=="rich"&&manager.PalaceLikesRows[0].AccountId=="popular","Rich and popular data remain independent");
        manager.FetchPalaceLikesLeaderboard();Last.Reply("{\"rows\":[{\"Rank\":1,\"PlayerInfo\":{\"AccountId\":\"monthly\"}}]}");Check(manager.PalaceLikesRows.Count==0,"Old server monthly fallback cannot masquerade as palace likes");
        System.Console.WriteLine(assertions+" palace likes client checks passed.");
    }
}
