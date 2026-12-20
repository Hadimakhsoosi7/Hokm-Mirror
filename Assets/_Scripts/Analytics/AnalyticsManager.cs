using UnityEngine;
using GameAnalyticsSDK;
#if UNITY_ANDROID
using Io.AppMetrica;
using Io.AppMetrica.Ecommerce;
using Io.AppMetrica.Profile;
using ProfileAttribute = Io.AppMetrica.Profile.Attribute;
using Newtonsoft.Json;
using UnityEngine.SceneManagement;
#endif

public class AnalyticsManager : MonoBehaviour
{
#if UNITY_ANDROID
    private static bool loginReported;
    private static bool active;
    private const string ProfileKey = "AppMetrica.InstallProfile";

    private static string GetInstallProfile()
    {
        string id = PlayerPrefs.GetString(ProfileKey, "");
        if (!string.IsNullOrEmpty(id)) return id;
        id = System.Guid.NewGuid().ToString("N");
        PlayerPrefs.SetString(ProfileKey, id);
        PlayerPrefs.Save();
        return id;
    }

    private static void ReportScene(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex >= 0)
        {
            Track("scene_open", new { scene = scene.name });
            PlayerEngagementAnalytics.Scene(scene.name);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeReturningPlayer()
    {
        if (PlayerPrefs.GetInt(PrefsKeys.TermsAccepted, 0) == 1)
            InitializeAppMetrica(isUpdate: true);
    }
#endif

    internal static void InitializeAppMetrica(bool isUpdate)
    {
#if UNITY_ANDROID
        if (Application.isEditor) return;

        try
        {
            if (active || AppMetrica.IsActivated()) return;

            AppMetrica.Activate(new AppMetricaConfig("bcac2243-a641-454f-aeff-15338d28acc7")
            {
                FirstActivationAsUpdate = isUpdate,
                LocationTracking = false,
                UserProfileID = GetInstallProfile(),
                SessionsAutoTrackingEnabled = true,
                CrashReporting = true,
                NativeCrashReporting = true,
                RevenueAutoTrackingEnabled = false,
                DispatchPeriodSeconds = 30
            });
            active = true;
            try { PlayerEngagementAnalytics.Begin(isUpdate); }
            catch (System.Exception) { Debug.LogWarning("Engagement initialization failed."); }
            ReportAndroidDiagnostics(isUpdate);
            SceneManager.sceneLoaded += ReportScene;
            if (!isUpdate)
            {
                Track("terms_accepted");
                ReportScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"AppMetrica initialization failed: {exception.Message}");
        }
#endif
    }

#if UNITY_ANDROID
    private static void ReportAndroidDiagnostics(bool existing)
    {
        try
        {
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var manager = activity.Call<AndroidJavaObject>("getPackageManager");
            string installer = manager.Call<string>("getInstallerPackageName", Application.identifier);
            string store = installer == "com.farsitel.bazaar" ? "bazaar" :
                installer == "ir.mservices.market" ? "myket" : installer == "com.android.vending" ? "play" : "other";
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            int api = version.GetStatic<int>("SDK_INT");
            Track("android_environment", new { store, api });
            if (api < 30) return;

            // Only OS-confirmed process exits. Never read traces or process descriptions.
            const string key = "AppMetrica.ExitWatermark";
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (existing && long.TryParse(PlayerPrefs.GetString(key, ""), out long previous))
            {
                using var am = activity.Call<AndroidJavaObject>("getSystemService", "activity");
                using var exits = am.Call<AndroidJavaObject>("getHistoricalProcessExitReasons", Application.identifier, 0, 10);
                using var info = new AndroidJavaClass("android.app.ApplicationExitInfo");
                int anr = info.GetStatic<int>("REASON_ANR");
                int count = exits.Call<int>("size");
                for (int i = 0; i < count; i++)
                {
                    using var exit = exits.Call<AndroidJavaObject>("get", i);
                    if (exit.Call<long>("getTimestamp") <= previous) break;
                    if (exit.Call<int>("getReason") == anr && exit.Call<string>("getProcessName") == Application.identifier)
                        Track("previous_anr_exit", new { api });
                }
            }
            PlayerPrefs.SetString(key, now.ToString());
        }
        catch (System.Exception)
        {
            Track("android_diagnostics_unavailable");
        }
    }
#endif

    internal static bool Track(string name, object parameters = null)
    {
#if UNITY_ANDROID
        if (!active) return false;

        try
        {
            if (parameters == null) AppMetrica.ReportEvent(name);
            else AppMetrica.ReportEvent(name, JsonConvert.SerializeObject(parameters));
            try { PlayerEngagementAnalytics.Observe(name); }
            catch (System.Exception) { Debug.LogWarning("Engagement observation failed."); }
            return true;
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"AppMetrica event failed: {exception.GetType().Name}");
        }
#endif
        return false;
    }

