using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;

/// <summary>UI-independent gateway. Prices, rolls, timers and inventory are authoritative on the server.</summary>
public static class GachaService
{
    public static event Action StateChanged;
    public static event Action CatalogChanged;
    public static event Action<string> RequestFailed;
    public static int CurrentArena => (int?)state?["RoomStage"] ?? 0;
    public static bool IsReady { get { return state != null; } }
    public static bool HasPendingOperation { get { return pending != null; } }
    public static bool IsBusy { get { return inFlight; } }
    /// <summary>Server release gate: gacha is not open for this account yet.</summary>
    public static bool IsLocked => !ProgressManager.UsesAccountProgression || serverLocked;
    public static JObject StateSnapshot { get { return state == null ? null : (JObject)state.DeepClone(); } }
    public static JObject CatalogSnapshot { get { return catalog == null ? null : (JObject)catalog.DeepClone(); } }
    internal static bool HasCatalog => catalog != null;

    // Inventory rendering needs only these values. Keep the mutable catalog private.
    internal static (int startLevel, int? unlockRoomLevel, int maxLevel) GetItemLevels(int itemId)
    {
        if (catalog?["Items"] is JArray items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is JObject item) || (int?)item["ItemId"] != itemId) continue;
                return ((int?)item["StartLevel"] ?? 1, (int?)item["UnlockRoomLevel"],
                    (int?)item["MaxLevel"] ?? int.MaxValue);
            }
        }
        return (1, null, int.MaxValue);
    }

    public static long Revision { get { return state == null ? -1 : (long)state["Revision"]; } }
    public static long EstimatedServerUtcTicks { get { return serverTicks + (long)((Time.realtimeSinceStartupAsDouble - syncTime) * TimeSpan.TicksPerSecond); } }
    private static JObject state, catalog;
    private static Pending pending;
    private static bool inFlight;
    private static bool serverLocked;
    private static string account;
    private static int epoch;
    private static int layoutGeneration;
    private static long serverTicks;
    private static int lastProgressLevel;
    private static double syncTime;
    private static GachaTransportRunner runner;
    private static readonly List<Action> cancellations = new List<Action>();
    private sealed class Pending
    {
        public string Id, Action, Payload, Account, AnalyticsItem;
        public long Revision;
        public JObject ItemsBefore;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (!ProgressManager.UsesAccountProgression) return;
        TetraServer.OnLoginToServer -= LoggedIn;
        TetraServer.OnLoginToServer += LoggedIn;
        TetraServer.OnDisconnect -= Disconnected;
        TetraServer.OnDisconnect += Disconnected;
        ProgressManager.OnTrophyChanged -= TrophyChanged;
        ProgressManager.OnTrophyChanged += TrophyChanged;
        ProgressManager.OnXpChanged -= ProgressChanged;
        ProgressManager.OnXpChanged += ProgressChanged;
    }

    private static void LoggedIn()
    {
        CancelRequests();
        epoch++;
        string current = TetraServer.AccountId;
        if (account != current) { pending = null; catalog = null; }
        account = current; state = null; inFlight = false; serverLocked = false;
        lastProgressLevel = ProgressManager.CurrentLevel;
        NotifyListeners(StateChanged);
        // Entity initialization is lazy; welcome-resource initialization remains owned by Economy.
        Refresh(null, NotifyError);
        LoadCatalog(null, NotifyError);
    }

    private static void TrophyChanged(int trophy)
    {
        if (!TetraServer.IsOnline || !ProgressManager.IsPalaceUnlocked) return;
        if (CurrentArena >= Math.Max(1, ProgressManager.MaxArenaUnlocked) && !serverLocked &&
            (int?)state?["RoomProgress"]?["Trophy"] == trophy) return;
        Refresh(null, NotifyError);
        if (catalog == null) LoadCatalog(null, NotifyError);
    }

    private static void ProgressChanged(int xp)
    {
        int level = ProgressManager.GetLevelFromTotalXP(xp);
        if (level == lastProgressLevel) return;
        lastProgressLevel = level;
        if (!ProgressManager.IsPalaceUnlocked || !TetraServer.IsOnline) return;
        Refresh(null, NotifyError);
        if (catalog == null) LoadCatalog(null, NotifyError);
    }

    private static void Disconnected(DisconnectReason reason)
    { epoch++; CancelRequests(); state = null; inFlight = false; NotifyListeners(StateChanged); }

    private static void CancelRequests()
    { var callbacks = cancellations.ToArray(); cancellations.Clear(); foreach (var cancel in callbacks) cancel(); }

    public static void Refresh(Action<JObject> success = null, Action<string> error = null)
        => Refresh(success, error, false);

    // Equal revisions can still carry new match, progression or layout data.
    private static bool SameMenuState(JObject previous, JObject next)
    {
        if (previous == null || previous.Count != next.Count) return false;
        foreach (var field in next)
            if (field.Key != "ServerUtcTicks" && !JToken.DeepEquals(previous[field.Key], field.Value))
                return false;
        return true;
    }

    internal static void Refresh(Action<JObject> success, Action<string> error, bool skipUnchanged)
    {
        int generation = layoutGeneration;
        Send("GetState", result =>
        {
            if (state == null || (long)result["Revision"] >= Revision)
            {
                // A GetState started before confirmation can carry the same inventory revision.
                if (generation != layoutGeneration && state?["LayoutJson"] != null)
                    result["LayoutJson"] = state["LayoutJson"].DeepClone();
                serverTicks = (long)result["ServerUtcTicks"]; syncTime = Time.realtimeSinceStartupAsDouble;
                bool notify = !skipUnchanged || !SameMenuState(state, result);
                // Send parses a fresh object. Only hand out copies to external callbacks.
                state = result;
                if (notify) NotifyListeners(StateChanged);
            }
            success?.Invoke((JObject)result.DeepClone());
        }, error);
    }

    internal static void SavePalaceLayout(string json, string previous, Action success, Action<string> error)
    {
        Send("SavePalaceLayout", result =>
        {
            bool saved = (string)result["LayoutJson"] == json;
            AnalyticsManager.Track("palace_action", new { schema_v = 2, action = "save", result = saved ? "success" : "failed" });
            if ((string)result["LayoutJson"] != json) { error("InvalidGachaResponse"); return; }
            layoutGeneration++;
            if (state != null) state["LayoutJson"] = json;
            success();
            NotifyListeners(StateChanged);
        }, code =>
        {
            AnalyticsManager.Track("palace_action", new { schema_v = 2, action = "save", result = "failed" });
            error?.Invoke(code);
        }, json, previous ?? "[]");
    }

    public static void LoadCatalog(Action<JObject> success = null, Action<string> error = null)
    {
        Send("GetCatalog", result =>
        { catalog = (JObject)result.DeepClone(); NotifyListeners(CatalogChanged); success?.Invoke((JObject)result.DeepClone()); }, error);
    }

    public static void GetMatchXp(string sessionId, Action<int> success, Action<string> error)
    {
        Send("GetMatchXp", result => success?.Invoke((int?)result["XpGiven"] ?? 0), error, sessionId);
    }

    public static void GetUpgradeQuote(int itemId, Action<JObject> success, Action<string> error)
    { Send("GetUpgradeQuote", success, error, itemId); }

