using Hokm;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using UnityEngine;

public partial class HokmGameSession : GameSessionBase, ITimerCallback
{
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
    private int[] consecutiveTimeouts = new int[PLAYER_COUNT];
    private const int PLAYER_COUNT = 4;
    private const int TRICKS_TO_WIN = 7;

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

        if (isBot != null)
        {
            isBot[playerIndex] = isSuspended;
        }

        if (isSuspended)
        {
            Debug.Log($"<color=orange>[Network] Player {playerIndex} suspended. Bot taking over.</color>");

            if (currentPhase == GamePhase.Playing && currentTurnIndex == playerIndex)
                TryBotAction();
            else if (currentPhase == GamePhase.ChoosingTrump && hakemIndex == playerIndex)
                TryBotAction();
        }
        else
        {
            Debug.Log($"<color=green>[Network] Player {playerIndex} resumed. Bot disabled.</color>");
        }
    }

    private void ForcePlayerGiveUp(int pIdx)
    {
        if (hasGivenUp != null) hasGivenUp[pIdx] = true;
        if (isBot != null) isBot[pIdx] = true;

        Debug.Log($"<color=red>[Network] Player {pIdx} missed 3 turns in a row. Treated as Give Up. Bot taking over.</color>");

        // اگر بازیکنی که ۳ بار خطا کرده خودِ ما (کلاینت فعلی) هستیم:
        if (pIdx == MyPlayerIndex)
        {
            Debug.Log("<color=red>Kicking myself out due to 3 consecutive timeouts!</color>");

            // ۱. قطع اتصال از روم تترا
            Giveup();

            // ۲. بازگشت به منوی اصلی 
            // (نام دقیق سین منوی اصلی خودت را اینجا بنویس، مثلاً "MainMenu")
            UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
        }
    }
}
