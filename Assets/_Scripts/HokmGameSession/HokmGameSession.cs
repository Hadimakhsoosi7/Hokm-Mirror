using Hokm;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using UnityEngine;

public partial class HokmGameSession : GameSessionBase, ITimerCallback
{
    [Header("=== AFK & Kick Settings ===")]
    [SerializeField] public bool enableAfkKick = true;
    [SerializeField] public float afkKickTimeout = 60f;

    // ══ State ══
    private Coroutine activeBotCoroutine;
    public bool IsCatchingUp { get; private set; } = false;
    private int netUpdatesInCurrentFrame;
    private int currentFrameCount;
    private int netUpdatesThisFrame = 0;
    private GamePhase currentPhase = GamePhase.WaitingForPlayers;
    private Player[] players;
    private Deck deck;
    private TrickManager currentTrick;
    private Suit trumpSuit;
    private int hakemIndex, currentTurnIndex, trickNumber;
    private int team0Tricks, team1Tricks;
    private int roundSeed;
    private int _myPlayerIndex = -1;
    private int team0MatchScore, team1MatchScore;
    private int lastRoundWinnerTeam = -1;
    private bool[] hasGivenUp;
    private Coroutine[] suspendTimers = new Coroutine[PLAYER_COUNT];
    private const int PLAYER_COUNT = 4;
    private const int TRICKS_TO_WIN = 7;
    private int redealCountInCurrentHand = 0;

    // ══ Events ══
    public event System.Action<GamePhase> OnPhaseChanged;
    public event System.Action OnCardsDealt;
    public event System.Action<int> OnTurnChanged;
    public event System.Action<int, Card, int> OnCardPlayed;
    public event System.Action<int, int, int> OnTrickWon;
    public event System.Action<int> OnRoundOver;
    public event System.Action<int, List<Card>> OnHakemMustChooseTrump;
    public event System.Action<Suit> OnTrumpChosen;
    public event System.Action<int, int, int> OnRoundScored;
    public event System.Action<int> OnMatchOver;
    public event System.Action OnCatchupCompletedEvent;
    public event System.Action<int, List<Card>, bool> OnPlayableCardsUpdated;
    public event System.Action<bool> OnLocalPlayerAfkStateChanged;

    // ══ NEW: Deal Events ══
    public event System.Action OnDealClearAll;
    public event System.Action<int, List<Card>, bool> OnDealBatch;
    public event System.Action OnDealAllDone;

    // ══ Properties ══
    public GamePhase CurrentPhase => currentPhase;
    public int HakemIndex => hakemIndex;
    public int CurrentTurnIndex => currentTurnIndex;
    public int TrickNumber => trickNumber;
    public int Team0Tricks => team0Tricks;
    public int Team1Tricks => team1Tricks;
    public Suit TrumpSuit => trumpSuit;
    public Player[] Players => players;
    public TrickManager CurrentTrick => currentTrick;
    public int Team0MatchScore => team0MatchScore;
    public int Team1MatchScore => team1MatchScore;
    public int RedealCount => redealCountInCurrentHand;

    public int MyPlayerIndex
    {
        get
        {
            if (_myPlayerIndex >= 0) return _myPlayerIndex;
            if (OwnerPlayer == null) return -1;
            if (Members == null || Members.Count == 0) return -1;

            for (int i = 0; i < Members.Count; i++)
            {
                if (Members[i].PlayerId == OwnerPlayer.PlayerId)
                {
                    _myPlayerIndex = i;
                    return _myPlayerIndex;
                }
            }
            return -1;
        }
    }

    private void SetPhase(GamePhase phase)
    {
        currentPhase = phase;
        OnPhaseChanged?.Invoke(phase);
    }

    // ══ Chat Events ══
    public event System.Action<int, int> OnQuickChatReceived; 

    // ══ Player Requests ══
    public void RequestSendQuickChat(int messageId)
    {
        NetCall("Net_SendQuickChat", MyPlayerIndex, messageId);
    }

    // ══ Net Receivers ══
    public void Net_SendQuickChat(int senderIndex, int messageId)
    {
        OnQuickChatReceived?.Invoke(senderIndex, messageId);
    }

