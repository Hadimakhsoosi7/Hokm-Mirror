public static class ClientChecks
{
    private static int assertions;
    private const System.Reflection.BindingFlags Fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    private static void Check(bool value,string label){assertions++;if(!value)throw new System.Exception(label);}
    private static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Fields).SetValue(obj,value);
    private static void Tick(ProfilePalaceLikesUI ui)=>typeof(ProfilePalaceLikesUI).GetMethod("Update",Fields).Invoke(ui,null);
    private static string State(string id,long count,bool liked=false,bool own=false,bool available=true,long revision=0,bool alreadyLiked=false,bool changed=false,bool walletChanged=false,int unitCost=1)=>new Newtonsoft.Json.Linq.JObject{{"Status","Success"},{"Protocol",4},{"LikeCost",unitCost},{"Revision",revision},{"AccountId",id},{"Count",count},{"LikedByMe",liked},{"CanLike",!own&&available},{"CanUnlike",false},{"AlreadyLiked",alreadyLiked},{"Changed",changed},{"WalletChanged",walletChanged},{"Available",available}}.ToString();
    private static Tetra.Request Last=>Tetra.TetraServer.Requests[Tetra.TetraServer.Requests.Count-1];
    private static UnityEngine.UI.Button confirm,close,backdrop,decrease,increase,sharedConfirm;
    private static UnityEngine.GameObject payPanel,sharedPayPanel,storePanel;
    private static TMPro.TextMeshProUGUI price,sharedPrice,sharedDescription;
    private static RTLTMPro.RTLTextMeshPro sharedTitle;
    private static UnityEngine.MonoBehaviour titleLocalizer;
    private static CashPaymentQuantitySelector selector;
    private static TMPro.TMP_Text quantityLabel;
    private static UnityEngine.UI.Image heart;
    private static UnityEngine.Sprite empty,filled;
    private static ProfilePalaceLikeAnimation celebration;
    private static void OpenPayment(ProfilePalaceLikesUI ui,UnityEngine.UI.Button button,int? unitCost=null)
    {
        var state=(PalaceLikeState)typeof(ProfilePalaceLikesUI).GetField("state",Fields).GetValue(ui);
        int before=Tetra.TetraServer.Requests.Count;
        button.Click();
        if(state==null||Tetra.TetraServer.Requests.Count==before)return;
        Check(Last.Method=="GetStatus","Each payment refreshes its server quote before opening");
        Last.Reply(State(state.AccountId,state.Count,state.LikedByMe,available:state.Available,revision:state.Revision,unitCost:unitCost??state.LikeCost));
        Tick(ui);
    }
    private static void SharedPaymentUI()
    {
        var manager=new NotEnoughCurrencyManager();NotEnoughCurrencyManager.Instance=manager;
        sharedPayPanel=new UnityEngine.GameObject();storePanel=new UnityEngine.GameObject();sharedConfirm=new UnityEngine.UI.Button();
        sharedPrice=new TMPro.TextMeshProUGUI{text="unchanged"};sharedDescription=new TMPro.TextMeshProUGUI();sharedTitle=new RTLTMPro.RTLTextMeshPro{text="عنوان اصلی"};titleLocalizer=new UnityEngine.MonoBehaviour();sharedTitle.Components.Add(titleLocalizer);
        Set(manager,"payWithCashPanel",sharedPayPanel);Set(manager,"goToStorePanel",storePanel);Set(manager,"confirmPayWithCashButton",sharedConfirm);Set(manager,"coinShortageText",sharedDescription);Set(manager,"cashCostText",sharedPrice);Set(manager,"payWithCashTitleText",sharedTitle);
        sharedPayPanel.SetActive(false);storePanel.SetActive(false);
    }
    private static ProfilePalaceLikesUI UI(out UnityEngine.UI.Button button,out TMPro.TMP_Text label)
    {
        var ui=new ProfilePalaceLikesUI();button=new UnityEngine.UI.Button();label=new TMPro.TMP_Text();heart=new UnityEngine.UI.Image();empty=new UnityEngine.Sprite();filled=new UnityEngine.Sprite();celebration=new ProfilePalaceLikeAnimation();
        Set(ui,"likeButton",button);Set(ui,"countText",label);Set(ui,"heartImage",heart);Set(ui,"emptyHeart",empty);Set(ui,"filledHeart",filled);Set(ui,"celebration",celebration);
        var payment=new ProfilePalaceLikePaymentUI();payPanel=payment.gameObject;confirm=new UnityEngine.UI.Button();close=new UnityEngine.UI.Button();backdrop=new UnityEngine.UI.Button();price=new TMPro.TextMeshProUGUI();
        selector=new CashPaymentQuantitySelector();decrease=new UnityEngine.UI.Button();increase=new UnityEngine.UI.Button();quantityLabel=new TMPro.TMP_Text();
        Set(selector,"quantityText",quantityLabel);Set(selector,"decreaseButton",decrease);Set(selector,"increaseButton",increase);selector.gameObject.SetActive(false);
        Set(payment,"quantitySelector",selector);Set(payment,"cashCostText",price);Set(payment,"confirmButton",confirm);Set(payment,"closeButton",close);Set(payment,"backdropButton",backdrop);Set(ui,"paymentPanel",payment);payment.Hide();
        return ui;
    }
    public static void Run()
    {
        Tetra.TetraServer.Requests.Clear();SharedPaymentUI();
        CheckLikes();CheckDedicatedQuantity();CheckVariablePrice();CheckSharedPayment();CheckReadFailures();CheckLeaderboard();
    }
    private static void CheckLikes()
    {
        UnityEngine.UI.Button button;TMPro.TMP_Text label;var ui=UI(out button,out label);
        ui.Show("palace");Check(Last.Method=="GetStatus"&&Last.Entity=="PalaceLikes"&&!button.interactable,"Status uses dedicated entity and blocks clicks while loading");
        Last.Reply(State("palace",0));Check(label.text=="…","RPC never mutates UI before main-thread Update");Tick(ui);Check(button.interactable&&label.text=="۰"&&heart.sprite==empty,"Initial count and hollow heart");
        OpenPayment(ui,button);int requests=Tetra.TetraServer.Requests.Count;Check(payPanel.activeSelf&&!sharedPayPanel.activeSelf&&price.text=="۱"&&Tetra.TetraServer.Requests.Count==requests,"Heart opens the profile-owned payment panel before sending a payment mutation");
        Check(sharedPrice.text=="unchanged"&&sharedTitle.text=="عنوان اصلی"&&titleLocalizer.enabled,"Dedicated payment never changes shared popup text or localization");
        confirm.Click();confirm.onClick.Invoke();Check(Tetra.TetraServer.Requests.Count==requests+1&&Last.Method=="SetLike","Confirmation and rapid taps send one RPC");
        int changed=0;PalaceLikesClient.Changed+=()=>changed++;var request=Last;request.Reply(State("palace",1,true,revision:1,changed:true,walletChanged:true));request.Reply(State("palace",1,true,revision:1,changed:true,walletChanged:true));Tick(ui);
        Check(changed==1&&label.text=="۱"&&heart.sprite==filled&&CurrencyManager.Refreshes>0,"Successful paid reply updates once and refreshes wallet");Check(celebration.Plays==1&&button.interactable,"A paid like celebrates once and allows another purchase");
        OpenPayment(ui,button);Check(payPanel.activeSelf&&selector.Quantity==1&&!sharedPayPanel.activeSelf,"Repeated likes reopen the same profile payment at one");confirm.Click();Check(((Tetra.Data.FlexData)Last.Payload)["Revision"].asString=="1","Repeat uses latest server revision");Last.Reply(State("palace",2,true,revision:2,changed:true,walletChanged:true));Tick(ui);Check(label.text=="۲"&&celebration.Plays==2,"New paid repeat increments and celebrates");
        ui.Show("owner");Last.Reply(State("owner",4,false,true));Tick(ui);Check(!button.interactable&&label.text=="۴","Owner sees total but cannot like");
        int plays=celebration.Plays;ui.Show("liked");Last.Reply(State("liked",8,true));Tick(ui);Check(heart.sprite==filled&&celebration.Plays==plays,"Opening an already-liked profile does not celebrate");OpenPayment(ui,button);Check(payPanel.activeSelf,"Previously liked profile can buy more likes");close.Click();Check(!payPanel.activeSelf,"Close button dismisses the dedicated panel");
        ui.Show("duplicate");Last.Reply(State("duplicate",0));Tick(ui);OpenPayment(ui,button);confirm.Click();plays=celebration.Plays;Last.Reply(State("duplicate",1,true,revision:1,alreadyLiked:true));Tick(ui);Check(label.text=="۱"&&celebration.Plays==plays&&ComingSoonController.Instance.Messages==0,"Duplicate revision never celebrates or shows an old one-time warning");
        ui.Show("A");var old=Last;ui.Show("B");var current=Last;current.Reply(State("B",7));old.Reply(State("A",99));Tick(ui);Check(label.text=="۷","Stale response cannot replace a newer profile");
        OpenPayment(ui,button);ui.Show("C");requests=Tetra.TetraServer.Requests.Count;confirm.onClick.Invoke();Check(!payPanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Switching profile closes confirmation and invalidates its callback");Last.Reply(State("C",2));Tick(ui);
        OpenPayment(ui,button);confirm.Click();Last.Reply(null,false);Tick(ui);Check(Last.Method=="GetStatus"&&!button.interactable,"Lost paid reply reconciles without an automatic second payment");Last.Reply(State("C",3,true,revision:1,walletChanged:true));Tick(ui);Check(label.text=="۳"&&button.interactable,"Reconciliation reads the committed count");
        ui.Show("timeout");Last.Reply(State("timeout",0));Tick(ui);OpenPayment(ui,button);confirm.Click();UnityEngine.Time.unscaledTime+=16;Tick(ui);Check(Last.Method=="GetStatus","Payment timeout also reconciles");Last.Reply(State("timeout",1,true));Tick(ui);Check(label.text=="۱","Timeout reconciliation learns committed count");
        ui.Show("clear");Last.Reply(State("clear",0));Tick(ui);OpenPayment(ui,button);ui.Clear();requests=Tetra.TetraServer.Requests.Count;confirm.onClick.Invoke();Check(!ui.gameObject.activeSelf&&!payPanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Clearing profile hides its payment and prevents a stale charge");
    }
    private static void CheckDedicatedQuantity()
    {
        UnityEngine.UI.Button like;TMPro.TMP_Text count;var ui=UI(out like,out count);ui.Show("bulk");Last.Reply(State("bulk",0));Tick(ui);OpenPayment(ui,like);
        Check(selector.Quantity==1&&quantityLabel.text=="۱"&&!decrease.interactable&&price.text=="۱","Quantity defaults to one and cannot decrease below it");int requests=Tetra.TetraServer.Requests.Count;
        for(int i=0;i<4;i++)increase.Click();Check(selector.Quantity==5&&price.text=="۵"&&quantityLabel.text=="۵"&&Tetra.TetraServer.Requests.Count==requests,"Plus updates quantity and total without sending a request");decrease.Click();Check(selector.Quantity==4&&price.text=="۴","Minus updates quantity and total");increase.Click();
        confirm.Click();confirm.onClick.Invoke();Check(Tetra.TetraServer.Requests.Count==requests+1&&((Tetra.Data.FlexData)Last.Payload)["Quantity"].asString=="5","Selected quantity is sent once");Last.Reply(State("bulk",5,true,revision:1,changed:true,walletChanged:true));Tick(ui);Check(count.text=="۵"&&!payPanel.activeSelf&&!selector.gameObject.activeSelf,"Batch result updates count and closes owned controls");
        OpenPayment(ui,like);Check(selector.Quantity==1&&price.text=="۱","New confirmation resets quantity");requests=Tetra.TetraServer.Requests.Count;backdrop.Click();Check(!payPanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Backdrop cancels without sending a payment");
        CurrencyManager.Cash=2;OpenPayment(ui,like);for(int i=0;i<4;i++)increase.Click();requests=Tetra.TetraServer.Requests.Count;confirm.Click();Check(storePanel.activeSelf&&!payPanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Missing cash uses standard shortage flow without changing shared payment");CurrencyManager.Cash=100;
        ui.Show("server-shortage");Last.Reply(State("server-shortage",0));Tick(ui);OpenPayment(ui,like);for(int i=0;i<4;i++)increase.Click();confirm.Click();Last.Reply("{\"Status\":\"Error\",\"Code\":\"InsufficientCash\"}");Tick(ui);Check(storePanel.activeSelf&&Last.Method=="GetStatus","Server-confirmed shortage also reconciles through existing flow");Last.Reply(State("server-shortage",0));Tick(ui);
        var flags=Fields;var panel=(ProfilePalaceLikePaymentUI)typeof(ProfilePalaceLikesUI).GetField("paymentPanel",flags).GetValue(ui);OpenPayment(ui,like);ui.gameObject.SetActive(false);requests=Tetra.TetraServer.Requests.Count;confirm.onClick.Invoke();Check(!panel.gameObject.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Closing the whole profile also cancels payment");
    }
    private static void CheckVariablePrice()
    {
        UnityEngine.UI.Button like;TMPro.TMP_Text count;var ui=UI(out like,out count);
        ui.Show("variable-price");Last.Reply(State("variable-price",0,unitCost:2));Tick(ui);
        Check(like.interactable,"Positive server price other than one is accepted");
        OpenPayment(ui,like,3);
        Check(price.text=="۳"&&selector.Quantity==1,"Fresh server price replaces the cached price before opening");
        for(int i=0;i<4;i++)increase.Click();
        Check(price.text=="۱۵"&&selector.Quantity==5,"Five hearts at three cash show fifteen on the payment button");
        confirm.Click();var payload=(Tetra.Data.FlexData)Last.Payload;
        Check(payload["UnitCost"].asString=="3"&&payload["Quantity"].asString=="5","Payment carries the exact displayed unit price and quantity");
        Last.Reply("{\"Status\":\"Error\",\"Code\":\"PriceChanged\"}");Tick(ui);
        Check(Last.Method=="GetStatus"&&!payPanel.activeSelf,"Price change fetches a new quote without charging again");
        Last.Reply(State("variable-price",0,unitCost:4));Tick(ui);
        Check(payPanel.activeSelf&&price.text=="۴"&&selector.Quantity==1,"Changed server price requires a new visible confirmation");
        CurrencyManager.Cash=7;increase.Click();int requests=Tetra.TetraServer.Requests.Count;confirm.Click();
        Check(storePanel.activeSelf&&Tetra.TetraServer.Requests.Count==requests,"Shortage uses the full price of the selected hearts");CurrencyManager.Cash=100;
        OpenPayment(ui,like, int.MaxValue);
        Check(!increase.interactable&&price.text==PalaceLikesClient.FormatCount(int.MaxValue),"Maximum server price cannot overflow quantity or total");close.Click();
        foreach(int invalid in new[]{0,-1})
        {
            ui.Show("invalid-price");Last.Reply(State("invalid-price",0,unitCost:invalid));Tick(ui);Check(!like.interactable,"Non-positive price disables payment");
        }
        PalaceLikeState state=null;PalaceLikesClient.GetStatus("fractional",value=>state=value);
        var response=Newtonsoft.Json.Linq.JObject.Parse(State("fractional",0));response["LikeCost"]=2.5;Last.Reply(response.ToString());Check(!state.CanLike,"Fractional currency price cannot be silently rounded");
    }
    private static void CheckSharedPayment()
    {
        int confirms=0;NotEnoughCurrencyManager.Instance.ConfirmCashPayment(1,"ordinary",()=>confirms++,title:"عنوان دیگر");Check(sharedPayPanel.activeSelf&&sharedTitle.text=="عنوان دیگر"&&!titleLocalizer.enabled,"Shared optional title API still works for other payment callers");sharedConfirm.onClick.Invoke();sharedConfirm.onClick.Invoke();Check(confirms==1&&sharedTitle.text=="عنوان اصلی"&&titleLocalizer.enabled,"Shared payment still debounces and restores its own title");
        NotEnoughCurrencyManager.Instance.HandleCoinShortage(200,_=>{},null,0,100);Check(sharedDescription.text.Contains("سکه کم داری")&&sharedPrice.text=="1"&&sharedTitle.text=="عنوان اصلی","Other payments retain their standard description, amount and title");
        NotEnoughCurrencyManager.Instance.ConfirmCashPayment(1,"test",()=>{},title:"test");sharedPayPanel.SetActive(false);typeof(NotEnoughCurrencyManager).GetMethod("Update",Fields).Invoke(NotEnoughCurrencyManager.Instance,null);Check(sharedTitle.text=="عنوان اصلی"&&titleLocalizer.enabled,"Cancelling a shared payment restores its title");
    }
    private static void CheckReadFailures()
    {
        UnityEngine.UI.Button button;TMPro.TMP_Text label;var ui=UI(out button,out label);ui.Show("network");Last.Reply(null,false);Tick(ui);Check(label.text=="—"&&button.interactable,"Status failure offers a retry");button.Click();Check(Last.Method=="GetStatus","Unknown state retries status without opening payment");Last.Reply(State("network",0,available:false));Tick(ui);Check(!ui.gameObject.activeSelf,"Unavailable palace hides likes UI");
        PalaceLikeState state=null;PalaceLikesClient.GetStatus("bad",v=>state=v);Last.Reply("not json");Check(!state.Success,"Malformed response fails safely");PalaceLikesClient.GetStatus("bad",v=>state=v);Last.Reply(State("bad",-1));Check(!state.Success,"Negative count rejected");PalaceLikesClient.GetStatus("old",v=>state=v);Last.Reply("{\"Status\":\"Success\",\"AccountId\":\"old\",\"Count\":3,\"CanLike\":true}");Check(state.Success&&!state.CanLike&&!state.SupportsPaidLikes,"Old server cannot bypass quantity-payment protocol");
        Tetra.TetraServer.EntityManager.Disabled=true;PalaceLikesClient.GetStatus("bad",v=>state=v);Check(!state.Success,"Missing server entity fails gracefully");Tetra.TetraServer.EntityManager.Disabled=false;Check(PalaceLikesClient.FormatCount(12345)=="۱۲,۳۴۵","Persian count formatting");
    }
    private static void CheckLeaderboard()
    {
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
