using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Tetra.Data;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Hokm;
using Newtonsoft.Json.Linq;
using System;

public class MatchmakingManager : MonoBehaviour
{
    private const string MatchmakingLoopSoundName = "MatchmakingLoop";

    public static bool IsFriendlyMatch { get; private set; }
    public static GameModeConfig CurrentMode { get; private set; }
    internal static bool UsesTeamLobby { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void InitializeTeamLobbyVersion()
    {
        UsesTeamLobby = SupportsTeamLobby(Application.version);
    }

    internal static bool SupportsTeamLobby(string version)
    {
        return Version.TryParse(version, out var parsed) && parsed >= new Version(1, 83);
    }

    [Header("Static Table UIs")]
    [SerializeField] private TableUIItem[] staticTableUIItems;

    [Header("Matchmaking UI Panel (Regular)")]
    public GameObject matchmakingPanel;

    [Header("Timer Display")]
    [SerializeField] private TMP_Text timerText;

    [Header("Player Info in Slots")]
    [SerializeField] private UVRoulette[] playerAvatarRoulettes;
    [SerializeField] private TMP_Text[] playerNameTexts;
    [SerializeField] private AvatarDatabase avatarDatabase;
    [SerializeField] private Sprite defaultAvatarSprite;

    [Header("Cancel Button")]
    [SerializeField] private Button cancelButton;

    private TetraServer.Lobby currentLobby;
    public bool isMatching { get; private set; } = false;
    private float matchTimer = 0f;
    private bool timerStarted = false;
    private GameModeConfig selectedMode;

    // کالبک برای آپدیت UI بازی دوستانه
    private Action<TetraServer.Lobby> onLobbyUpdatedCallback;

    void Start()
    {
        // کدهای اصلی شما برای مخفی کردن پنل و تنظیم دکمه کنسل
        if (matchmakingPanel != null)
            matchmakingPanel.SetActive(false);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(CancelMatchmaking);

        // دریافت اطلاعات تمام میزها از سرور در پس‌زمینه
        TableConfigManager.FetchTablesConfig((success) =>
        {
            if (!success)
                Debug.LogError("[Matchmaking] Failed to load table configs.");
        });
    }

    void Update()
    {
        if (!timerStarted) return;

        matchTimer += Time.deltaTime;

        if (timerText != null)
            timerText.text = Mathf.FloorToInt(matchTimer).ToString();
    }

    private int searchGeneration;

    public static void RestoreSessionMode(string modeName)
    {
        IsFriendlyMatch = modeName == "Friendly";
        if (IsFriendlyMatch || (CurrentMode != null && CurrentMode.modeName != modeName)) CurrentMode = null;
    }

    public void StartFriendlyMatchNetwork(string roomCode, int handsCount, bool isHost, Action<TetraServer.Lobby> uiCallback)
    {
        if (!TetraServer.IsConnected || isMatching) return;

        ClearLeftSession();
        searchStartedAt = Time.realtimeSinceStartupAsDouble;
        isMatching = true;
        int generation = ++searchGeneration;
        if (UsesTeamLobby) RestoreSessionMode("Friendly");
        else IsFriendlyMatch = true;
        AnalyticsManager.Track("matchmaking_started", new { mode = "Friendly", host = isHost });
        onLobbyUpdatedCallback = uiCallback;

        HokmMatchConfig.I.ApplyRules("Friendly", handsCount, true);

        FlexData inputFlexData = new FlexData();
        inputFlexData["ModeName"].asString = "Friendly";
        inputFlexData[HokmGameSession.MatchIntroVersionInputKey].asInt = HokmGameSession.MatchIntroVersion;
        inputFlexData[HokmGameSession.PalaceIntroVersionInputKey].asInt = HokmGameSession.PalaceIntroVersion;
        // The matchmaking script sets this again when the match starts, also for hosts on older versions.
        inputFlexData[HokmGameSession.FriendlyHostInputKey].asInt = isHost ? 1 : 0;
        inputFlexData["RoomCode"].asString = roomCode;
        inputFlexData["HandsCount"].asInt = handsCount;
        inputFlexData["WinsNeeded"].asInt = handsCount;

        // استفاده از اسم میزی که در سرور برای بازی دوستانه ساختی
        TraceSearch("request", "FriendlyMatch");
        TetraServer.Match.Make("FriendlyMatch", inputFlexData,
            (matchResult) =>
            {
                if (this == null || generation != searchGeneration) return;
                if (matchResult.Status == Status.Success)
                {
                    StartCoroutine(WaitForGameSession(generation));
                }
                // Leaving the room for a regular table also ends this request.
                else if (leavingFriendlyRoom) friendlyRequestEnded = true;
                else
                {
                    ReportSearchFailure("FriendlyMatch", matchResult);
                    FailMatchmaking("server");
                }
            },
            (lobby) =>
            {
                if (this != null && generation == searchGeneration) HandleActiveLobby(lobby);
            });
    }

    // ==========================================
    // بخش قبلی: میزهای عادی و پولی شما
    // ==========================================
    public void StartMatchmaking(GameModeConfig selectedConfig)
    {
        if (!TetraServer.IsConnected || leavingFriendlyRoom) return;
        // A friendly room stays open when its panel is closed. It is left only once the entry cost is covered.
        if (isMatching && !CanLeaveFriendlyRoom()) return;

        selectedMode = selectedConfig;
        ReportEntry("table_entry_attempt");

        if (selectedMode.entryType == CurrencyType.Coin)
        {
            if (CurrencyManager.HasEnoughCoin(selectedMode.entryCost))
            {
                StartActualMatch();
            }
            else
            {
                ReportEntry("table_entry_shortage");
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(selectedMode.entryCost,
                    (requiredCash) => { CurrencyManager.ExchangeCashForCoin(requiredCash, StartActualMatch, (err) => Debug.LogError(err)); },
                    OpenShop);
            }
        }
        else if (selectedMode.entryType == CurrencyType.Cash)
        {
            if (CurrencyManager.HasEnoughCash(selectedMode.entryCost)) StartActualMatch();
            else
            {
                ReportEntry("table_entry_shortage");
                NotEnoughCurrencyManager.Instance.HandleCashShortage(selectedMode.entryCost, OpenShop);
            }
        }
    }

    /// <summary>Called instead of opening the shop in a scene without one.</summary>
    internal Action ShopUnavailable;

    private void OpenShop()
    {
        if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked();
        else ShopUnavailable?.Invoke();
    }

    private void ReportEntry(string eventName)
    {
        bool cash = selectedMode.entryType == CurrencyType.Cash;
        int available = cash ? CurrencyManager.Cash : CurrencyManager.Coin;
        AnalyticsManager.Track(eventName, new
        {
            schema_v = 2,
            funds = AnalyticsManager.MoneyBand(available, cash),
            deficit = available >= 0 && available < selectedMode.entryCost
                ? AnalyticsManager.MoneyBand(selectedMode.entryCost - available, cash) : null,
            mode = selectedMode.modeName,
            currency = selectedMode.entryType.ToString(),
            cost = selectedMode.entryCost
        });
    }

    private double searchStartedAt;
    private int SearchWaitMs => (int)Math.Max(0, (Time.realtimeSinceStartupAsDouble - searchStartedAt) * 1000);
    private string SearchWait
    {
        get
        {
            double seconds = Time.realtimeSinceStartupAsDouble - searchStartedAt;
            if (seconds < 5) return "0_5s";
            if (seconds < 15) return "5_15s";
            if (seconds < 30) return "15_30s";
            return "30s_plus";
        }
    }

    // The SDK clears this flag only when a match finishes, so it stays set after a surrender
    // and the next friendly lobby would never refresh.
    private static void ClearLeftSession() => TetraServer.HasGameSession = false;

    private bool leavingFriendlyRoom, friendlyRequestEnded;

    private bool CanLeaveFriendlyRoom()
    {
        var friendly = FriendlyMatchUIManager.Instance;
        if (!IsFriendlyMatch || friendly == null) return false;
        if (!friendly.IsStarting && !TetraServer.HasGameSession) return true;
        friendly.ShowChatActionNotice("ابتدا از اتاق فعلی خارج شوید");
        return false;
    }

    // The server rejects a new search until the previous one is cancelled, so wait for its answer.
    private void LeaveFriendlyRoomAndStart()
    {
        if (leavingFriendlyRoom || !CanLeaveFriendlyRoom()) return;
        leavingFriendlyRoom = true;
        friendlyRequestEnded = false;
        int generation = searchGeneration;
        TetraServer.Match.Cancel(result =>
        {
            if (this == null) return;
            leavingFriendlyRoom = false;
            if (generation != searchGeneration) return;
            if (!result.Success && !friendlyRequestEnded)
            {
                // The friendly match was already being created.
                FriendlyMatchUIManager.Instance?.ShowChatActionNotice("ابتدا از اتاق فعلی خارج شوید");
                return;
            }
            AnalyticsManager.Track("matchmaking_cancelled", new { mode = SearchMode, schema_v = 2, wait = SearchWait, wait_ms = SearchWaitMs });
            FriendlyMatchUIManager.Instance?.LeaveRoomOpen();
            ResetMatchmaking();
            StartActualMatch();
        });
    }

    private void StartActualMatch()
    {
        if (isMatching) { LeaveFriendlyRoomAndStart(); return; }
        ClearLeftSession();
        searchStartedAt = Time.realtimeSinceStartupAsDouble;
        isMatching = true;
        int generation = ++searchGeneration;
        IsFriendlyMatch = false;
        matchmakingPanel.SetActive(true);
        StartMatchmakingLoopSound();
        UpdateUISlots(0);
        matchTimer = 0f;
        timerStarted = true;
        CurrentMode = selectedMode;
        TableConfigManager.SaveActiveMode(selectedMode);

        int winsNeeded = selectedMode.handsPerRound;
        if (HokmMatchConfig.TryGetWinsNeededForMode(selectedMode.modeName, out int configuredWins))
        {
            winsNeeded = GameModes.ResolveWinsNeeded(selectedMode.modeName, selectedMode.handsPerRound, configuredWins);
        }

        HokmMatchConfig.I.ApplyRules(selectedMode.modeName, winsNeeded, true);

        FlexData inputFlexData = new FlexData();
        inputFlexData["ModeName"].asString = selectedMode.modeName;
        inputFlexData[HokmGameSession.MatchIntroVersionInputKey].asInt = HokmGameSession.MatchIntroVersion;
        inputFlexData[HokmGameSession.PalaceIntroVersionInputKey].asInt = HokmGameSession.PalaceIntroVersion;
        inputFlexData["WinsNeeded"].asInt = winsNeeded;

        if (selectedMode.modeName == CoupRules.ModeName)
        {
            // Sent with the session so every client and every reconnect plays the same rules.
            inputFlexData[HokmMatchConfig.CoupOnCutInputKey].asBool = selectedMode.coupOnCut;
            inputFlexData[HokmMatchConfig.CoupOnJackInputKey].asBool = selectedMode.coupOnJack;
        }
        else if (selectedMode.modeName == UpsideRules.ModeName)
        {
            inputFlexData[HokmMatchConfig.UpsideRevolutionInputKey].asBool = selectedMode.upsideRevolution;
            inputFlexData[HokmMatchConfig.UpsideBlindHakemInputKey].asBool = selectedMode.upsideBlindHakem;
            inputFlexData[HokmMatchConfig.UpsideFlameInputKey].asBool = selectedMode.upsideFlame;
        }
        else if (selectedMode.modeName == TreasureRules.ModeName)
        {
            inputFlexData[HokmMatchConfig.TreasureStarsInputKey].asBool = selectedMode.treasureStars;
            inputFlexData[HokmMatchConfig.TreasureBombInputKey].asBool = selectedMode.treasureBomb;
            inputFlexData[HokmMatchConfig.TreasureGoldenInputKey].asBool = selectedMode.treasureGolden;
        }
        else if (selectedMode.modeName == ThunderRules.ModeName)
        {
            inputFlexData[HokmMatchConfig.ThunderTenCardInputKey].asBool = selectedMode.thunderTenCard;
            inputFlexData[HokmMatchConfig.ThunderSpeedRumbleInputKey].asBool = selectedMode.thunderSpeedRumble;
        }
        else if (selectedMode.modeName == LiarsGame.ModeName)
        {
            inputFlexData[HokmMatchConfig.LiarsDevilCardInputKey].asBool = selectedMode.liarsDevilCard;
            inputFlexData[HokmMatchConfig.LiarsJokerCountInputKey].asInt = selectedMode.liarsJokerCount;
            inputFlexData[HokmMatchConfig.LiarsHandSizeInputKey].asInt = selectedMode.liarsHandSize;
            inputFlexData[HokmMatchConfig.LiarsChamberCountInputKey].asInt = selectedMode.liarsChamberCount;
            inputFlexData[HokmMatchConfig.LiarsTurnSecondsInputKey].asInt = selectedMode.liarsTurnSeconds;
        }

        string matchKey = "main";
        if (selectedMode.modeName == "Table_3") matchKey = "match_table_3";
        else if (selectedMode.modeName == "Table_4") matchKey = "match_table_4";
        else if (selectedMode.modeName == "Table_1_v2") matchKey = "match_table_1_v2";
        else if (selectedMode.modeName == "Table_2_v2") matchKey = "match_table_2_v2";
        else if (selectedMode.modeName == TarneebRules.ModeName) matchKey = "match_tarneeb";
        else if (selectedMode.modeName == ShelemRules.ModeName) matchKey = "match_shelem";
        else if (selectedMode.modeName == CoupRules.ModeName) matchKey = "match_coup";
        else if (selectedMode.modeName == UpsideRules.ModeName) matchKey = "match_upside";
        else if (selectedMode.modeName == TreasureRules.ModeName) matchKey = "match_treasure";
        else if (selectedMode.modeName == ThunderRules.ModeName) matchKey = "match_thunder";
        else if (selectedMode.modeName == LiarsGame.ModeName) matchKey = "match_liars";

        AnalyticsManager.Track("matchmaking_started", new { mode = SearchMode });
        TraceSearch("request", matchKey);
        TetraServer.Match.Make(matchKey, inputFlexData,
            (matchResult) =>
            {
                if (this == null || generation != searchGeneration) return;
                if (matchResult.Status == Status.Success)
                {
                    timerStarted = false;
                    StartCoroutine(WaitForGameSession(generation));
                }
                else
                {
                    ReportSearchFailure(matchKey, matchResult);
                    AnalyticsManager.Track("matchmaking_failed", new { mode = SearchMode, stage = "server", schema_v = 2, wait = SearchWait, wait_ms = SearchWaitMs });
                    ResetMatchmaking();
                }
                CurrencyManager.Refresh();
            },
            (lobby) => { if (this != null && generation == searchGeneration) HandleActiveLobby(lobby); });
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void TraceSearch(string stage, string queue)
    {
#if UNITY_EDITOR
        if (stage == "request")
        {
            StopResponseTrace();
            traceFailure = false;
            foreach (var server in Resources.FindObjectsOfTypeAll<TetraServer>())
                if (server.gameObject.name == "TETRA" && server.gameConnection != null)
                {
                    traceConnection = server.gameConnection;
                    traceConnection.OnRecievedString += TraceMatchResponse;
                    break;
                }
        }
#endif
        Debug.Log($"[Matchmaking] {stage} queue={queue} elapsed={SearchWaitMs}ms members={currentLobby?.Members?.Count ?? 0}");
    }

#if UNITY_EDITOR
    private Tetra.Core.GameConnection traceConnection;
    private bool traceFailure;

    private void StopResponseTrace()
    {
        if (traceConnection != null) traceConnection.OnRecievedString -= TraceMatchResponse;
        traceConnection = null;
    }

    // The SDK invokes Match.Make's callback synchronously before this listener on the same packet.
    private void TraceMatchResponse(string message)
    {
        if (!traceFailure) return;
        traceFailure = false;
        try
        {
            var envelope = JObject.Parse(message)["data"] as JObject;
            var result = envelope?["result"] as JObject;
            // Record the schema only. Never dump player records, request IDs or the full packet.
            string Shape(JObject obj)
            {
                if (obj == null) return "missing";
                if (obj.Count == 0) return "empty";
                var fields = new List<string>();
                foreach (var field in obj.Properties())
                {
                    if (fields.Count == 12) break;
                    string name = System.Text.RegularExpressions.Regex.IsMatch(field.Name, @"^[A-Za-z_]{1,32}$")
                        ? field.Name : "?";
                    fields.Add(name + ":" + field.Value.Type);
                }
                return string.Join(",", fields);
            }
            string Field(JObject obj, string key)
            {
                var token = obj?.GetValue(key, StringComparison.OrdinalIgnoreCase);
                if (token is not JValue) return "-";
                var value = token.ToString();
                return System.Text.RegularExpressions.Regex.IsMatch(value, @"^[a-zA-Z0-9_ .-]{1,80}$") ? value : "[omitted]";
            }
            var data = result?.GetValue("Data", StringComparison.OrdinalIgnoreCase) as JObject;
            Debug.LogError($"[Matchmaking] envelope={Shape(envelope)} result={Shape(result)} data={Shape(data)} " +
                $"status={Field(result, "Status")} error={Field(result, "Error")} " +
                $"reason={Field(result, "Reason")} message={Field(result, "Message")} code={Field(result, "Code")} " +
                $"dataStatus={Field(data, "Status")} dataError={Field(data, "Error")} dataMessage={Field(data, "Message")}");
        }
        catch (Newtonsoft.Json.JsonException) { Debug.LogWarning("[Matchmaking] Unrecognized response."); }
    }
#endif

    private void ReportSearchFailure(string queue, TetraServer.MatchResult result)
    {
        string message = $"[Matchmaking] Match.Make failed queue={queue} status={result.Status} " +
            $"elapsed={SearchWaitMs}ms lobby={currentLobby != null} members={currentLobby?.Members?.Count ?? 0}";
#if UNITY_EDITOR
        traceFailure = traceConnection != null;
#endif
        Debug.LogError(message);
    }

    // ==========================================
    // متدهای مشترک لابی (لابی آپدیت شود، هم UI عادی و هم UI دوستانه آپدیت می‌شود)
    // ==========================================
    private void HandleActiveLobby(TetraServer.Lobby lobby)
    {
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
            currentLobby.OnReceivedMessage -= OnLobbyMessageReceived;
            currentLobby.OnSwitch -= OnLobbySwitched;
        }

        currentLobby = lobby;
        TraceSearch("lobby", SearchMode);
        currentLobby.OnEnterMember += OnPlayerJoined;
        currentLobby.OnExitMember += OnPlayerLeft;
        currentLobby.OnReceivedMessage += OnLobbyMessageReceived;
        currentLobby.OnSwitch += OnLobbySwitched;

        if (!IsFriendlyMatch) UpdateUISlots(currentLobby.Members.Count);
        onLobbyUpdatedCallback?.Invoke(currentLobby); // آپدیت صفحه دوستانه
    }

    private void OnLobbyMessageReceived(TetraServer.Lobby.Member member, string message)
    {
        if (!IsFriendlyMatch || currentLobby == null || string.IsNullOrEmpty(message)) return;
        if (UsesTeamLobby && message == "FRIENDLY_REFRESH")
            onLobbyUpdatedCallback?.Invoke(currentLobby);
        else if (!UsesTeamLobby && currentLobby.Members.Count > 0 && member == currentLobby.Members[0] &&
                 message.StartsWith("SYNC_HANDS_", StringComparison.Ordinal) &&
                 int.TryParse(message.Substring("SYNC_HANDS_".Length), out int count) &&
                 (count == 1 || count == 3 || count == 5 || count == 7))
            FriendlyMatchUIManager.Instance?.ApplyLegacyHands(count);
    }

    private void OnLobbySwitched()
    {
        if (currentLobby != null) onLobbyUpdatedCallback?.Invoke(currentLobby);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member)
    {
        if (!IsFriendlyMatch) UpdateUISlots(currentLobby.Members.Count);
        onLobbyUpdatedCallback?.Invoke(currentLobby);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        if (!IsFriendlyMatch) UpdateUISlots(currentLobby.Members.Count);
        onLobbyUpdatedCallback?.Invoke(currentLobby);
    }

    // آپدیت گرافیک میزهای عادی
    private void UpdateUISlots(int playerCount)
    {
        List<TetraServer.Lobby.Member> members = currentLobby?.Members;

        for (int i = 0; i < 4; i++)
        {
            bool slotFilled = i < playerCount;

            if (slotFilled && members != null && i < members.Count)
            {
                var member = members[i];
                var info = member.AccountInfo;

                if (playerNameTexts != null && i < playerNameTexts.Length && playerNameTexts[i] != null)
                {
                    playerNameTexts[i].text = info?.Nickname ?? "???";
                    playerNameTexts[i].gameObject.SetActive(true);
                }

                // --- ترمز گرفتن رولت و نمایش عکس حریف ---
                if (playerAvatarRoulettes != null && i < playerAvatarRoulettes.Length && playerAvatarRoulettes[i] != null)
                {
                    Sprite finalSprite = GetAvatarSprite(info?.Avatar);
                    playerAvatarRoulettes[i].StopAtAvatar(finalSprite);
                }
            }
            else
            {
                if (playerNameTexts != null && i < playerNameTexts.Length && playerNameTexts[i] != null)
                {
                    // اگر در حال سرچ هستیم، متن جستجو نشان بده
                    playerNameTexts[i].text = isMatching ? "در حال جستجو..." : "";
                    playerNameTexts[i].gameObject.SetActive(true);
                }

                // --- تصمیم‌گیری برای چرخش یا ریست شدن ---
                if (playerAvatarRoulettes != null && i < playerAvatarRoulettes.Length && playerAvatarRoulettes[i] != null)
                {
                    if (isMatching)
                    {
                        // اگر دکمه پلی زده شده و اسلات خالیه، بچرخ!
                        playerAvatarRoulettes[i].StartSpinning();
                    }
                    else
                    {
                        // اگر در لابی نیستیم، عکس پیش‌فرض رو نشون بده
                        playerAvatarRoulettes[i].ResetSlot(defaultAvatarSprite);
                    }
                }
            }
        }
    }

    private Sprite GetAvatarSprite(FlexData avatarData)
    {
        if (avatarData == null || avatarDatabase == null) return defaultAvatarSprite;
        string avatarKey = avatarData["Appearance"]["Selected"].asString;
        if (string.IsNullOrEmpty(avatarKey)) avatarKey = "Avatar01";
        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        return sprite != null ? sprite : defaultAvatarSprite;
    }

    private IEnumerator WaitForGameSession(int generation)
    {
        TraceSearch("success", SearchMode);
        float timeout = 20f;

        while (!TetraServer.HasGameSession && timeout > 0)
        {
            if (generation != searchGeneration) yield break;
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (generation != searchGeneration) yield break;
        if (!TetraServer.HasGameSession)
        {
            Debug.LogError("[Matchmaking] Session creation timed out!");
            FailMatchmaking("timeout");
            yield break;
        }

        AnalyticsManager.Track("matchmaking_ready", new { mode = SearchMode, schema_v = 2, wait = SearchWait, wait_ms = SearchWaitMs });
        CleanupLobby();
        isMatching = false;
        StopMatchmakingLoopSound();
        UMI.MobileInput.HideSceneInputs(gameObject.scene);
        PlayerEngagementAnalytics.Loading("GameScene - Copy");
        InGameReconnect.LoadMatchScene();
    }

    private string SearchMode => IsFriendlyMatch ? "Friendly" : selectedMode?.modeName;

    private void FailMatchmaking(string stage)
    {
        AnalyticsManager.Track("matchmaking_failed", new { mode = SearchMode, stage, schema_v = 2, wait = SearchWait, wait_ms = SearchWaitMs });
        bool friendly = IsFriendlyMatch;
        CancelSearch();
        if (friendly) FriendlyMatchUIManager.Instance?.OnMatchFailed();
    }

    public void CancelMatchmaking()
    {
        if (isMatching) AnalyticsManager.Track("matchmaking_cancelled", new { mode = SearchMode, schema_v = 2, wait = SearchWait, wait_ms = SearchWaitMs });
        CancelSearch();
    }

    private void CancelSearch()
    {
        if (isMatching && TetraServer.IsConnected)
        {
            TetraServer.Match.Cancel((result) =>
            {
                GameLog.Log("[Matchmaking] Match cancelled");
                CurrencyManager.Refresh();
            });
        }

        ResetMatchmaking();
    }

    private void ResetMatchmaking()
    {
        searchGeneration++;
        StopMatchmakingLoopSound();
        isMatching = false;
        IsFriendlyMatch = false;
        timerStarted = false;
        matchTimer = 0f;

        if (playerAvatarRoulettes != null)
        {
            for (int i = 0; i < playerAvatarRoulettes.Length; i++)
            {
                if (playerAvatarRoulettes[i] != null)
                    playerAvatarRoulettes[i].ResetSlot(defaultAvatarSprite);
            }
        }

        if (matchmakingPanel != null)
        {
            try
            {
                // فقط اگر پنل مچ‌میکینگ عادی واقعاً باز بود انیمیشن رو پخش کن
                if (matchmakingPanel.activeInHierarchy)
                {
                    AutoPanelAnimator animator = matchmakingPanel.GetComponent<AutoPanelAnimator>();
                    if (animator != null) animator.ClosePanel();
                    else matchmakingPanel.SetActive(false);
                }
                else
                {
                    matchmakingPanel.SetActive(false);
                }
            }
            catch (System.Exception)
            {
                // اگر انیماتور ارور داد، فقط پنل رو خاموش کن و اجازه بده کد ادامه پیدا کنه
                matchmakingPanel.SetActive(false);
            }
        }

        CleanupLobby();
        CurrencyManager.Refresh();
    }

    private void CleanupLobby()
    {
#if UNITY_EDITOR
        StopResponseTrace();
#endif
        onLobbyUpdatedCallback = null;
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
            currentLobby.OnReceivedMessage -= OnLobbyMessageReceived;
            currentLobby.OnSwitch -= OnLobbySwitched;
            currentLobby = null;
        }
    }

    public void SendLobbyMessage(string message)
    {
        if (currentLobby != null)
        {
            currentLobby.SendMessage(message);

            GameLog.Log($"[Matchmaking] Lobby message sent: {message}");
        }
        else
        {
            GameLog.LogWarning("[Matchmaking] Cannot send message: No active lobby found!");
        }
    }

    private void OnDestroy()
    {
        StopMatchmakingLoopSound();
        CleanupLobby();
    }

    private void StartMatchmakingLoopSound()
    {
        UIAudioManager.Instance?.PlayLoopingSound(MatchmakingLoopSoundName);
    }

    private void StopMatchmakingLoopSound()
    {
        UIAudioManager.Instance?.StopLoopingSound(MatchmakingLoopSoundName);
    }
}
