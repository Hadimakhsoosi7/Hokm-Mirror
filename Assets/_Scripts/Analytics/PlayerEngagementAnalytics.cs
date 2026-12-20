using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID
using Io.AppMetrica;
using Io.AppMetrica.Profile;
using Attr = Io.AppMetrica.Profile.Attribute;
#endif

// Installation-scoped observations. Never use these counters for economy or gameplay.
internal sealed class PlayerEngagementAnalytics : MonoBehaviour
{
    const string Key = "AppMetrica.Engagement.v1";
    [Serializable]
    sealed class State
    {
        public int firstDay, day, activeDays, starts, finishes, wins, streak, hands, finishedHands;
        public int todayStarts, todayWins, todayLosses, todayHands, todayFinishes;
        public int lastMatch, lastHand, lastFinishedHand, firstPurchaseDay = -1;
        public bool coinBuyer;
        public bool reward, existing, tutorial, gacha, chest, friendly;
        public string[] modes = Array.Empty<string>();
        public int[] counts = Array.Empty<int>();
        public string favorite;
        public double seconds, todaySeconds;
    }

    static PlayerEngagementAnalytics instance;
    State data;
    string scene, last = "app_open", balance = "unknown", pendingScene, lastResult = "none";
    double sampleAt, menuAt = -1, loginAt, loadAt, matchAt = -1, disconnectedAt = -1, catchUpAt = -1;
    int popups, sessionMatches, timeouts, disconnects, frames;
    double window, checkpoint;
    bool paused, idleReported, slowReported, inMatch, afterResult;
    int coin = -1, cash = -1;
    static double Now => Time.realtimeSinceStartupAsDouble;
    static int Today => (int)(DateTime.UtcNow.Date.Ticks / TimeSpan.TicksPerDay);
    int Age => data.existing ? -1 : Math.Max(0, data.day - data.firstDay);
    static void Log(string name, object value = null) => AnalyticsManager.Track(name, value);

    internal static void Begin(bool existing)
    {
        if (instance != null) return;
        var go = new GameObject(nameof(PlayerEngagementAnalytics));
        DontDestroyOnLoad(go);
        var tracker = go.AddComponent<PlayerEngagementAnalytics>();
        string json = PlayerPrefs.GetString(Key, "");
        try { if (json.Length > 0) tracker.data = JsonUtility.FromJson<State>(json); }
        catch (Exception) { Debug.LogWarning("Invalid local engagement counters."); }
        tracker.data ??= new State { firstDay = Today, existing = existing };
        instance = tracker;
        tracker.sampleAt = Now;
        tracker.scene = SceneManager.GetActiveScene().name;
        tracker.CheckDay();
        Log("app_open", new { age_day = tracker.Age, existing = tracker.data.existing });
        CurrencyManager.OnCoinChanged += tracker.Coins;
        CurrencyManager.OnCashChanged += tracker.Cash;
        FooterMenu.TabChanged += tracker.Tab;
    }

    void OnDestroy()
    {
        if (instance != this) return;
        CurrencyManager.OnCoinChanged -= Coins;
        CurrencyManager.OnCashChanged -= Cash;
        FooterMenu.TabChanged -= Tab;
        instance = null;
    }

