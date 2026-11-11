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

    [SerializeField] public int maxMissedTurnsBeforeAfk = 3;
    private int localMissedTurnsCount = 0;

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
    private int redealCountInCurrentHand = 0;

    // ══ Game Mode ══
    // Chosen from the session's ModeName in RestoreMatchRulesFromSession.
    private IGameRules gameRules = new HokmRules();
    private IBotPolicy botPolicy = new HokmBotPolicy();

    // ══ Events ══
    public event System.Action<GamePhase> OnPhaseChanged;
    public event System.Action OnCardsDealt;
    public event System.Action<int> OnTurnChanged;
    public event System.Action<int, Card, int> OnCardPlayed;
    public event System.Action<int, int, int> OnTrickWon;
    public event System.Action<int> OnRoundOver;
    public event System.Action<int, List<Card>> OnHakemMustChooseTrump;
    public event System.Action<Suit> OnTrumpChosen;

    /// <summary>The trick winner's index and the new trump, when a trick changes trump.</summary>
    public event System.Action<int, Suit> OnTrumpCoup;
    private bool pendingTrumpCoup;

    /// <summary>The cards a rule has just boosted, such as flame cards.</summary>
    public event System.Action<List<Card>> OnBonusCardsGranted;
    private List<Card> pendingBonusCards;

    public bool IsBonusCard(Card card) => gameRules.IsBonusCard(card);
    public bool HidesCardsUntilTrump => gameRules.HidesCardsUntilTrump;
    public IGameRules Rules => gameRules;
    public bool IsCardPlayed(Card card) => playedCardsThisRound.Contains(card);
    public event System.Action<int, int, int> OnRoundScored;
    public event System.Action<int> OnMatchOver;
    public event System.Action OnCatchupCompletedEvent;
    public event System.Action<int, List<Card>, bool> OnPlayableCardsUpdated;
    public event System.Action<bool> OnLocalPlayerAfkStateChanged;
    public event System.Action<int, int, string> OnThrowableReceived;
    public event System.Action<Card> OnLocalCardPlayPredicted;
    public event System.Action<Card> OnLocalCardPredictionRollback;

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

    // ══ Bot Memory ══
    private List<Card> playedCardsThisRound = new List<Card>();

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
        InvokeGameEventSafely(OnPhaseChanged, nameof(OnPhaseChanged), phase);
    }

    // UI/presentation subscribers must never be able to interrupt the
    // deterministic game-state transition currently being processed.
    private void InvokeGameEventSafely(System.Action handlers, string eventName)
    {
        if (handlers == null) return;

        foreach (System.Action handler in handlers.GetInvocationList())
        {
            try
            {
                handler();
            }
            catch (System.Exception exception)
            {
                LogGameEventException(eventName, handler, exception);
            }
        }
    }

    private void InvokeGameEventSafely<T>(System.Action<T> handlers, string eventName, T arg)
    {
        if (handlers == null) return;

        foreach (System.Action<T> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(arg);
            }
            catch (System.Exception exception)
            {
                LogGameEventException(eventName, handler, exception);
            }
        }
    }

    private void InvokeGameEventSafely<T1, T2>(
        System.Action<T1, T2> handlers,
        string eventName,
        T1 arg1,
        T2 arg2)
    {
        if (handlers == null) return;

        foreach (System.Action<T1, T2> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(arg1, arg2);
            }
            catch (System.Exception exception)
            {
                LogGameEventException(eventName, handler, exception);
            }
        }
    }

    private void InvokeGameEventSafely<T1, T2, T3>(
        System.Action<T1, T2, T3> handlers,
        string eventName,
        T1 arg1,
        T2 arg2,
        T3 arg3)
    {
        if (handlers == null) return;

        foreach (System.Action<T1, T2, T3> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(arg1, arg2, arg3);
            }
            catch (System.Exception exception)
            {
                LogGameEventException(eventName, handler, exception);
            }
        }
    }

    private void LogGameEventException(
        string eventName,
        System.Delegate handler,
        System.Exception exception)
    {
        string declaringType = handler.Method.DeclaringType != null
            ? handler.Method.DeclaringType.FullName
            : "UnknownType";

        Debug.LogError(
            $"[HOKM-001][GameEvent:{eventName}] " +
            $"Subscriber {declaringType}.{handler.Method.Name} failed. " +
            $"Core state was preserved. Phase={currentPhase}, " +
            $"Turn={currentTurnIndex}, Trick={trickNumber}.");
        Debug.LogException(exception);
    }

    private void RunPresentationSafely(System.Action presentationAction, string context)
    {
        if (presentationAction == null) return;

        try
        {
            presentationAction();
        }
        catch (System.Exception exception)
        {
            Debug.LogError(
                $"[HOKM-001][Presentation:{context}] Presentation failed. " +
                $"Core state was preserved. Phase={currentPhase}, " +
                $"Turn={currentTurnIndex}, Trick={trickNumber}.");
            Debug.LogException(exception);
        }
    }

    // ══ Chat Events ══
    public event System.Action<int, int> OnQuickChatReceived; 

    // ══ Player Requests ══
    public void RequestSendQuickChat(int messageId)
    {
        if (IsLiarsGhost(MyPlayerIndex)) return;
        NetCall("Net_SendQuickChat", MyPlayerIndex, messageId);
    }

    // ══ Net Receivers ══
    public void Net_SendQuickChat(int senderIndex, int messageId)
    {
        if (IsLiarsGhost(senderIndex)) return;
        InvokeGameEventSafely(OnQuickChatReceived, nameof(OnQuickChatReceived), senderIndex, messageId);
    }

    public void SendSuspendState(bool isSuspended)
    {
        if (!hasSessionStarted || MyPlayerIndex == -1) return;
        if (IsTutorial) return;

        NetCall("Net_PlayerSuspended", MyPlayerIndex, isSuspended);
    }

    public void Net_PlayerSuspended(int playerIndex, bool isSuspended)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;
        if (hasGivenUp != null && hasGivenUp[playerIndex]) return;

        if (isSuspended)
            EnableHardBotTakeover(playerIndex);
        else
            DisableBotTakeover(playerIndex);

        if (!isSuspended)
        {
            ResetConsecutiveMissedTurnsForPlayer(playerIndex);
        }

        if (playerIndex == MyPlayerIndex)
        {
            InvokeGameEventSafely(
                OnLocalPlayerAfkStateChanged,
                nameof(OnLocalPlayerAfkStateChanged),
                isSuspended);
        }

        if (isSuspended)
        {
            GameLog.Log($"<color=orange>[Network] Player {playerIndex} suspended. Bot taking over.</color>");

            if (enableAfkKick)
            {
                if (suspendTimers[playerIndex] != null) StopCoroutine(suspendTimers[playerIndex]);
                suspendTimers[playerIndex] = StartCoroutine(IE_GiveUpTimer(playerIndex));
            }

        }
        else
        {
            GameLog.Log($"<color=green>[Network] Player {playerIndex} resumed. Bot disabled.</color>");

            if (suspendTimers[playerIndex] != null)
            {
                StopCoroutine(suspendTimers[playerIndex]);
                suspendTimers[playerIndex] = null;
            }
        }

        // Suspension/resume can change which connected human is responsible for
        // driving the current bot. Re-elect even when playerIndex is not the turn owner.
        TryBotAction();
    }

    private IEnumerator IE_GiveUpTimer(int afkPlayerIndex)
    {
        yield return new WaitForSeconds(afkKickTimeout);

        // A finished match already granted its result; never add a second one.
        if (currentPhase == GamePhase.MatchOver) yield break;

        if (MyPlayerIndex == afkPlayerIndex)
        {
            GameLog.Log($"[Timer] My own AFK time ({afkKickTimeout}s) ran out! Kicking myself.");

            NetCall("Net_ForceGiveUp", afkPlayerIndex);

            Net_ForceGiveUp(afkPlayerIndex);
        }
        else if (AmIProxyForPlayer(afkPlayerIndex))
        {
            GameLog.Log($"[Timer] Player {afkPlayerIndex} has been suspended for {afkKickTimeout}s. Forcing Give Up!");
            NetCall("Net_ForceGiveUp", afkPlayerIndex);
        }
    }

    private void StopAllSuspendTimers()
    {
        for (int i = 0; i < suspendTimers.Length; i++)
        {
            if (suspendTimers[i] == null) continue;

            StopCoroutine(suspendTimers[i]);
            suspendTimers[i] = null;
        }
    }

    public void Net_ForceGiveUp(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (hasGivenUp != null) hasGivenUp[playerIndex] = true;
        EnableHardBotTakeover(playerIndex);

        // Shared state above stays identical on every client. Only the local
        // exit below is skipped when a late packet arrives after the match ended.
        if (playerIndex == MyPlayerIndex && currentPhase != GamePhase.MatchOver)
        {
            bool isFriendlyMatch = MatchmakingManager.IsFriendlyMatch ||
                PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty) == "Friendly";

            if (!isFriendlyMatch && MatchmakingManager.CurrentMode != null)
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

        ResetConsecutiveMissedTurnsForPlayer(MyPlayerIndex);
        SendSuspendState(false);
    }

    // ══ Voice Chat Network Sync ══
    public void RequestExtendVoiceChatGlobal()
    {
        NetCall("Net_ExtendVoiceChat");
    }

    public void Net_ExtendVoiceChat()
    {
        if (MatchVoiceController.Instance != null)
        {
            MatchVoiceController.Instance.ApplyGlobalExtension();
        }
    }

    public void RequestThrowItem(int targetPlayerIndex, string itemId)
    {
        if (!hasSessionStarted || MyPlayerIndex == -1) return;
        if (IsLiarsGhost(MyPlayerIndex)) return;

        NetCall("Net_ThrowItem", MyPlayerIndex, targetPlayerIndex, itemId);
    }

    public void Net_ThrowItem(int senderIndex, int targetIndex, string itemId)
    {
        if (IsLiarsGhost(senderIndex)) return;
        InvokeGameEventSafely(
            OnThrowableReceived,
            nameof(OnThrowableReceived),
            senderIndex,
            targetIndex,
            itemId);
    }
}
