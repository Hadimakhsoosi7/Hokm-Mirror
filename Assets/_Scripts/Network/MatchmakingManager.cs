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

    public void StartFriendlyMatchNetwork(string roomCode, int handsCount, bool isHost, Action<TetraServer.Lobby> uiCallback)
    {
        if (!TetraServer.IsConnected || isMatching) return;

        isMatching = true;
        IsFriendlyMatch = true;
        AnalyticsManager.Track("matchmaking_started", new { mode = "Friendly", host = isHost });
        onLobbyUpdatedCallback = uiCallback;

        HokmMatchConfig.I.ApplyRules("Friendly", handsCount, true);

        FlexData inputFlexData = new FlexData();
        inputFlexData["ModeName"].asString = "Friendly";
        inputFlexData["RoomCode"].asString = roomCode;
        inputFlexData["HandsCount"].asInt = handsCount;
        inputFlexData["WinsNeeded"].asInt = handsCount;

        // استفاده از اسم میزی که در سرور برای بازی دوستانه ساختی
        TetraServer.Match.Make("FriendlyMatch", inputFlexData,
            (matchResult) =>
            {
                if (matchResult.Status == Status.Success)
                {
                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    Debug.LogError($"[Matchmaking] Friendly Match Failed! Status: {matchResult.Status}");
                    FailMatchmaking("server");
                }
            },
            (lobby) =>
            {
                HandleActiveLobby(lobby);
            });
    }

    // ==========================================
    // بخش قبلی: میزهای عادی و پولی شما
    // ==========================================
    public void StartMatchmaking(GameModeConfig selectedConfig)
    {
        if (!TetraServer.IsConnected || isMatching) return;

        selectedMode = selectedConfig;

        if (selectedMode.entryType == CurrencyType.Coin)
        {
            if (CurrencyManager.HasEnoughCoin(selectedMode.entryCost))
            {
                StartActualMatch();
            }
            else
            {
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(selectedMode.entryCost,
                    (requiredCash) => { CurrencyManager.ExchangeCashForCoin(requiredCash, StartActualMatch, (err) => Debug.LogError(err)); },
                    () => { if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked(); });
            }
        }
        else if (selectedMode.entryType == CurrencyType.Cash)
        {
            if (CurrencyManager.HasEnoughCash(selectedMode.entryCost)) StartActualMatch();
            else NotEnoughCurrencyManager.Instance.HandleCashShortage(selectedMode.entryCost, () => { if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked(); });
        }
    }

    private void StartActualMatch()
    {
        isMatching = true;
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
        TetraServer.Match.Make(matchKey, inputFlexData,
            (matchResult) =>
            {
                if (matchResult.Status == Status.Success)
                {
                    timerStarted = false;
                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    AnalyticsManager.Track("matchmaking_failed", new { mode = SearchMode, stage = "server" });
                    ResetMatchmaking();
                }
                CurrencyManager.Refresh();
            },
            (lobby) => { HandleActiveLobby(lobby); });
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
            currentLobby.OnReceivedMessage -= OnLobbyMessageReceived; // پاک کردن اشتراک قبلی پیام‌ها
        }

        currentLobby = lobby;
        currentLobby.OnEnterMember += OnPlayerJoined;
        currentLobby.OnExitMember += OnPlayerLeft;
        currentLobby.OnReceivedMessage += OnLobbyMessageReceived; // گوش دادن به پیام‌های جدید لابی

        UpdateUISlots(currentLobby.Members.Count);
        onLobbyUpdatedCallback?.Invoke(currentLobby); // آپدیت صفحه دوستانه
    }

    // 🟢 این متد جدید رو اضافه کن تا جابجایی هم برای هاست و هم مهمان انجام بشه
    public void ProcessLocalSwap(int swapType)
    {
        if (currentLobby == null) return;

        int targetSeatA = -1;
        int targetSeatB = -1;

        if (swapType == 1) { targetSeatA = 1; targetSeatB = 2; } // فلش راست
        else if (swapType == 2) { targetSeatA = 1; targetSeatB = 3; } // فلش چپ

        if (targetSeatA != -1 && targetSeatB != -1)
        {
            // پیدا کردن بازیکن صندلی A
            var playerA = currentLobby.Members.Find(m =>
                (m.InputFlexData != null ? m.InputFlexData["Seat"].asIntDef(currentLobby.Members.IndexOf(m)) : currentLobby.Members.IndexOf(m)) == targetSeatA);

            // پیدا کردن بازیکن صندلی B
            var playerB = currentLobby.Members.Find(m =>
                (m.InputFlexData != null ? m.InputFlexData["Seat"].asIntDef(currentLobby.Members.IndexOf(m)) : currentLobby.Members.IndexOf(m)) == targetSeatB);

            // اعمال جابجایی در دیتای محلی
            if (playerA != null)
            {
                if (playerA.InputFlexData == null) playerA.InputFlexData = new FlexData();
                playerA.InputFlexData["Seat"].asInt = targetSeatB;
            }

            if (playerB != null)
            {
                if (playerB.InputFlexData == null) playerB.InputFlexData = new FlexData();
                playerB.InputFlexData["Seat"].asInt = targetSeatA;
            }

            // دستور رفرش شدن گرافیک صندلی‌ها
            UpdateUISlots(currentLobby.Members.Count);
            onLobbyUpdatedCallback?.Invoke(currentLobby);
        }
    }

    // متد دریافت پیام آپدیت شد تا از متد بالا استفاده کنه
    private void OnLobbyMessageReceived(TetraServer.Lobby.Member member, string message)
    {
        if (currentLobby == null || member == null || string.IsNullOrEmpty(message)) return;

        bool isHostMessage = IsLobbyHost(member);

        if (message.StartsWith("SYNC_HANDS_"))
        {
            if (!isHostMessage) return;

            string handsText = message.Substring("SYNC_HANDS_".Length);
            if (!int.TryParse(handsText, out int hands) ||
                (hands != 1 && hands != 3 && hands != 5 && hands != 7))
            {
                GameLog.LogWarning($"[Matchmaking] Ignored invalid hands message: {message}");
                return;
            }

            HokmMatchConfig.I.ApplyRules("Friendly", hands, true);
            FindObjectOfType<FriendlyMatchUIManager>()?.SyncHandsUI(hands);
        }
        else if (message.StartsWith("SWAP_PLAYERS_"))
        {
            if (!isHostMessage) return;

            // این کد برای مهمان‌ها اجرا می‌شود که پیام را از شبکه دریافت می‌کنند
            string swapText = message.Substring("SWAP_PLAYERS_".Length);
            if (!int.TryParse(swapText, out int swapType) ||
                (swapType != 1 && swapType != 2))
            {
                GameLog.LogWarning($"[Matchmaking] Ignored invalid swap message: {message}");
                return;
            }

            ProcessLocalSwap(swapType);
        }
        else if (message == "REFRESH_SEATS")
        {
            if (!isHostMessage) return;

            UpdateUISlots(currentLobby.Members.Count);
            onLobbyUpdatedCallback?.Invoke(currentLobby);
        }
    }

    private bool IsLobbyHost(TetraServer.Lobby.Member member)
    {
        if (currentLobby?.Members == null || currentLobby.Members.Count == 0)
            return false;

        string senderAccountId = member.AccountInfo?.AccountId;
        string hostAccountId = currentLobby.Members[0]?.AccountInfo?.AccountId;

        return !string.IsNullOrEmpty(senderAccountId) &&
               string.Equals(senderAccountId, hostAccountId, StringComparison.Ordinal);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member)
    {
        UpdateUISlots(currentLobby.Members.Count);
        onLobbyUpdatedCallback?.Invoke(currentLobby);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        UpdateUISlots(currentLobby.Members.Count);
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

    private IEnumerator WaitForGameSession()
    {
        float timeout = 20f;

        while (!TetraServer.HasGameSession && timeout > 0)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (!TetraServer.HasGameSession)
        {
            Debug.LogError("[Matchmaking] Session creation timed out!");
            FailMatchmaking("timeout");
            yield break;
        }

        CleanupLobby();
        isMatching = false;
        StopMatchmakingLoopSound();
        SceneManager.LoadScene("GameScene - Copy");
    }

    private string SearchMode => IsFriendlyMatch ? "Friendly" : selectedMode?.modeName;

    private void FailMatchmaking(string stage)
    {
        AnalyticsManager.Track("matchmaking_failed", new { mode = SearchMode, stage });
        CancelSearch();
    }

    public void CancelMatchmaking()
    {
        if (isMatching) AnalyticsManager.Track("matchmaking_cancelled", new { mode = SearchMode });
        CancelSearch();
    }

    private void CancelSearch()
    {
        if (currentLobby != null)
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
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
            currentLobby.OnReceivedMessage -= OnLobbyMessageReceived; // متوقف کردن دریافت پیام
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