    void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));

    void CheckDay()
    {
        int day = Today;
        if (day <= data.day) return;
        int gap = data.day == 0 ? 0 : day - data.day;
        data.day = day;
        data.activeDays++;
        Log("daily_engagement", new {
            age_day = Age, observed_day = day - data.firstDay, active_days = data.activeDays,
            gap_days = gap, previous_active_starts = data.todayStarts, previous_active_wins = data.todayWins,
            previous_active_losses = data.todayLosses, previous_active_hands = data.todayHands,
            previous_active_minutes = (int)(data.todaySeconds / 60), previous_active_reward = data.reward
        });
        data.todayStarts = data.todayWins = data.todayLosses = data.todayHands = data.todayFinishes = 0;
        data.todaySeconds = 0;
        data.reward = false;
        Save();
    }

    void Update()
    {
        if (paused || data == null) return;
        frames++;
        double elapsed = Now - sampleAt;
        if (elapsed < 1) return;
        sampleAt = Now;
        CheckDay();
        double before = data.seconds;
        data.seconds += elapsed;
        data.todaySeconds += elapsed;
        checkpoint += elapsed;
        if (checkpoint >= 60) { Save(); checkpoint = 0; }
        foreach (int minute in Milestones)
            if (before < minute * 60 && data.seconds >= minute * 60)
                Log("playtime_milestone", new { minutes = minute, age_day = Age });
        window += elapsed;
        if (window >= 15)
        {
            if (!slowReported && frames / window < 20)
            {
                slowReported = true;
                Log("low_fps_detected", new { scene, fps = (int)(frames / window) });
            }
            window = frames = 0;
        }
        if (scene == "Menu" && menuAt >= 0 && !idleReported && Now - menuAt >= 90)
        {
            idleReported = true;
            Log("menu_without_match", new { popups });
        }
    }
    static readonly int[] Milestones = { 5, 15, 30, 60, 120 };

    void OnApplicationQuit()
    {
        if (data != null) Save();
    }

    void OnApplicationPause(bool value)
    {
        if (data == null || paused == value) return;
        paused = value;
        if (paused)
        {
            Log("app_backgrounded", new { scene, last_action = last, in_match = inMatch,
                matches_since_resume = sessionMatches, age_day = Age, balance, streak = data.streak,
                last_result = lastResult, total_matches = data.finishes,
                today_hands = data.todayHands, today_minutes = (int)(data.todaySeconds / 60), popups });
            Save();
            PlayerPrefs.Save();
        }
        else
        {
            double gap = Now - sampleAt;
            if (menuAt >= 0) menuAt += gap;
            sessionMatches = 0;
            cardAt = 0;
            sampleAt = Now;
            window = frames = 0;
            CheckDay();
            Log("app_resumed", new { scene, age_day = Age });
        }
    }

    internal static void Loading(string target)
    {
        if (instance == null) return;
        instance.loadAt = Now;
        instance.pendingScene = target;
    }

    internal static void Scene(string name)
    {
        var t = instance;
        if (t == null) return;
        t.scene = name;
        t.last = "scene_open";
        t.slowReported = false;
        t.window = t.frames = 0;
        if (t.pendingScene == name)
            Log("scene_load_duration", new { scene = name, ms = (int)((Now - t.loadAt) * 1000) });
        t.pendingScene = null;
        if (name == "Menu")
        {
            if (t.inMatch) Log("match_return_unfinished");
            if (t.catchUpAt >= 0) Log("catchup_interrupted");
            t.catchUpAt = -1;
            t.inMatch = false;
            t.menuAt = Now;
            t.popups = 0;
            t.idleReported = false;
            Log("menu_open", new { age_day = t.Age, after_result = t.afterResult });
            if (!t.startupReported)
            {
                Log("startup_duration", new { ms = (int)(Now * 1000) });
                t.startupReported = true;
            }
        }
        else if (name != "GameScene - Copy") t.menuAt = -1;
    }
    bool startupReported;

    internal static void Observe(string name)
    {
        var t = instance;
        if (t == null) return;
        switch (name)
        {
            case "login_attempt":
                t.loginAt = Now;
                t.coin = t.cash = -1;
                t.clan = t.friends = null;
                t.balance = "unknown";
                break;
            case "login_success":
            case "login_failed":
                if (t.loginAt > 0) Log("login_duration", new { result = name, ms = (int)((Now - t.loginAt) * 1000) });
                t.loginAt = 0;
                break;
            case "popup_shown": t.popups++; break;
            case "matchmaking_ready": t.idleReported = true; break;
            case "matchmaking_started":
                if (t.afterResult) Log("play_again_requested", new { streak = t.data.streak });
                t.afterResult = false;
                break;
            case "match_disconnected":
                if (t.disconnectedAt < 0) { t.disconnects++; t.disconnectedAt = Now; }
                break;
            case "match_reconnected":
                if (t.disconnectedAt >= 0) Log("reconnect_duration", new { seconds = (int)(Now - t.disconnectedAt) });
                t.disconnectedAt = -1;
                break;
            case "catchup_started": t.catchUpAt = Now; break;
            case "catchup_completed":
                if (t.catchUpAt >= 0) Log("catchup_duration", new { ms = (int)((Now - t.catchUpAt) * 1000) });
                t.catchUpAt = -1;
                break;
            case "match_timeout": t.timeouts++; break;
            case "coin_package_bought": case "currency_exchange":
                Log("coin_acquisition", new { source = name, age_day = t.Age });
                break;
            case "popup_closed": case "scene_open":
                if (t.afterResult) return;
                break;
            case "match_surrender":
                if (t.inMatch) Log("match_abandoned", new { reason = "surrender", age_day = t.Age });
                t.inMatch = false;
                break;
            case "daily_reward_claimed": t.data.reward = true; t.Save(); break;
            case "tutorial_finished": t.data.tutorial = true; t.Save(); break;
            case "gacha_success": t.data.gacha = true; t.Save(); break;
            case "chest_opened": t.data.chest = true; t.Save(); break;
            case "app_backgrounded": case "low_fps_detected": case "balance_snapshot":
            case "currency_earned": case "currency_spent": case "daily_engagement":
            case "playtime_milestone": case "menu_without_match": return;
        }
        t.last = name;
    }

    internal static void Match(int hash, string mode, bool? won, int bots, int seats, int? margin)
    {
        var t = instance;
        if (t == null) return;
        t.CheckDay();
        var d = t.data;
        if (!won.HasValue)
        {
            d.lastMatch = hash;
            d.lastHand = d.lastFinishedHand = 0;
            d.starts++;
            d.friendly |= MatchmakingManager.IsFriendlyMatch;
            int index = Array.IndexOf(d.modes, mode);
            if (index < 0 && d.modes.Length < 64)
            {
                index = d.modes.Length;
                Array.Resize(ref d.modes, index + 1);
                Array.Resize(ref d.counts, index + 1);
                d.modes[index] = mode;
            }
            if (index >= 0)
            {
                int best = Array.IndexOf(d.modes, d.favorite);
                d.counts[index]++;
                if (best < 0 || d.counts[index] > d.counts[best]) d.favorite = mode;
            }
            d.todayStarts++;
            t.inMatch = true;
            t.afterResult = false;
            t.matchAt = Now;
            t.timeouts = t.disconnects = 0;
            t.samples = t.retryCount = 0;
            t.cardAt = t.latency = 0;
            t.disconnectedAt = -1;
            t.sessionMatches++;
            if (t.menuAt >= 0)
                Log("menu_to_match_time", new { mode, seconds = (int)(Now - t.menuAt), t.popups });
            t.menuAt = -1;
            if (d.todayStarts == 1) Log("daily_first_match", new { mode, age_day = t.Age });
            if (d.starts == 2) Log("second_match_started", new { mode });
            Log("match_context", new { mode, bots, humans = seats - bots, age_day = t.Age,
                ordinal = d.starts, t.balance, friendly = MatchmakingManager.IsFriendlyMatch,
                cost = MatchmakingManager.CurrentMode?.entryCost, currency = MatchmakingManager.CurrentMode?.entryType.ToString() });
            t.last = "match_started";
        }
        else
        {
            d.finishes++;
            d.todayFinishes++;
            if (won.Value) { d.wins++; d.todayWins++; d.streak = Math.Max(d.streak, 0) + 1; }
            else { d.todayLosses++; d.streak = Math.Min(d.streak, 0) - 1; }
            t.afterResult = true;
            t.inMatch = false;
            bool measured = t.matchAt >= 0 && hash == d.lastMatch;
            Log("match_score_summary", new {
                mode, age_day = t.Age, result = won.Value ? "win" : "loss", margin,
                ordinal = d.finishes, today = d.todayFinishes, streak = d.streak,
                seconds = measured ? (int)(Now - t.matchAt) : -1,
                timeouts = measured ? t.timeouts : -1, disconnects = measured ? t.disconnects : -1,
                t.balance
            });
            if (measured && t.samples > 0)
                Log("network_quality", new { mode, t.samples, t.retryCount, mean_echo_ms = (int)(1000 * t.latency / t.samples) });
            t.matchAt = -1;
            if (d.finishes == 1) Log("first_match_finished", new { mode, won });
            if (d.finishes is 3 or 5 or 10 or 20 or 50)
                Log("match_milestone", new { count = d.finishes, age_day = t.Age });
            if (Math.Abs(d.streak) is 2 or 3 or 5 or 10)
                Log(won.Value ? "win_streak" : "lose_streak", new { count = Math.Abs(d.streak), mode });
            t.lastResult = won.Value ? "win" : "loss";
            t.last = won.Value ? "match_won" : "match_lost";
        }
        t.Save();
    }

    internal static void Hand(int hash, int number, string mode, bool finished)
    {
        var t = instance;
        if (t == null || number < 1) return;
        var d = t.data;
        if (!t.inMatch || hash != d.lastMatch || number <= (finished ? d.lastFinishedHand : d.lastHand)) return;
        if (finished && number != d.lastHand) return;
        if (finished) { d.lastFinishedHand = number; d.finishedHands++; }
        else { d.lastHand = number; d.hands++; d.todayHands++; }
        int ordinal = finished ? d.finishedHands : d.hands;
        Log(finished ? "hand_finished" : "hand_started",
            new { mode, number, ordinal, age_day = t.Age, existing = d.existing });
        t.Save();
    }

    internal static void Purchase(string product, bool recovered)
    {
        var t = instance;
        if (t == null) return;
        bool first = t.data.firstPurchaseDay < 0;
        if (first) { t.data.firstPurchaseDay = Today; t.Save(); }
        int coins = ShopUIManager.GetCoinRewardAmount(product);
        int cash = ShopUIManager.GetCashRewardAmount(product);
        bool firstCoin = coins > 0 && !t.data.coinBuyer;
        if (firstCoin) { t.data.coinBuyer = true; t.Save(); }
        Log("purchase_context", new { product, recovered, first_observed = first, age_day = t.Age,
            catalog_coins = coins, catalog_cash = cash, first_coin_bundle = firstCoin,
            matches = t.data.finishes });
    }

    double cardAt;
    int samples, retryCount;
    double latency;
    internal static void CardSent()
    {
        if (instance != null) instance.cardAt = Now;
    }

    internal static void CardEcho(int attempts)
    {
        var t = instance;
        if (t == null || t.cardAt <= 0 || !t.inMatch) return;
        t.latency += Now - t.cardAt;
        t.cardAt = 0;
        t.samples++;
        if (attempts > 1) t.retryCount++;
    }

    static readonly string[] Panels = {
        "daily", "offer", "reward", "golden", "shop", "chest", "gacha", "inbox", "clan",
        "friend", "leader", "skin", "profile", "settings", "booster", "voice", "chat",
        "trophy", "palace", "rate", "news", "announcement", "update", "tutorial", "currency"
    };

    internal static void Popup(GameObject panel, bool open)
    {
        if (instance == null || instance.scene != "Menu") return;
        string label = "other";
        string name = panel.name;
        foreach (string known in Panels)
            if (name.IndexOf(known, StringComparison.OrdinalIgnoreCase) >= 0) { label = known; break; }
        Log(open ? "popup_shown" : "popup_closed", new { panel = label });
    }

    bool? clan, friends;
    internal static void Social(string key, bool value)
    {
#if UNITY_ANDROID
        var t = instance;
        if (t == null) return;
        if (key == "has_clan")
        {
            if (t.clan == value) return;
            t.clan = value;
        }
        else
        {
            if (t.friends == value) return;
            t.friends = value;
        }
        Log("social_status", new { key, value });
        try { AppMetrica.ReportUserProfile(new UserProfile().Apply(Attr.CustomBoolean(key).WithValue(value))); }
        catch (Exception) { Debug.LogWarning("Social profile update failed."); }
#endif
    }

    void Tab()
    {
        if (FooterMenu.Instance == null) return;
        string tab = FooterMenu.Instance.CurrentTab switch
        { 0 => "shop", 1 => "skins", 2 => "home", 3 => "social", 4 => "clan", _ => "other" };
        Log("menu_tab", new { tab });
    }

    void Coins(int value) => Changed("coin", ref coin, value);
    void Cash(int value) => Changed("cash", ref cash, value);
    void Changed(string currency, ref int previous, int value)
    {
        if (value < 0 || value == previous) return;
        if (previous >= 0)
            Log(value > previous ? "currency_earned" : "currency_spent",
                new { currency, amount = Math.Abs(value - previous), scene, context = last });
        previous = value;
        Snapshot();
    }

    internal static void Snapshot()
    {
        var t = instance;
        if (t == null || t.coin < 0 || t.cash < 0 || TableConfigManager.LoadedModes == null) return;
        int plays = -1;
        foreach (var table in TableConfigManager.LoadedModes)
        {
            if (table == null || table.entryCost < 0 || table.modeName == "Friendly") continue;
            int funds = table.entryType == CurrencyType.Coin ? t.coin : t.cash;
            plays = Math.Max(plays, table.entryCost == 0 ? int.MaxValue : funds / table.entryCost);
        }
        if (plays < 0) return;
        string group = plays == 0 ? "none" : plays <= 2 ? "low" : plays <= 5 ? "medium" : plays <= 10 ? "high" : "11_plus";
        if (group == t.balance) return;
        if (group == "none") Log("no_affordable_table");
        if (group == "low") Log("low_balance");
        if (t.balance == "none" && plays > 0) Log("balance_recovered");
        t.balance = group;
        Log("balance_snapshot", new { t.coin, t.cash, group, age_day = t.Age });
    }

