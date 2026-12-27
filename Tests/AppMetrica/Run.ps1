param([switch]$Development)
$ErrorActionPreference='Stop'
$source=Get-Content -Raw -Encoding utf8 $PSScriptRoot/../../Assets/_Scripts/Analytics/PlayerEngagementAnalytics.cs
$manager=Get-Content -Raw -Encoding utf8 $PSScriptRoot/../../Assets/_Scripts/Analytics/AnalyticsManager.cs
$mock=@'
namespace UnityEngine {
public class MonoBehaviour { public static void DontDestroyOnLoad(object o){} }
public class GameObject {public string name;public GameObject(string s){name=s;} public static object component; public T AddComponent<T>() where T:new(){var result=new T();component=result;return result;}}
public class TextAsset {public string text;}
public static class Resources {public static T Load<T>(string name)=>default;}
public static class Application {public static Action lowMemory;public static string identifier;public static bool isEditor;}
public static class Time {public static double realtimeSinceStartupAsDouble=10;}
public static class PlayerPrefs {static System.Collections.Generic.Dictionary<string,string> data=new();public static string GetString(string k,string d)=>data.TryGetValue(k,out var v)?v:d; public static void SetString(string k,string v){data[k]=v;}public static bool HasKey(string k)=>data.ContainsKey(k);public static int GetInt(string k,int d=0)=>data.TryGetValue(k,out var v)?int.Parse(v):d;public static void SetInt(string k,int n){data[k]=n.ToString();} public static void Save(){}}
public static class JsonUtility {public static T FromJson<T>(string s)=>default;public static string ToJson(object v)=>"";}
public static class Debug {public static void LogWarning(string s){}}
}
namespace UnityEngine.SceneManagement {public static class SceneManager {public static Action<Scene,LoadSceneMode> sceneLoaded;public static Scene GetActiveScene()=>new Scene{name="Menu"};}}
public class FooterMenu {public static FooterMenu Instance; public static Action TabChanged;public int CurrentTab;public bool CanvasReady;public bool IsShopVisible=>CanvasReady && CurrentTab==0;}
public static class ShopManager { public static string ActiveStore=>"web"; }
public static class ProgressManager {public static int CurrentLevel=>1;}
public static class ShopUIManager {public static int GetCoinRewardAmount(string p)=>0;public static int GetCashRewardAmount(string p)=>0;}
public class GameModeConfig {public int entryCost;public string modeName;public CurrencyType entryType;}
public enum CurrencyType {Coin,Cash}
public static class TableConfigManager {public static GameModeConfig[] LoadedModes;}
public static class MatchmakingManager {public static bool IsFriendlyMatch;public static GameModeConfig CurrentMode;}
public static class CurrencyManager {public static Action<int> OnCoinChanged,OnCashChanged;}
namespace UnityEngine {
public enum RuntimeInitializeLoadType {BeforeSceneLoad}
public class RuntimeInitializeOnLoadMethodAttribute:System.Attribute{public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){}}
public class AndroidJavaObject:IDisposable{public T Call<T>(string s,params object[] args)=>default;public void Dispose(){}}
public class AndroidJavaClass:AndroidJavaObject{public AndroidJavaClass(string name){} public T GetStatic<T>(string s)=>default;}
public struct Hash128{public static string Compute(string s)=>s;}
}
namespace UnityEngine.SceneManagement {public struct Scene {public string name;public int buildIndex;}public enum LoadSceneMode{Single}}
public static class PrefsKeys {public const string TermsAccepted="a";}
namespace GameAnalyticsSDK{public static class GameAnalytics{public static void Initialize(){}}}
namespace Newtonsoft.Json {public enum NullValueHandling{Ignore}public class JsonSerializerSettings{public NullValueHandling NullValueHandling;}public static class JsonConvert{public static string SerializeObject(object o,object settings)=>o.ToString();}}
namespace Io.AppMetrica.Profile{
public class Attribute{public static Attribute CustomString(string k)=>new();public static Attribute CustomBoolean(string k)=>new();public static Attribute CustomNumber(string k)=>new();public static Attribute CustomCounter(string k)=>new();public Attribute WithValue(object v)=>this;public Attribute WithDelta(int v)=>this;}
public class UserProfile {public UserProfile Apply(Attribute a)=>this;}
}
namespace Io.AppMetrica{
public class AppMetricaConfig{public AppMetricaConfig(string s){} public bool FirstActivationAsUpdate,LocationTracking,SessionsAutoTrackingEnabled,CrashReporting,NativeCrashReporting,RevenueAutoTrackingEnabled;public int DispatchPeriodSeconds;public string UserProfileID;}
public class Revenue{public Revenue(long n,string currency){}public string ProductID;public int Quantity;}
public static class AppMetrica{public static int revenues;public static bool IsActivated()=>false;public static void Activate(object a){}public static List<string> names=new();
public static Dictionary<string,string> values=new();
public static string last;
public static void ReportEvent(string name,string param=null){names.Add(name);values[name]=last=param;}public static void ReportRevenue(Revenue r){revenues++;}public static void ReportUserProfile(object p){}}
}
public static class AndroidChecks {
static void Check(bool value,string label){if(!value)throw new Exception(label);}
public static string Run(){
AnalyticsManager.InitializeAppMetrica(true);
#if DEVELOPMENT_BUILD
Check(AppMetrica.names.Count==0 && !AnalyticsManager.Track("test"),"development blocked");
return "OK development without key";
#endif
var names=AppMetrica.names;
var values=AppMetrica.values;

var free=new GameModeConfig();var paid=new GameModeConfig{entryCost=100};var cash=new GameModeConfig{entryCost=10,entryType=CurrencyType.Cash};
TableConfigManager.LoadedModes=new[]{free};
CurrencyManager.OnCoinChanged(0); CurrencyManager.OnCashChanged(0);
Check(!names.Contains("no_affordable_table"),"free only");
TableConfigManager.LoadedModes=new[]{free,paid,cash,new GameModeConfig{modeName="Friendly",entryCost=1}};
PlayerEngagementAnalytics.Snapshot();
Check(names.Contains("no_affordable_table"),"free plus paid");
int count=names.Count;PlayerEngagementAnalytics.Snapshot(); Check(names.Count==count,"duplicate");
CurrencyManager.OnCoinChanged(100);
Check(names.Contains("balance_recovered") && names.Contains("low_balance"),"recovery");
CurrencyManager.OnCashChanged(60);
Check(AppMetrica.last.Contains("paid_group = high"),"cash");
PlayerEngagementAnalytics.Match(1,"Hokm",null,1,4,null);
PlayerEngagementAnalytics.TurnChanged(true);Time.realtimeSinceStartupAsDouble+=3;PlayerEngagementAnalytics.InvalidCard();PlayerEngagementAnalytics.CardSent();
PlayerEngagementAnalytics.Round(true,false,true,0,0);
for(int i=1;i<=9;i++) PlayerEngagementAnalytics.Interaction(true,i,false);
PlayerEngagementAnalytics.Match(1,"Hokm",true,1,4,2);
Check(names.FindAll(x=>x=="interaction_summary").Count==6,"top five");
Check(names.Contains("mode_summary"),"mode");
Check(names.FindAll(x=>x=="turn_summary").Count==1,"summary");
Check(PlayerEngagementAnalytics.IsDuplicateConnectionEvent("match_reconnected"),"unpaired");
AnalyticsManager.Track("match_disconnected",null);
Check(PlayerEngagementAnalytics.IsDuplicateConnectionEvent("match_disconnected"),"duplicate disconnect");
AnalyticsManager.Track("match_reconnected",null);
Check(names.Contains("reconnect_duration"),"reconnect");
Check(AnalyticsManager.DurationBand(15)=="s15_29" && AnalyticsManager.MoneyBand(100,false)=="b2","boundaries");
PlayerEngagementAnalytics.ExpectWallet("promo",10);
CurrencyManager.OnCoinChanged(100);
CurrencyManager.OnCoinChanged(110);
Check(AppMetrica.last.Contains("confirmed") && AppMetrica.last.Contains("promo"),"matched award");
PlayerEngagementAnalytics.ExpectWallet("promo",10);
PlayerEngagementAnalytics.ExpectWallet("gift",10);
CurrencyManager.OnCoinChanged(120);
Check(AppMetrica.last.Contains("unattributed"),"overlap");
int before=names.Count;
CurrencyManager.OnCoinChanged(120);
Check(before==names.Count,"double sync");

Check(values["mode_summary"].Contains("bids = ,"),"omit bids for hokm");
PlayerEngagementAnalytics.SyncShop();
FooterMenu.Instance=new FooterMenu{CurrentTab=2,CanvasReady=true};
PlayerEngagementAnalytics.SyncShop();
FooterMenu.Instance.CurrentTab=0;
FooterMenu.Instance.CanvasReady=false;
PlayerEngagementAnalytics.SyncShop();
Check(!names.Contains("shop_open") && !names.Contains("shop_visit"),"missing footer, home and unready canvas");
FooterMenu.Instance.CanvasReady=true;
PlayerEngagementAnalytics.SyncShop();
PlayerEngagementAnalytics.SyncShop();
PlayerEngagementAnalytics.ProductInteraction("coins",false);
PlayerEngagementAnalytics.ProductInteraction("coins",false);
FooterMenu.Instance.CurrentTab=2;
PlayerEngagementAnalytics.SyncShop();
PlayerEngagementAnalytics.ProductInteraction("cash",false);
PlayerEngagementAnalytics.EndShop("close");
PlayerEngagementAnalytics.EndShop("close");
Check(names.FindAll(x=>x=="shop_open").Count==1 && names.FindAll(x=>x=="shop_visit").Count==1,"shop lifetime");
Check(names.FindAll(x=>x=="product_interaction").Count==1 && values["product_interaction"].Contains("store = web"),"visible unique products");
FooterMenu.Instance.CurrentTab=0;
PlayerEngagementAnalytics.SyncShop();
PlayerEngagementAnalytics.ProductInteraction("coins",false);
Check(names.FindAll(x=>x=="product_interaction").Count==2,"return visit");
var pause=typeof(PlayerEngagementAnalytics).GetMethod("OnApplicationPause",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
pause.Invoke(GameObject.component,new object[]{true});
Time.realtimeSinceStartupAsDouble+=90;
PlayerEngagementAnalytics.ProductInteraction("cash",false);
pause.Invoke(GameObject.component,new object[]{false});
Check(names.FindAll(x=>x=="product_interaction").Count==2 && names.FindAll(x=>x=="shop_open").Count==3,"pause and resume");
PlayerEngagementAnalytics.EndShop("close");
foreach(string exit in new[]{"match_surrender","menu","reconnect_failed","finish"}){
    PlayerEngagementAnalytics.Match(2,"Tarneeb",null,0,4,null);
    PlayerEngagementAnalytics.Round(true,false,true,0,0);
    PlayerEngagementAnalytics.CardSent();
    Time.realtimeSinceStartupAsDouble+=0.1;
    PlayerEngagementAnalytics.CardEcho(2);
    if(exit=="finish") PlayerEngagementAnalytics.Match(2,"Tarneeb",true,0,4,null);
    else if(exit!="menu") AnalyticsManager.Track(exit);
    PlayerEngagementAnalytics.Scene("Menu");
    Check(values["network_quality"].Contains("complete = "+(exit=="finish")),"network "+exit);
}
Check(names.FindAll(x=>x=="network_quality").Count==4,"network once");
Check(values["mode_summary"].Contains("bids = 0"),"zero bids for auction");
PlayerEngagementAnalytics.ExpectWallet("promo",10);
Time.realtimeSinceStartupAsDouble+=4;
CurrencyManager.OnCoinChanged(130);
Check(values["currency_earned"].Contains("unattributed"),"expired receipt");
AnalyticsManager.ReportOrder("order1","item",()=>2m,true);
AnalyticsManager.ReportOrder("order1","item",()=>2m,true,true);
AnalyticsManager.ReportOrder("order2","item",()=>0m,true);
if(Io.AppMetrica.AppMetrica.revenues!=1)throw new Exception("order");
AnalyticsManager.ReportOrder("order2","item",()=>3m,true,true);
AnalyticsManager.ReportOrder("order2","item",()=>3m,true,true);
Check(AppMetrica.revenues==2 && names.FindAll(x=>x=="purchase_success").Count==2,"late price");
AnalyticsManager.ReportMatch(42,"Hokm");
AnalyticsManager.Track("match_disconnected");
AnalyticsManager.ReportMatch(42,"Hokm");
AnalyticsManager.Track("match_reconnected");
AnalyticsManager.ReportMatch(42,"Hokm",true);
AnalyticsManager.ReportMatch(42,"Hokm",true);
Check(names.FindAll(x=>x=="match_started").Count==1 && names.FindAll(x=>x=="match_finished").Count==1,"session replay");
PlayerEngagementAnalytics.ExpectWallet("promo",10,-5);
CurrencyManager.OnCoinChanged(130);
CurrencyManager.OnCashChanged(60);
CurrencyManager.OnCashChanged(55);
CurrencyManager.OnCoinChanged(140);
Check(values["currency_spent"].Contains("sink = promo") && values["currency_earned"].Contains("source = promo"),"independent receipts");
PlayerEngagementAnalytics.ExpectWallet("promo",10);
AnalyticsManager.Track("login_attempt");
int earned=names.FindAll(x=>x=="currency_earned").Count;
CurrencyManager.OnCoinChanged(150);
Check(names.FindAll(x=>x=="currency_earned").Count==earned,"new login baseline");
if(AnalyticsManager.CatalogOffer("abc_1")!="abc_1" || AnalyticsManager.CatalogOffer("https://example.com")!="other")throw new Exception("catalog");
return "OK Android branches with mocks";
}}
'@
$headers=($manager -split 'public class AnalyticsManager')[0]
$body=$manager.Substring($manager.IndexOf("public class AnalyticsManager"))
$defines=if($Development){"#define DEVELOPMENT_BUILD`n"}else{""}
Add-Type -TypeDefinition ($defines+"#define UNITY_ANDROID`nusing System.Collections.Generic;`n"+$headers+$source+"`n"+$mock+"`n"+$body) -IgnoreWarnings -WarningAction SilentlyContinue
[AndroidChecks]::Run()