    internal static void ReportSuccessfulLogin()
    {
#if UNITY_ANDROID
        if (!loginReported) loginReported = Track("login_success");
#endif
    }

    internal static void ReportMatch(int sessionHash, string mode, bool? won = null, int bots = 0, int seats = 0, int? margin = null)
    {
#if UNITY_ANDROID
        if (!active) return;
        try
        {
            // Replaying the same session after reconnect must not count another match.
            string name = won.HasValue ? "match_finished" : "match_started";
            string key = "AppMetrica.Last." + name;
            if (sessionHash != 0 && PlayerPrefs.HasKey(key) && PlayerPrefs.GetInt(key) == sessionHash) return;
            if (string.IsNullOrEmpty(mode)) mode = "unknown";
            if (!Track(name, won.HasValue ? (object)new { mode, result = won.Value ? "win" : "loss" } : new { mode })) return;
            PlayerPrefs.SetInt(key, sessionHash);
            PlayerEngagementAnalytics.Match(sessionHash, mode, won, bots, seats, margin);
            var profile = new UserProfile().Apply(ProfileAttribute.CustomString("last_mode").WithValue(mode));
            if (won.HasValue)
                profile.Apply(ProfileAttribute.CustomCounter("matches_finished").WithDelta(1));
            if (won == true)
                profile.Apply(ProfileAttribute.CustomCounter("matches_won").WithDelta(1));
            PlayerEngagementAnalytics.Profile(profile);
            AppMetrica.ReportUserProfile(profile);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"AppMetrica match report failed: {exception.GetType().Name}");
        }
#endif
    }

    internal static void ReportShopOpen()
    {
#if UNITY_ANDROID
        if (!Track("shop_open")) return;
        try
        {
            AppMetrica.ReportECommerce(ECommerceEvent.ShowScreenEvent(new ECommerceScreen { Name = "Shop" }));
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"AppMetrica shop report failed: {exception.GetType().Name}");
        }
#endif
    }

    internal static void ReportOrder(string orderId, string productId, System.Func<decimal> getPriceRials,
        bool purchased, bool recovered = false)
    {
#if UNITY_ANDROID
        if (!active || string.IsNullOrEmpty(orderId)) return;
        try
        {
            // Link checkout to payment without exposing the server order ID or receipt.
            string key = Hash128.Compute(GetInstallProfile() + ":" + orderId).ToString();
            if (purchased)
            {
                const string history = "AppMetrica.RecentPurchases";
                string recent = PlayerPrefs.GetString(history, "");
                if (PlayerPrefs.GetString("AppMetrica.LastPurchase", "") == key || recent.Contains(key + ",")) return;
                if (!Track("purchase_success", new { product = productId, recovered })) return;
                PlayerPrefs.SetString("AppMetrica.LastPurchase", key);
                recent = key + "," + recent;
                PlayerPrefs.SetString(history, recent.Substring(0, System.Math.Min(recent.Length, 33 * 64)));
                try { PlayerEngagementAnalytics.Purchase(productId, recovered); }
                catch (System.Exception) { Debug.LogWarning("Purchase context unavailable."); }
            }

            decimal price = getPriceRials();
            if (price <= 0)
            {
                if (purchased) Track("purchase_price_missing", new { product = productId });
                return;
            }

            if (purchased)
            {
                AppMetrica.ReportRevenue(new Revenue(checked((long)(price * 1000000m)), "IRR")
                {
                    ProductID = productId,
                    Quantity = 1
                });
            }
            var cost = new ECommercePrice(new ECommerceAmount(price, "IRR"));
            var product = new ECommerceProduct(productId) { ActualPrice = cost };
            var order = new ECommerceOrder(key, new[] { new ECommerceCartItem(product, cost, 1L) });
            AppMetrica.ReportECommerce(purchased
                ? ECommerceEvent.PurchaseEvent(order)
                : ECommerceEvent.BeginCheckoutEvent(order));

            if (purchased)
                AppMetrica.ReportUserProfile(new UserProfile()
                    .Apply(ProfileAttribute.CustomBoolean("has_purchased").WithValue(true)));
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"AppMetrica purchase report failed: {exception.GetType().Name}");
        }
#endif
    }

    void Start()
    {
        GameAnalytics.Initialize();
    }
}
