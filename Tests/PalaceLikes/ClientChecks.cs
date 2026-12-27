public static class ClientChecks
{
    private static int assertions;
    private static string lastCheck;
    private static void Check(bool value,string label){assertions++;lastCheck=label;if(!value)throw new System.Exception(label);}
    private static void Tick(ProfilePalaceLikesUI ui)=>typeof(ProfilePalaceLikesUI).GetMethod("Update",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(ui,null);
    private static string State(string id,long count,bool liked=false,bool own=false,bool available=true,long revision=0,bool alreadyLiked=false,bool changed=false,bool walletChanged=false)=>new Newtonsoft.Json.Linq.JObject{{"Status","Success"},{"Protocol",3},{"LikeCost",1},{"Revision",revision},{"AccountId",id},{"Count",count},{"LikedByMe",liked},{"CanLike",!own&&available},{"CanUnlike",false},{"AlreadyLiked",alreadyLiked},{"Changed",changed},{"WalletChanged",walletChanged},{"Available",available}}.ToString();
    private static UnityEngine.UI.Button confirm;
    private static UnityEngine.GameObject payPanel,storePanel;
    private static TMPro.TextMeshProUGUI description,price;
    private static RTLTMPro.RTLTextMeshPro title;
    private static UnityEngine.MonoBehaviour titleLocalizer;
    private static void TickPayment()=>typeof(NotEnoughCurrencyManager).GetMethod("Update",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(NotEnoughCurrencyManager.Instance,null);
    private static UnityEngine.UI.Image heart;
    private static UnityEngine.Sprite empty,filled;
    private static ProfilePalaceLikeAnimation celebration;
    private static void PaymentUI()
    {
        var ui=new NotEnoughCurrencyManager();NotEnoughCurrencyManager.Instance=ui;
        confirm=new UnityEngine.UI.Button();payPanel=new UnityEngine.GameObject();storePanel=new UnityEngine.GameObject();description=new TMPro.TextMeshProUGUI();price=new TMPro.TextMeshProUGUI();
        payPanel.SetActive(false);storePanel.SetActive(false);
        title=new RTLTMPro.RTLTextMeshPro();title.text="عنوان اصلی";titleLocalizer=new UnityEngine.MonoBehaviour();title.Components.Add(titleLocalizer);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(NotEnoughCurrencyManager).GetField("payWithCashPanel",flags).SetValue(ui,payPanel);
        typeof(NotEnoughCurrencyManager).GetField("payWithCashTitleText",flags).SetValue(ui,title);
        typeof(NotEnoughCurrencyManager).GetField("goToStorePanel",flags).SetValue(ui,storePanel);
        typeof(NotEnoughCurrencyManager).GetField("confirmPayWithCashButton",flags).SetValue(ui,confirm);
        typeof(NotEnoughCurrencyManager).GetField("coinShortageText",flags).SetValue(ui,description);
        typeof(NotEnoughCurrencyManager).GetField("cashCostText",flags).SetValue(ui,price);
    }
    private static void Confirm(){confirm.Click();}
    private static Tetra.Request Last=>Tetra.TetraServer.Requests[Tetra.TetraServer.Requests.Count-1];
    private static ProfilePalaceLikesUI UI(out UnityEngine.UI.Button button,out TMPro.TMP_Text label)
    {
        var ui=new ProfilePalaceLikesUI();button=new UnityEngine.UI.Button();label=new TMPro.TMP_Text();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(ProfilePalaceLikesUI).GetField("likeButton",flags).SetValue(ui,button);typeof(ProfilePalaceLikesUI).GetField("countText",flags).SetValue(ui,label);
        heart=new UnityEngine.UI.Image();empty=new UnityEngine.Sprite();filled=new UnityEngine.Sprite();
        typeof(ProfilePalaceLikesUI).GetField("heartImage",flags).SetValue(ui,heart);typeof(ProfilePalaceLikesUI).GetField("emptyHeart",flags).SetValue(ui,empty);typeof(ProfilePalaceLikesUI).GetField("filledHeart",flags).SetValue(ui,filled);
        celebration=new ProfilePalaceLikeAnimation();typeof(ProfilePalaceLikesUI).GetField("celebration",flags).SetValue(ui,celebration);return ui;
    }
    public static void Run()
    {
        try { RunChecks(); }
        catch (System.Exception error) { throw new System.Exception("After check '"+lastCheck+"': "+error.Message,error); }
    }
    private static void RunChecks()
    {
        Tetra.TetraServer.Requests.Clear();
        PaymentUI();
        UnityEngine.UI.Button button;TMPro.TMP_Text label;var ui=UI(out button,out label);
        ui.Show("palace");Check(Last.Method=="GetStatus"&&Last.Entity=="PalaceLikes","Status RPC uses dedicated entity");Check(!button.interactable,"Disabled while loading");
        Last.Reply(State("palace",0));Check(label.text=="…","Callback never mutates Unity UI before Update");Tick(ui);Check(button.interactable&&label.text=="۰","Initial live count and eligibility");
        Check(heart.sprite==empty,"Unliked state uses the hollow heart");
        Check(celebration.Plays==0,"Opening a profile never celebrates");
        int requests=Tetra.TetraServer.Requests.Count;button.Click();Check(Tetra.TetraServer.Requests.Count==requests&&payPanel.activeSelf&&price.text=="1"&&description.text.Contains("۱ اسکناس"),"Existing payment popup opens before any charge");Check(title.text=="لایک قصر"&&!titleLocalizer.enabled,"Paid-like title overrides the authored localized title");Confirm();Check(title.text=="عنوان اصلی"&&titleLocalizer.enabled,"Payment completion restores title and localization");button.onClick.Invoke();Check(Tetra.TetraServer.Requests.Count==requests+1&&Last.Method=="SetLike","Rapid taps send one RPC");
        int changed=0;PalaceLikesClient.Changed+=()=>changed++;var like=Last;like.Reply(State("palace",1,true,revision:1,changed:true,walletChanged:true));like.Reply(State("palace",1,true,revision:1,changed:true,walletChanged:true));Tick(ui);Check(changed==1,"Duplicate transport callback delivered once");Check(label.text=="۱"&&button.interactable,"Confirmed like stays clickable for another paid like");
        Check(heart.sprite==filled&&CurrencyManager.Refreshes>0,"Confirmed paid like fills heart and refreshes wallet");
        Check(celebration.Plays==1,"Confirmed like celebrates once despite duplicate transport callbacks");
        int confirms=0;NotEnoughCurrencyManager.Instance.ConfirmCashPayment(1,"test",()=>confirms++);confirm.onClick.Invoke();confirm.onClick.Invoke();Check(confirms==1,"Shared confirmation debounces double submit");
        requests=Tetra.TetraServer.Requests.Count;payPanel.SetActive(false);int messages=ComingSoonController.Instance.Messages;button.Click();
        Check(Tetra.TetraServer.Requests.Count==requests&&payPanel.activeSelf&&title.text=="لایک قصر","Repeated like opens a fresh one-cash confirmation without sending a mutation yet");
        Check(heart.sprite==filled&&label.text=="۱"&&celebration.Plays==1,"Pending repeat keeps the current count and heart");
        Confirm();Check(((Tetra.Data.FlexData)Last.Payload)["Revision"].asString=="1","Repeat uses the latest server revision");
        Last.Reply(State("palace",2,true,revision:2,changed:true,walletChanged:true));Tick(ui);
        Check(label.text=="۲"&&heart.sprite==filled&&celebration.Plays==2,"Each newly paid like increments and celebrates once");
        Check(ComingSoonController.Instance.Messages==messages,"Repeated likes never show the old one-time-only warning");
        button.Click();payPanel.SetActive(false);TickPayment();Check(title.text=="عنوان اصلی"&&titleLocalizer.enabled,"Cancelling through popup deactivation restores the title");
        ui.Show("owner");Last.Reply(State("owner",4,false,true));Tick(ui);Check(!button.interactable&&label.text=="۴","Owner sees total but cannot like");
        int playsBeforeOpen=celebration.Plays;ui.Show("already-liked");Last.Reply(State("already-liked",8,true));Tick(ui);Check(celebration.Plays==playsBeforeOpen,"Opening an already-liked palace does not replay the effect");
        messages=ComingSoonController.Instance.Messages;requests=Tetra.TetraServer.Requests.Count;button.Click();Check(heart.sprite==filled&&ComingSoonController.Instance.Messages==messages&&Tetra.TetraServer.Requests.Count==requests&&payPanel.activeSelf,"Persisted likes can open another paid confirmation");
        ui.Show("other-device");Last.Reply(State("other-device",0));Tick(ui);button.Click();Confirm();int playsBeforeDuplicate=celebration.Plays;messages=ComingSoonController.Instance.Messages;Last.Reply(State("other-device",1,true,false,true,1,true));Tick(ui);
        Check(heart.sprite==filled&&label.text=="۱"&&ComingSoonController.Instance.Messages==messages&&celebration.Plays==playsBeforeDuplicate,"A duplicate revision returns the server count without a warning or duplicate celebration");
        ui.Show("A");var old=Last;ui.Show("B");var current=Last;current.Reply(State("B",7));old.Reply(State("A",99));Tick(ui);Check(label.text=="۷","Stale response cannot overwrite newer queued response");
        ui.Clear();Check(!ui.gameObject.activeSelf&&!button.interactable,"Clear hides and disables likes UI");old.Reply(State("A",999));ui.Show("C");Last.Reply(State("C",2));Tick(ui);Check(label.text=="۲","Closed profile callbacks never leak to next profile");
        int playsBeforeRecovery=celebration.Plays;button.Click();Confirm();Last.Reply(null,false);Tick(ui);Check(Last.Method=="GetStatus"&&!button.interactable,"Lost like reply triggers reconciliation");Check(celebration.Plays==playsBeforeRecovery,"A failed reply never celebrates optimistically");Last.Reply(State("C",3,true,revision:1,walletChanged:true));Tick(ui);Check(label.text=="۳"&&button.interactable,"Reconciliation learns committed like without incrementing locally");Check(celebration.Plays==playsBeforeRecovery+1,"A recovered pending paid like celebrates once");
        ui.Show("timeout");Last.Reply(State("timeout",0));Tick(ui);button.Click();Confirm();UnityEngine.Time.unscaledTime+=16;Tick(ui);Check(Last.Method=="GetStatus","Like timeout also re-reads server state");Last.Reply(State("timeout",1,true));Tick(ui);Check(label.text=="۱","Timeout reconciliation count");
        ui.Show("network");Last.Reply(null,false);Tick(ui);Check(label.text=="—"&&button.interactable,"Fetch failure offers a status retry");button.Click();Check(Last.Method=="GetStatus","Retry on unknown state does not send a like");Last.Reply(State("network",0,false,false,false));Tick(ui);Check(!ui.gameObject.activeSelf,"Unavailable palace hides likes UI");
        PalaceLikeState parsed=null;PalaceLikesClient.GetStatus("bad",v=>parsed=v);Last.Reply("not json");Check(!parsed.Success,"Malformed reply rejected");PalaceLikesClient.GetStatus("bad",v=>parsed=v);Last.Reply(State("bad",-1));Check(!parsed.Success,"Negative count rejected");
        ui.Show("stale-confirm");Last.Reply(State("stale-confirm",0));Tick(ui);button.Click();ui.Show("new-profile");requests=Tetra.TetraServer.Requests.Count;Confirm();Check(Tetra.TetraServer.Requests.Count==requests,"Confirming after switching profile cannot pay for the old palace");
        Last.Reply(State("new-profile",0));Tick(ui);CurrencyManager.Cash=0;requests=Tetra.TetraServer.Requests.Count;button.Click();Check(storePanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Insufficient local cash uses the existing store popup without a mutation");CurrencyManager.Cash=100;
        ui.Show("server-shortage");Last.Reply(State("server-shortage",0));Tick(ui);int playsBeforeShortage=celebration.Plays;button.Click();Confirm();Last.Reply("{\"Status\":\"Error\",\"Code\":\"InsufficientCash\"}");Tick(ui);Check(storePanel.activeSelf&&Last.Method=="GetStatus","Server-confirmed shortage uses the same shortage flow and reconciles state");
        Last.Reply(State("server-shortage",0));Tick(ui);Check(celebration.Plays==playsBeforeShortage,"Insufficient funds never celebrate");
        PalaceLikesClient.GetStatus("old-server",v=>parsed=v);Last.Reply("{\"Status\":\"Success\",\"AccountId\":\"old-server\",\"Count\":3,\"CanLike\":true,\"Available\":true}");Check(parsed.Success&&!parsed.CanLike&&!parsed.SupportsPaidLikes,"Old server cannot bypass the paid protocol");
        NotEnoughCurrencyManager.Instance.HandleCoinShortage(200,_=>{},null,0,100);Check(description.text.Contains("سکه کم داری")&&price.text=="1","Existing coin-shortage title and description are restored after paid-like confirmation");
        NotEnoughCurrencyManager.Instance.ConfirmCashPayment(1,"test",()=>{},title:"عنوان دیگر");
        NotEnoughCurrencyManager.Instance.gameObject.SetActive(false);
        Check(title.text=="عنوان اصلی"&&titleLocalizer.enabled,"Disabling the payment manager also restores title and localization");
        NotEnoughCurrencyManager.Instance.gameObject.SetActive(true);
        Tetra.TetraServer.EntityManager.Disabled=true;PalaceLikesClient.GetStatus("bad",v=>parsed=v);Check(!parsed.Success,"Missing server entity fails gracefully");Tetra.TetraServer.EntityManager.Disabled=false;
        Check(PalaceLikesClient.FormatCount(12345)=="۱۲,۳۴۵","Persian count formatting");
        var manager=new Tetra.LeaderboardManager();typeof(Tetra.LeaderboardManager).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(manager,null);
        int updates=0;manager.OnPalaceLikesLeaderboardUpdated+=()=>updates++;
        manager.FetchPalaceLikesLeaderboard();var first=Last;manager.FetchPalaceLikesLeaderboard();var second=Last;
        Check(((Tetra.Data.FlexData)second.Payload)["Type"].asString=="palace_likes","Permanent palace leaderboard request type");
        second.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":8,\"PlayerInfo\":{\"AccountId\":\"new\",\"Nickname\":\"N\"}}]}");first.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":99,\"PlayerInfo\":{\"AccountId\":\"old\"}}]}");
        Check(manager.PalaceLikesRows.Count==1&&manager.PalaceLikesRows[0].AccountId=="new"&&updates==1,"Latest leaderboard request wins");
        manager.FetchRichLeaderboard();var rich=Last;manager.FetchPalaceLikesLeaderboard();var popular=Last;
        rich.Reply("{\"Type\":\"rich\",\"rows\":[{\"Rank\":1,\"Score\":123,\"PlayerInfo\":{\"AccountId\":\"rich\"}}]}");popular.Reply("{\"Type\":\"palace_likes\",\"rows\":[{\"Rank\":1,\"Score\":4,\"PlayerInfo\":{\"AccountId\":\"popular\"}}]}");
        Check(manager.RichRows[0].AccountId=="rich"&&manager.PalaceLikesRows[0].AccountId=="popular","Rich and popular data remain independent");
        manager.FetchPalaceLikesLeaderboard();Last.Reply("{\"rows\":[{\"Rank\":1,\"PlayerInfo\":{\"AccountId\":\"monthly\"}}]}");Check(manager.PalaceLikesRows.Count==0,"Old server monthly fallback cannot masquerade as palace likes");
        System.Console.WriteLine(assertions+" palace likes client checks passed.");
    }
}
