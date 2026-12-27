using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;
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
        public int lastPurchaseDay, purchaseCount;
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
    string paidGroup, coinGroup, cashGroup, lastMode;
    bool freeTable, stallReported;
    int sessionFinishes, matchBots, perfFrames, memoryWarnings;
    double activeAt, perfAt, lowSeconds, matchPaused, pausedAt;
    bool firstStart;
    readonly System.Collections.Generic.Dictionary<GameObject, double> panelTimes = new();
    int chainIndex;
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
        tracker.sampleAt = tracker.activeAt = tracker.perfAt = Now;
        Application.lowMemory += tracker.LowMemory;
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
        Application.lowMemory -= LowMemory;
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

    double resultAt = -1;
    string resultLabel;
    int roundCount, roundWins, hakemRounds, bids, passes, bidTotal, contracts, made, maxDeficit, takeovers;
    readonly int[] trumpCounts = new int[4];
    readonly System.Collections.Generic.Dictionary<(string kind, string item), (int sent, int blocked)> interactions = new();

    internal static void Interaction(bool sticker, int item, bool blocked)
        => CountInteraction(sticker ? "sticker" : "quick_chat", item.ToString(System.Globalization.CultureInfo.InvariantCulture), blocked);

    internal static void CountInteraction(string kind, string item, bool blocked)
    {
        var t = instance;
        if (t == null || !t.inMatch || t.catchUpAt >= 0) return;
        var key = (kind, item);
        t.interactions.TryGetValue(key, out var counts);
        if (blocked) counts.blocked++;
        else counts.sent++;
        t.interactions[key] = counts;
    }

    void FlushInteractions()
    {
        if (interactions.Count == 0) return;
        foreach (var group in interactions.GroupBy(pair => pair.Key.kind))
        {
            int rank = 0, sent = 0, blocked = 0;
            foreach (var pair in group.OrderByDescending(pair => pair.Value.sent + pair.Value.blocked))
            {
                if (++rank > 5)
                {
                    sent += pair.Value.sent;
                    blocked += pair.Value.blocked;
                    continue;
                }
                Log("interaction_summary", new { schema_v = 2, mode = lastMode, kind = group.Key,
                    item = pair.Key.item, pair.Value.sent, pair.Value.blocked });
            }
            if (sent + blocked > 0)
                Log("interaction_summary", new { schema_v = 2, mode = lastMode, kind = group.Key, item = "other", sent, blocked });
        }
        interactions.Clear();
    }

    internal static void ResultShown(bool won)
    {
        if (instance == null || !instance.afterResult || instance.resultAt >= 0) return;
        instance.resultAt = Now;
        instance.resultLabel = won ? "win" : "loss";
    }

    internal static void EndResult(string action)
    {
        var t = instance;
        if (t == null || t.resultAt < 0) return;
        Log("result_visit", new { schema_v = 2, mode = t.lastMode, result = t.resultLabel,
            action, duration = AnalyticsManager.DurationBand(Now - t.resultAt) });
        t.resultAt = -1;
    }

    internal static void Takeover()
    {
        if (instance != null && instance.inMatch) instance.takeovers++;
    }

    internal static void Bid(int bid, bool pass)
    {
        var t = instance;
        if (t == null || !t.inMatch) return;
        if (pass) t.passes++;
        else { t.bids++; t.bidTotal += bid; }
    }

    internal static void Round(bool won, bool hakem, bool contracted, int suit, int deficit)
    {
        var t = instance;
        if (t == null || !t.inMatch) return;
        t.roundCount++;
        if (won) t.roundWins++;
        if (hakem) t.hakemRounds++;
        if (contracted) { t.contracts++; if (won) t.made++; }
        if (suit >= 0 && suit < t.trumpCounts.Length) t.trumpCounts[suit]++;
        t.maxDeficit = Math.Max(t.maxDeficit, deficit);
    }

    double turnAt = -1, handAt = -1, decisionMs, afkAt = -1, afkSeconds;
    int decisions, invalidCards, afkCount;

    internal static void TurnChanged(bool local)
    {
        if (instance != null) instance.turnAt = local && instance.inMatch && !instance.paused ? Now : -1;
    }

    internal static void InvalidCard()
    {
        if (instance != null && instance.turnAt >= 0) instance.invalidCards++;
    }

    void FinishAfk()
    {
        if (afkAt >= 0) afkSeconds += Now - afkAt;
        afkAt = -1;
    }

    void FlushTurns(bool complete)
    {
        if (!complete) FlushNetwork(false);
        FinishAfk();
        FlushInteractions();
        if (decisions + invalidCards + afkCount > 0)
            Log("turn_summary", new { schema_v = 2, mode = lastMode, turns = decisions,
                decision_ms = (long)decisionMs, invalid = invalidCards, afk_count = afkCount,
                afk_seconds = (int)afkSeconds, complete });
        decisions = invalidCards = afkCount = 0;
        decisionMs = afkSeconds = 0;
        turnAt = handAt = -1;
    }

    double shopAt = -1;
    int views, clicks, started, confirmed;
    bool shopVisible;

    readonly System.Collections.Generic.HashSet<string> viewedProducts = new();
    private static bool ShopSelected => FooterMenu.Instance != null && FooterMenu.Instance.IsShopVisible;
    internal static bool ShopActive => instance != null && instance.shopAt >= 0 && !instance.paused && ShopSelected;

    internal static bool IsLiveMatch(int hash) =>
        instance != null && instance.inMatch && instance.data.lastMatch == hash;

    internal static void PurchaseStarted(string origin)
    {
        if (origin == "shop" && ShopActive) instance.started++;
    }

    internal static void SyncShop()
    {
        if (instance == null) return;
        if (!ShopSelected)
        {
            EndShop("close");
            return;
        }
        if (instance.shopVisible) return;
        if (instance.paused) { instance.shopVisible = true; return; }
        AnalyticsManager.ReportShopOpen();
    }

    internal static void ProductInteraction(string product, bool click)
    {
        var t = instance;
        if (!ShopActive || string.IsNullOrEmpty(product)) return;
        if (click) t.clicks++;
        else if (t.viewedProducts.Add(product)) t.views++;
        else return;
        Log("product_interaction", new { schema_v = 2, action = click ? "click" : "view",
            product, origin = "shop", store = ShopManager.ActiveStore });
    }

    internal static void EndShop(string end)
    {
        var t = instance;
        if (t == null) return;
        t.shopVisible = end == "background" && t.shopVisible;
        if (t.shopAt < 0) return;
        Log("shop_visit", new { schema_v = 2, duration = AnalyticsManager.DurationBand(Now - t.shopAt),
            t.views, t.clicks, t.started, t.confirmed, origin = "unknown", end });
        t.viewedProducts.Clear();
        t.shopAt = -1;
        t.views = t.clicks = t.started = t.confirmed = 0;
    }

    private sealed class ServiceCounts
    {
        internal int requests, errors, slow;
        internal double total, worst;
    }

    readonly System.Collections.Generic.Dictionary<string, ServiceCounts> serviceCounts = new();

    internal static void ServiceRequest(string method, double startedAt, bool failed)
    {
        var t = instance;
        if (t == null || t.paused || startedAt < t.activeAt) return;
        if (!t.serviceCounts.TryGetValue(method, out var counts))
            t.serviceCounts[method] = counts = new ServiceCounts();
        double elapsed = Now - startedAt;
        counts.requests++;
        counts.total += elapsed;
        counts.worst = Math.Max(counts.worst, elapsed);
        if (failed) counts.errors++;
        if (elapsed > 3) counts.slow++;
    }

    void LowMemory() => memoryWarnings++;

    internal sealed class PalaceVisit
    {
        private double enteredAt = -1;
        private string currentOwner;
        public void SetVisible(bool visible, string owner, string origin)
        {
            if (enteredAt >= 0 && (!visible || owner != currentOwner))
            {
                Log("palace_visit", new { schema_v = 2, owner = currentOwner, origin, action = "leave",
                    duration = AnalyticsManager.DurationBand(Now - enteredAt) });
                enteredAt = -1;
            }
            if (!visible || enteredAt >= 0 || instance == null || instance.paused) return;
            enteredAt = Now;
            currentOwner = owner;
            Log("palace_visit", new { schema_v = 2, owner, origin, action = "enter" });
        }
    }

    void FlushPerformance(string end)
    {
        foreach (var pair in serviceCounts)
        {
            var c = pair.Value;
            Log("service_summary", new { schema_v = 2, service = "gacha", operation = pair.Key,
                c.requests, c.errors, c.slow, total_ms = (long)(1000 * c.total),
                worst = AnalyticsManager.DurationBand(c.worst) });
        }
        serviceCounts.Clear();
        double seconds = Now - perfAt;
        if (seconds >= 1)
            Log("performance_summary", new { schema_v = 2, scene, active_s = (int)seconds,
                frames = perfFrames, low_s = (int)lowSeconds, memory_warnings = memoryWarnings, end });
        perfAt = Now;
        perfFrames = memoryWarnings = 0;
        lowSeconds = 0;
    }

    double menuSegment = -1, lastInput, idleSeconds;
    int maxChain;
    void BeginMenuSegment()
    {
        menuSegment = lastInput = Now;
        idleSeconds = 0;
        maxChain = 0;
        tabAt = Now;
    }

    void FinishMenuSegment(string end)
    {
        if (menuSegment < 0) return;
        double now = Now;
        double idle = idleSeconds + Math.Max(0, now - lastInput - 30);
        Log("menu_summary", new { schema_v = 2, active_s = (int)(now - menuSegment),
#if ENABLE_LEGACY_INPUT_MANAGER
            idle_s = (int)idle,
#endif
            max_chain = maxChain, last_tab = previousTab ?? "unknown",
            last_tab_s = (int)(now - tabAt), end });
        menuSegment = -1;
    }

    void Update()
    {
        if (paused || data == null) return;
        frames++;
        perfFrames++;
#if ENABLE_LEGACY_INPUT_MANAGER
        if (menuSegment >= 0 && (Input.anyKeyDown || Input.touchCount > 0 || Input.mouseScrollDelta.y != 0))
        {
            idleSeconds += Math.Max(0, Now - lastInput - 30);
            lastInput = Now;
        }
#endif
        if (!stallReported && pendingScene != null && Now - loadAt >= 15)
        {
            stallReported = true;
            Log("load_stalled", new { schema_v = 2, target = pendingScene, threshold_s = 15, stage = "loading" });
        }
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
            if (frames / window < 20) lowSeconds += window;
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
        if (data == null) return;
        EndShop("close");
        if (inMatch) FlushTurns(false);
        Save();
    }

    void OnApplicationPause(bool value)
    {
        if (data == null || paused == value) return;
        paused = value;
        if (paused)
        {
            pausedAt = Now;
            FinishMenuSegment("background");
            EndShop("background");
            EndResult("background");
            turnAt = -1;
            FlushPerformance("background");
            Log("app_backgrounded", new { schema_v = 2, active_seconds = (int)(Now - activeAt),
                start_count = sessionMatches, finished_count = sessionFinishes, last_mode = lastMode,
                scene, last_action = last, in_match = inMatch,
                matches_since_resume = sessionMatches, age_day = Age, balance, streak = data.streak,
                last_result = lastResult, total_matches = data.finishes,
                today_hands = data.todayHands, today_minutes = (int)(data.todaySeconds / 60), popups });
            Save();
            PlayerPrefs.Save();
        }
        else
        {
            double gap = Now - pausedAt;
            if (pendingScene != null) loadAt += gap;
            if (matchAt >= 0) matchPaused += gap;
            if (handAt >= 0) handAt += gap;
            if (afkAt >= 0) afkAt += gap;
            foreach (var panel in new System.Collections.Generic.List<GameObject>(panelTimes.Keys))
                panelTimes[panel] += gap;
            activeAt = perfAt = Now;
            sessionFinishes = 0;
            if (shopVisible)
            {
                shopVisible = false;
                SyncShop();
            }
            if (menuAt >= 0) menuAt += gap;
            if (scene == "Menu") BeginMenuSegment();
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
        instance.stallReported = false;
        instance.loadAt = Now;
        instance.pendingScene = target;
    }

    internal static void Scene(string name)
    {
        var t = instance;
        if (t == null) return;
        t.FinishMenuSegment(name == "GameScene - Copy" ? "match" : "navigation");
        if (!t.paused) t.FlushPerformance("scene");
        t.panelTimes.Clear();
        t.previousTab = null;
        t.chainIndex = 0;
        t.scene = name;
        t.last = "scene_open";
        t.slowReported = false;
        t.window = t.frames = 0;
        if (t.pendingScene == name)
            Log("scene_load_duration", new { schema_v = 2, target_kind = "scene", origin = "unknown",
                scene = name, ms = (int)((Now - t.loadAt) * 1000) });
        t.pendingScene = null;
        if (name == "Menu")
        {
            if (t.inMatch) t.FlushTurns(false);
            t.disconnectedAt = -1;
            if (t.inMatch) Log("match_return_unfinished", new { schema_v = 2, mode = t.lastMode,
                hand = t.data.lastHand, first_start = t.firstStart, exit_kind = "menu" });
            if (t.catchUpAt >= 0) Log("catchup_interrupted");
            t.catchUpAt = -1;
            t.inMatch = false;
            t.matchAt = -1;
            t.menuAt = Now;
            t.BeginMenuSegment();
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

    internal static bool IsDuplicateConnectionEvent(string name)
    {
        if (instance == null) return false;
        if (name == "match_disconnected") return instance.disconnectedAt >= 0;
        return name == "match_reconnected" && instance.disconnectedAt < 0;
    }

    internal static void Observe(string name)
    {
        var t = instance;
        if (t == null) return;
        switch (name)
        {
            case "shop_open":
                t.shopVisible = true;
                if (t.shopAt < 0) t.shopAt = Now;
                break;
            case "menu_summary": case "shop_visit": return;
            case "login_attempt":
                if (t.inMatch) t.FlushTurns(false);
                EndShop("close");
                t.matchAt = t.catchUpAt = t.resultAt = -1;
                t.loginAt = Now;
                t.disconnectedAt = -1;
                t.coin = t.cash = -1;
                t.coinReceipt = t.cashReceipt = null;
                t.clan = t.friends = null;
                t.balance = "unknown";
                t.paidGroup = t.coinGroup = t.cashGroup = t.lastMode = null;
                t.inMatch = t.afterResult = false;
                t.lastResult = "none";
                break;
            case "login_success":
            case "login_failed":
                if (t.loginAt > 0) Log("login_duration", new { result = name, ms = (int)((Now - t.loginAt) * 1000) });
                t.loginAt = 0;
                break;
            case "popup_shown": t.popups++; break;
            case "matchmaking_ready": t.idleReported = true; break;
            case "matchmaking_started":
                EndResult("replay");
                if (t.afterResult) Log("play_again_requested", new { streak = t.data.streak });
                t.afterResult = false;
                break;
            case "match_afk":
                t.turnAt = -1;
                if (t.inMatch && t.afkAt < 0) { t.afkAt = Now; t.afkCount++; }
                break;
            case "match_afk_return": t.FinishAfk(); break;
            case "match_disconnected":
                t.cardAt = 0;
                t.turnAt = -1;
                if (t.disconnectedAt < 0) { t.disconnects++; t.disconnectedAt = Now; }
                break;
            case "reconnect_failed":
                t.disconnectedAt = -1;
                if (t.inMatch) t.FlushTurns(false);
                t.inMatch = false;
                t.matchAt = -1;
                break;
            case "match_reconnected":
                if (t.disconnectedAt >= 0) Log("reconnect_duration", new { schema_v = 2, scope = "match",
                    duration = AnalyticsManager.DurationBand(Now - t.disconnectedAt), seconds = (int)(Now - t.disconnectedAt) });
                t.disconnectedAt = -1;
                break;
            case "catchup_started": t.turnAt = -1; t.catchUpAt = Now; break;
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
                if (t.inMatch) t.FlushTurns(false);
                if (t.inMatch) Log("match_abandoned", new { schema_v = 2, reason = "surrender", age_day = t.Age,
                    mode = t.lastMode, hand = t.data.lastHand, first_start = t.firstStart, exit_kind = "surrender" });
                t.inMatch = false;
                t.matchAt = -1;
                t.disconnectedAt = -1;
                break;
            case "daily_reward_claimed": t.data.reward = true; t.Save(); break;
            case "tutorial_finished": t.data.tutorial = true; t.Save(); break;
            case "gacha_success": t.data.gacha = true; t.Save(); break;
            case "chest_opened": t.data.chest = true; t.Save(); break;
            case "service_summary": case "interaction_summary": case "mode_summary":
            case "turn_summary": case "performance_summary": case "load_stalled": case "network_quality":
            case "app_backgrounded": case "low_fps_detected": case "balance_snapshot":
            case "currency_earned": case "currency_spent": case "daily_engagement":
            case "playtime_milestone": case "menu_without_match": return;
        }
        t.last = name;
    }

    string startingPolicy, startingGap;
    internal static void Match(int hash, string mode, bool? won, int bots, int seats, int? margin,
        string botPolicy = "unknown", string opponentGap = null)
    {
        var t = instance;
        if (t == null) return;
        t.CheckDay();
        var d = t.data;
        if (!won.HasValue)
        {
            t.FlushTurns(false);
            d.lastMatch = hash;
            d.lastHand = d.lastFinishedHand = 0;
            d.starts++;
            t.firstStart = d.starts == 1;
            t.roundCount = t.roundWins = t.hakemRounds = t.bids = t.passes = t.bidTotal = 0;
            t.contracts = t.made = t.maxDeficit = t.takeovers = 0;
            Array.Clear(t.trumpCounts, 0, t.trumpCounts.Length);
            t.lastMode = mode;
            t.matchBots = bots;
            t.startingPolicy = botPolicy;
            t.startingGap = opponentGap;
            t.matchPaused = 0;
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
            Log("match_context", new { schema_v = 2, first_start = t.firstStart,
                bot_policy = botPolicy, opponent_gap = opponentGap,
                mode, bots, humans = seats - bots, age_day = t.Age,
                ordinal = d.starts, t.balance, friendly = MatchmakingManager.IsFriendlyMatch,
                cost = MatchmakingManager.CurrentMode?.entryCost, currency = MatchmakingManager.CurrentMode?.entryType.ToString() });
            t.last = "match_started";
        }
        else
        {
            t.FlushTurns(true);
            t.sessionFinishes++;
            d.finishes++;
            d.todayFinishes++;
            if (won.Value) { d.wins++; d.todayWins++; d.streak = Math.Max(d.streak, 0) + 1; }
            else { d.todayLosses++; d.streak = Math.Min(d.streak, 0) - 1; }
            t.afterResult = true;
            t.inMatch = false;
            bool measured = t.matchAt >= 0 && hash == d.lastMatch;
            if (measured && t.roundCount > 0)
            {
                bool auction = mode is "Shelem" or "Tarneeb";
                bool trump = mode != "Liars";
                Log("mode_summary", new { schema_v = 2, mode, rounds = t.roundCount, wins = t.roundWins,
                    hakem_rounds = trump ? (int?)t.hakemRounds : null,
                    bids = auction ? (int?)t.bids : null, passes = auction ? (int?)t.passes : null,
                    bid_total = auction ? (int?)t.bidTotal : null, contracts = auction ? (int?)t.contracts : null,
                    made = auction ? (int?)t.made : null,
                    trump_clubs = trump ? (int?)t.trumpCounts[0] : null, trump_diamonds = trump ? (int?)t.trumpCounts[1] : null,
                    trump_hearts = trump ? (int?)t.trumpCounts[2] : null, trump_spades = trump ? (int?)t.trumpCounts[3] : null });
            }
            Log("match_score_summary", new {
                bot_policy = measured ? t.startingPolicy : null, opponent_gap = measured ? t.startingGap : null,
                rounds = measured ? (int?)t.roundCount : null,
                takeovers = measured ? (int?)t.takeovers : null,
                max_deficit = measured && t.roundCount > 0 ? (int?)t.maxDeficit : null,
                schema_v = 2, first_start = measured ? (bool?)t.firstStart : null,
                active_s = measured ? (int?)Math.Max(0, Now - t.matchAt - t.matchPaused) : null,
                bots = measured ? (int?)t.matchBots : null,
                mode, age_day = t.Age, result = won.Value ? "win" : "loss", margin,
                ordinal = d.finishes, today = d.todayFinishes, streak = d.streak,
                seconds = measured ? (int)(Now - t.matchAt) : -1,
                timeouts = measured ? t.timeouts : -1, disconnects = measured ? t.disconnects : -1,
                t.balance
            });
            t.FlushNetwork(measured);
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
        if (!finished) t.handAt = Now;
        int? duration = finished && t.handAt >= 0 ? (int)((Now - t.handAt) * 1000) : null;
        if (finished) t.handAt = -1;
        int ordinal = finished ? d.finishedHands : d.hands;
        Log(finished ? "hand_finished" : "hand_started",
            new { schema_v = 2, mode, number, ordinal, active_ms = duration, age_day = t.Age, existing = d.existing });
        t.Save();
    }

    internal static void Purchase(string product, bool recovered, string origin, string store)
    {
        var t = instance;
        if (t == null) return;
        if (t.shopAt >= 0 && !recovered && origin == "shop") t.confirmed++;
        int gap = t.data.lastPurchaseDay > 0 && !recovered ? Today - t.data.lastPurchaseDay : -1;
        string previousGap = gap switch
        {
            < 0 => null, 0 => "d0", 1 => "d1", <= 3 => "d2_3", <= 7 => "d4_7",
            <= 14 => "d8_14", <= 30 => "d15_30", _ => "d31_plus"
        };
        if (!recovered)
        {
            t.data.lastPurchaseDay = Today;
            t.data.purchaseCount++;
            t.Save();
        }
        bool first = !recovered && t.data.firstPurchaseDay < 0;
        if (first) { t.data.firstPurchaseDay = Today; t.Save(); }
        int coins = ShopUIManager.GetCoinRewardAmount(product);
        int cash = ShopUIManager.GetCashRewardAmount(product);
        bool firstCoin = !recovered && coins > 0 && !t.data.coinBuyer;
        if (firstCoin) { t.data.coinBuyer = true; t.Save(); }
        Log("purchase_context", new { schema_v = 2, origin, store, previous_gap = previousGap,
            player_level = ProgressManager.CurrentLevel, product, recovered, first_observed = first, age_day = t.Age,
            catalog_coins = coins, catalog_cash = cash, first_coin_bundle = firstCoin,
            matches = t.data.finishes });
    }

    void FlushNetwork(bool complete)
    {
        if (samples > 0)
            Log("network_quality", new { schema_v = 2, complete, mode = lastMode, samples, retryCount,
                mean_echo_ms = (int)(1000 * latency / samples) });
        samples = retryCount = 0;
        cardAt = latency = 0;
    }

    double cardAt;
    int samples, retryCount;
    double latency;
    internal static void CardSent()
    {
        var t = instance;
        if (t == null) return;
        t.cardAt = Now;
        if (t.turnAt < 0 || !t.inMatch) return;
        t.decisionMs += (Now - t.turnAt) * 1000;
        t.decisions++;
        t.turnAt = -1;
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
        var t = instance;
        if (open)
        {
            if (t.panelTimes.ContainsKey(panel)) return;
            t.panelTimes[panel] = Now;
            t.maxChain = Math.Max(t.maxChain, ++t.chainIndex);
            Log("popup_shown", new { schema_v = 2, panel = label, chain_index = t.chainIndex });
        }
        else if (t.panelTimes.TryGetValue(panel, out double shown))
        {
            t.panelTimes.Remove(panel);
            Log("popup_closed", new { schema_v = 2, panel = label, chain_index = t.chainIndex,
                duration = AnalyticsManager.DurationBand(Now - shown), close_reason = "unknown" });
            if (t.panelTimes.Count == 0) t.chainIndex = 0;
        }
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

    string previousTab;
    double tabAt;

    void Tab()
    {
        if (FooterMenu.Instance == null) return;
        string tab = FooterMenu.Instance.CurrentTab switch
        { 0 => "shop", 1 => "skins", 2 => "home", 3 => "social", 4 => "clan", _ => "other" };
        if (previousTab == tab) return;
        Log("menu_tab", new { schema_v = 2, tab, previous_tab = previousTab,
            previous_duration = previousTab == null ? null : AnalyticsManager.DurationBand(Now - tabAt) });
        previousTab = tab;
        tabAt = Now;
    }

    // Attribute only a matching wallet change following an explicit receipt.
    // Never emit another money event from an operation callback.
    private sealed class ExpectedEffect
    {
        internal int delta;
        internal string flow;
        internal double until;
    }

    private ExpectedEffect coinReceipt, cashReceipt;
    internal static void ExpectWallet(string flow, int coins, int cashAmount = 0)
    {
        var t = instance;
        if (t == null || t.paused) return;
        void Set(ref ExpectedEffect pending, int amount)
        {
            if (amount == 0) return;
            bool ambiguous = pending != null && pending.until >= Now;
            pending = new ExpectedEffect { flow = ambiguous ? null : flow, delta = amount, until = Now + 3 };
        }
        if (t.coin >= 0) Set(ref t.coinReceipt, coins);
        if (t.cash >= 0) Set(ref t.cashReceipt, cashAmount);
    }

    void Coins(int value) => Changed("coin", ref coin, value);
    void Cash(int value) => Changed("cash", ref cash, value);
    void Changed(string currency, ref int previous, int value)
    {
        if (value < 0 || value == previous) return;
        var expected = currency == "coin" ? coinReceipt : cashReceipt;
        if (currency == "coin") coinReceipt = null;
        else cashReceipt = null;
        string flow = expected != null && expected.until >= Now && expected.delta == value - previous
            ? expected.flow : null;
        if (previous >= 0)
            Log(value > previous ? "currency_earned" : "currency_spent",
                new { schema_v = 2, currency, amount = Math.Abs(value - previous), scene, context = last,
                    source = value > previous ? flow : null, sink = value < previous ? flow : null,
                    attribution = flow == null ? "unattributed" : "confirmed",
                    balance_before = AnalyticsManager.MoneyBand(previous, currency == "cash"),
                    balance_after = AnalyticsManager.MoneyBand(value, currency == "cash") });
        previous = value;
        Snapshot("wallet");
    }

    static string Band(int plays) => plays switch
    {
        < 0 => null, 0 => "none", <= 2 => "low", <= 5 => "medium", <= 10 => "high", _ => "11_plus"
    };

    internal static void Snapshot(string trigger = "catalog")
    {
        var t = instance;
        if (t == null || t.coin < 0 || t.cash < 0 || TableConfigManager.LoadedModes == null) return;
        int coins = -1, cashPlays = -1;
        bool free = false;
        foreach (var table in TableConfigManager.LoadedModes)
        {
            if (table == null || table.entryCost < 0 || table.modeName == "Friendly") continue;
            if (table.entryType != CurrencyType.Coin && table.entryType != CurrencyType.Cash) continue;
            if (table.entryCost == 0) free = true;
            else if (table.entryType == CurrencyType.Coin) coins = Math.Max(coins, t.coin / table.entryCost);
            else cashPlays = Math.Max(cashPlays, t.cash / table.entryCost);
        }
        int plays = Math.Max(coins, cashPlays);
        string paid = Band(plays), group = free ? "11_plus" : paid ?? "unknown";
        if (group == t.balance && t.coinGroup == Band(coins) && t.cashGroup == Band(cashPlays)
            && t.freeTable == free && t.paidGroup == paid) return;

        if (t.paidGroup == null) trigger = "init";
        if (paid != null && paid != t.paidGroup)
        {
            var change = new { schema_v = 2, paid_group = paid, has_free_table = free, trigger };
            if (paid == "none") Log("no_affordable_table", change);
            if (paid == "low") Log("low_balance", change);
            if (t.paidGroup == "none" && plays > 0) Log("balance_recovered", change);
        }
        t.balance = group;
        t.paidGroup = paid;
        t.coinGroup = Band(coins);
        t.cashGroup = Band(cashPlays);
        t.freeTable = free;
#if UNITY_ANDROID
        try
        {
            var profile = new UserProfile().Apply(Attr.CustomBoolean("has_free_table").WithValue(free))
                .Apply(Attr.CustomString("paid_balance_group").WithValue(paid ?? "no_paid"));
            if (paid != null) profile.Apply(Attr.CustomBoolean("can_afford_paid_table").WithValue(plays > 0));
            AppMetrica.ReportUserProfile(profile);
        }
        catch (Exception) { Debug.LogWarning("Paid balance profile update failed."); }
#endif
        Log("balance_snapshot", new { schema_v = 2, t.coin, t.cash, group, age_day = t.Age,
            paid_coin_plays = t.coinGroup, paid_cash_plays = t.cashGroup, paid_group = paid,
            has_free_table = free, can_afford_paid_table = plays < 0 ? (bool?)null : plays > 0,
            basis = plays < 0 ? "no_paid" : "ready", trigger });
    }

#if UNITY_ANDROID
    internal static void Profile(UserProfile profile)
    {
        var t = instance;
        if (t == null) return;
        profile.Apply(Attr.CustomString("balance_group").WithValue(t.balance))
            .Apply(Attr.CustomNumber("active_days").WithValue(t.data.activeDays))
            .Apply(Attr.CustomNumber("purchase_count").WithValue(t.data.purchaseCount))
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