    public void SendSuspendState(bool isSuspended)
    {
        if (!hasSessionStarted || MyPlayerIndex == -1) return;

        NetCall("Net_PlayerSuspended", MyPlayerIndex, isSuspended);
    }

    public void Net_PlayerSuspended(int playerIndex, bool isSuspended)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;
        if (hasGivenUp != null && hasGivenUp[playerIndex]) return;

        if (isBot != null) isBot[playerIndex] = isSuspended;

        if (playerIndex == MyPlayerIndex)
        {
            OnLocalPlayerAfkStateChanged?.Invoke(isSuspended);
        }

        if (isSuspended)
        {
            Debug.Log($"<color=orange>[Network] Player {playerIndex} suspended. Bot taking over.</color>");

            if (enableAfkKick)
            {
                if (suspendTimers[playerIndex] != null) StopCoroutine(suspendTimers[playerIndex]);
                suspendTimers[playerIndex] = StartCoroutine(IE_GiveUpTimer(playerIndex));
            }

            if (currentPhase == GamePhase.Playing && currentTurnIndex == playerIndex)
                TryBotAction();
            else if (currentPhase == GamePhase.ChoosingTrump && hakemIndex == playerIndex)
                TryBotAction();
        }
        else
        {
            Debug.Log($"<color=green>[Network] Player {playerIndex} resumed. Bot disabled.</color>");

            if (suspendTimers[playerIndex] != null)
            {
                StopCoroutine(suspendTimers[playerIndex]);
                suspendTimers[playerIndex] = null;
            }
        }
    }

    private IEnumerator IE_GiveUpTimer(int afkPlayerIndex)
    {
        yield return new WaitForSeconds(afkKickTimeout);

        if (MyPlayerIndex == afkPlayerIndex)
        {
            Debug.Log($"[Timer] My own AFK time ({afkKickTimeout}s) ran out! Kicking myself.");

            NetCall("Net_ForceGiveUp", afkPlayerIndex);

            Net_ForceGiveUp(afkPlayerIndex);
        }
        else if (AmIProxyForPlayer(afkPlayerIndex))
        {
            Debug.Log($"[Timer] Player {afkPlayerIndex} has been suspended for {afkKickTimeout}s. Forcing Give Up!");
            NetCall("Net_ForceGiveUp", afkPlayerIndex);
        }
    }

    public void Net_ForceGiveUp(int playerIndex)
    {
        if (hasGivenUp != null) hasGivenUp[playerIndex] = true;
        if (isBot != null) isBot[playerIndex] = true;

        if (playerIndex == MyPlayerIndex)
        {
            if (MatchmakingManager.CurrentMode != null)
            {
                int myPoints = 0; 

                RequestMatchReward(MatchmakingManager.CurrentMode, false, myPoints);

            }

            Giveup();

            UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
        }
    }

    public void RequestReturnFromAfk()
    {
        if (!hasSessionStarted || MyPlayerIndex == -1) return;

        SendSuspendState(false);
    }

    private IEnumerator IE_BotGoodbyeChatSequence()
    {
        // ۱. صبر می‌کنیم تا بازیکن واقعی کاملاً به چت روم متصل شود
        while (ChatRoomManager.Instance == null || !ChatRoomManager.Instance.IsConnected)
        {
            yield return null;
        }

        // یک مکس کوتاه قبل از شروع پیام‌ها تا صفحه لود شود
        yield return new WaitForSeconds(0.5f);

        string[] randomGoodbyes = new string[]
        {
            "بازی خیلی خوبی بود، خسته نباشید!",
            "خداحافظ همگی!",
            "دمتون گرم، خدانگهدار",
            "عجب دستی بود، خداحافظ",
            "GG WP"
        };

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (IsBot(i))
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(1.0f, 3.0f));

                string botName = players[i].DisplayName;
                string botAccountId = $"bot_{i}"; 

                // انتخاب یک پیام رندوم
                string msg = randomGoodbyes[UnityEngine.Random.Range(0, randomGoodbyes.Length)];

                ChatRoomManager.Instance.InjectBotFakeMessage(botAccountId, botName, msg);
            }
        }
    }
}