#if UNITY_ANDROID
    internal static void Profile(UserProfile profile)
    {
        var t = instance;
        if (t == null) return;
        profile.Apply(Attr.CustomString("balance_group").WithValue(t.balance))
            .Apply(Attr.CustomNumber("active_days").WithValue(t.data.activeDays))
            .Apply(Attr.CustomNumber("foreground_minutes").WithValue((int)(t.data.seconds / 60)))
            .Apply(Attr.CustomNumber("current_lose_streak").WithValue(Math.Max(0, -t.data.streak)))
            .Apply(Attr.CustomNumber("player_level").WithValue(ProgressManager.CurrentLevel))
            .Apply(Attr.CustomNumber("observed_losses").WithValue(t.data.finishes - t.data.wins))
            .Apply(Attr.CustomString("favorite_mode").WithValue(t.data.favorite ?? "unknown"))
            .Apply(Attr.CustomBoolean("has_played_friendly").WithValue(t.data.friendly))
            .Apply(Attr.CustomBoolean("tutorial_completed").WithValue(t.data.tutorial))
            .Apply(Attr.CustomBoolean("has_used_gacha").WithValue(t.data.gacha))
            .Apply(Attr.CustomBoolean("has_opened_chest").WithValue(t.data.chest));
    }
#endif
}