#if UNITY_EDITOR
    public static void GrantTestChest(string chestType, bool readyImmediately, Action<JObject> success, Action<string> error)
    { Mutate("GrantTestChest", new JObject { ["ChestType"] = chestType, ["ReadyImmediately"] = readyImmediately }, success, error); }
#endif

    public static void StartParallelChest(string chestId, int maxCashCost, Action<JObject> success, Action<string> error)
    { Mutate("StartParallelChest", new JObject { ["ChestId"] = chestId, ["MaxCashCost"] = maxCashCost }, success, error); }

    public static void StartChest(string chestId, Action<JObject> success, Action<string> error)
    { Mutate("StartChest", new JObject { ["ChestId"] = chestId }, success, error); }
    public static void OpenChest(string chestId, Action<JObject> success, Action<string> error)
    { Mutate("OpenChest", new JObject { ["ChestId"] = chestId }, success, error); }
    public static void SpeedupChest(string chestId, Action<JObject> success, Action<string> error, int maxCashCost = -1)
    {
        var payload = new JObject { ["ChestId"] = chestId };
        if (maxCashCost >= 0) payload["MaxCashCost"] = maxCashCost;
        Mutate("SpeedupChest", payload, success, error);
    }
    public static void BuyChest(string offer, int maxCashCost, Action<JObject> success, Action<string> error)
    { Mutate("BuyChest", new JObject { ["Offer"] = offer, ["MaxCashCost"] = maxCashCost }, success, error); }
    public static bool HasPendingChestPurchase(string offer) =>
        pending?.Action == "BuyChest" && (string)JObject.Parse(pending.Payload)["Offer"] == offer;
    public static bool HasPendingItemUpgrade(int itemId) =>
        pending?.Action == "UpgradeItem" && (int?)JObject.Parse(pending.Payload)["ItemId"] == itemId;
    internal static bool HasPendingPalaceColor(int itemId) =>
        pending?.Action == "SetPalaceColor" && (int?)JObject.Parse(pending.Payload)["ItemId"] == itemId;
    internal static bool HasPalaceColors(int itemId) => state?["PalaceColors"]?[itemId.ToString()] is JObject;
    internal static void SetPalaceColor(int itemId, string color, int maxCoinCost, Action<JObject> success, Action<string> error)
    {
        Mutate("SetPalaceColor", new JObject { ["ItemId"] = itemId, ["Color"] = color, ["MaxCoinCost"] = maxCoinCost },
            success, error);
    }
    public static void UpgradeItem(int itemId, int expectedLevel, Action<JObject> success, Action<string> error)
    { Mutate("UpgradeItem", new JObject { ["ItemId"] = itemId, ["ExpectedLevel"] = expectedLevel }, success, error); }
    public static void ClaimPrestige(int threshold, Action<JObject> success, Action<string> error)
    { Mutate("ClaimPrestige", new JObject { ["Threshold"] = threshold }, success, error); }

    public static void SelectAppearance(int itemId, int level, Action<JObject> success, Action<string> error)
    { Mutate("SelectAppearance", new JObject { ["ItemId"] = itemId, ["Level"] = level }, success, error); }

    private static void Mutate(string action, JObject payload, Action<JObject> success, Action<string> error)
    {
        if (!IsReady) { error?.Invoke("GachaNotReady"); return; }
        if (pending != null || inFlight) { error?.Invoke("GachaOperationPending"); return; }
        string analyticsItem = payload?["ItemId"]?.Type == JTokenType.Integer ? payload["ItemId"].ToString() : null;
        if (action != "GrantTestChest") AnalyticsManager.Track("gacha_attempt", new { schema_v = 2, action, item = analyticsItem });
        pending = new Pending
        {
            Id = Guid.NewGuid().ToString("N"),
            Action = action,
            AnalyticsItem = analyticsItem,
            Payload = payload.ToString(Formatting.None),
            Revision = Revision,
            Account = TetraServer.AccountId,
            ItemsBefore = state["Items"] as JObject
        };
        RetryPending(success, error);
    }

    /// <summary>After timeout/reconnect, retry exactly the same operation rather than creating a second purchase.</summary>
    public static void RetryPending(Action<JObject> success, Action<string> error)
    {
        if (inFlight) { error?.Invoke("GachaOperationPending"); return; }
        if (pending == null) { error?.Invoke("NoPendingOperation"); return; }
        if (pending.Account != TetraServer.AccountId) { pending = null; error?.Invoke("GachaAccountChanged"); return; }
        var operation = pending;
        var request = new FlexData();
        request["RequestId"].asString = operation.Id;
        request["Action"].asString = operation.Action;
        request["Revision"].asString = operation.Revision.ToString(CultureInfo.InvariantCulture);
        request["Payload"].asString = operation.Payload;
        inFlight = true;
        Send("Execute", result =>
        {
            // Older servers omit NewItemIds. The pending request retains pre-purchase ownership for retries.
            if (result["Reward"] is JObject reward && reward["NewItemIds"] == null &&
                reward["Cards"] is JObject cards && operation.ItemsBefore != null)
            {
                var newItemIds = new JArray();
                foreach (var card in cards.Properties())
                    if ((int)card.Value > 0 && int.TryParse(card.Name, out int id) && id > 0 &&
                        (bool?)operation.ItemsBefore[card.Name]?["Owned"] == false)
                        newItemIds.Add(id);
                reward["NewItemIds"] = newItemIds;
            }
            if (operation.Action != "GrantTestChest")
                AnalyticsManager.Track("gacha_success", new { schema_v = 2, action = operation.Action, item = operation.AnalyticsItem });
            if (operation.Action == "OpenChest")
                AnalyticsManager.Track("chest_opened", new { schema_v = 2, origin = "menu",
                    kind = result["ChestType"]?.Type == JTokenType.String ? (string)result["ChestType"] : "other" });
            if (operation.Action != "GrantTestChest" && result["Reward"] is JObject granted)
                ReportReward(granted, operation.ItemsBefore, result["ChestType"]);
            pending = null;
            Refresh(_ =>
            {
                inFlight = false;
                CurrencyManager.Refresh(); ProgressManager.Refresh(); success?.Invoke(result);
            }, refreshError =>
            {
                // The mutation succeeded. Report its receipt even if the follow-up refresh failed.
                inFlight = false; NotifyError(refreshError); success?.Invoke(result);
            });
        }, code =>
        {
            inFlight = false;
            // Business errors are final; transport errors retain the original request for a safe retry.
            if (code != "GachaTimeout" && code != "GachaTransportError" && code != "GachaOffline")
            {
                if (operation.Action != "GrantTestChest")
                    AnalyticsManager.Track("gacha_failed", new { schema_v = 2, action = operation.Action, stage = "server", reason = "server" });
                pending = null;
            }
            error?.Invoke(code);
            if (code == "StaleRevision") Refresh(null, NotifyError);
        }, request);
    }

    private static void ReportReward(JObject reward, JObject before, JToken type)
    {
        try
        {
            if (!(reward["Cards"] is JObject cards)) return;
            int common = 0, rare = 0, epic = 0, legendary = 0, other = 0, duplicates = 0;
            bool known = before != null;
            foreach (var card in cards.Properties())
            {
                if (!int.TryParse(card.Name, out int id) || !int.TryParse(card.Value.ToString(), out int count) || count <= 0) continue;
                bool? owned = (bool?)before?[card.Name]?["Owned"];
                if (!owned.HasValue) known = false;
                else duplicates += owned.Value ? count : count - 1;
                string rarity = null;
                if (catalog?["Items"] is JArray items)
                    foreach (var item in items)
                        if ((int?)item["ItemId"] == id) { rarity = (string)item["Rarity"]; break; }
                switch (rarity)
                {
                    case "Common": common += count; break;
                    case "Rare": rare += count; break;
                    case "Epic": epic += count; break;
                    case "Legendary": legendary += count; break;
                    default: other += count; break;
                }
            }
            AnalyticsManager.Track("reward_summary", new { schema_v = 2, kind = (string)type ?? "other",
                items = common + rare + epic + legendary + other, common, rare, epic, legendary, other,
                duplicates = known ? (int?)duplicates : null });
        }
        catch (Exception) { Debug.LogWarning("Reward analytics unavailable."); }
    }

    // A broken view must not interrupt the mutation receipt or leave inFlight set.
    private static void NotifyListeners(Action listeners)
    {
        if (listeners == null) return;
        foreach (Action listener in listeners.GetInvocationList())
        {
            try { listener(); }
            catch (Exception error) { Debug.LogException(error); }
        }
    }

    private static void NotifyError(string code) { RequestFailed?.Invoke(code); }
    private static void Send(string method, Action<JObject> success, Action<string> error, params object[] args)
    {
        if (!ProgressManager.UsesAccountProgression) { error?.Invoke("GachaLocked"); return; }
        if (!TetraServer.IsOnline) { error?.Invoke("GachaOffline"); return; }
        var entity = TetraServer.EntityManager.GetEntity(ServerEntities.GachaInventory, ServerEntities.Manager);
        if (entity == null) { error?.Invoke("GachaUnavailable"); return; }
        int generation = epoch;
        double analyticsAt = Time.realtimeSinceStartupAsDouble;
        var onFailure = error;
        error = code =>
        {
            PlayerEngagementAnalytics.ServiceRequest(method, analyticsAt, true);
            onFailure?.Invoke(code);
        };
        bool completed = false;
        Action cancel = () => { if (completed) return; completed = true; error?.Invoke("GachaOffline"); };
        cancellations.Add(cancel);
        if (runner == null)
        {
            var go = new GameObject("GachaTransport");
            UnityEngine.Object.DontDestroyOnLoad(go); runner = go.AddComponent<GachaTransportRunner>();
        }
        runner.StartCoroutine(Timeout(() => completed || generation != epoch, () => { completed = true; cancellations.Remove(cancel); error?.Invoke("GachaTimeout"); }));
        entity.RPC(method, callback =>
        {
            if (completed || generation != epoch) return;
            completed = true;
            cancellations.Remove(cancel);
            if (!callback.Success)
            {
                GameLog.LogWarning("[Gacha] RPC " + method + " failed: " + callback.Error);
                error?.Invoke("GachaTransportError"); return;
            }
            JObject result;
            try { result = JObject.Parse(callback.Value); }
            catch { error?.Invoke("InvalidGachaResponse"); return; }
            if ((string)result["Status"] != "Success")
            {
                string code = (string)result["Code"] ?? "GachaRequestFailed";
                if (code == "GachaLocked" && !serverLocked) { serverLocked = true; NotifyListeners(StateChanged); }
                error?.Invoke(code); return;
            }
            if (serverLocked && (method == "GetState" || method == "GetCatalog")) { serverLocked = false; NotifyListeners(StateChanged); }
            PlayerEngagementAnalytics.ServiceRequest(method, analyticsAt, false);
            success?.Invoke(result);
        }, args);
    }

    private static IEnumerator Timeout(Func<bool> finished, Action timeout)
    {
        double end = Time.realtimeSinceStartupAsDouble + 15;
        while (!finished() && Time.realtimeSinceStartupAsDouble < end) yield return null;
        if (!finished()) timeout();
    }
}
