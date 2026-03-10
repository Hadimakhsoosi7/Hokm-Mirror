using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Hokm;

public class HokmGameSession : GameSessionBase
{
    // ════════════ State ════════════

    private GamePhase currentPhase = GamePhase.WaitingForPlayers;
    private Player[] players;
    private Deck deck;
    private TrickManager currentTrick;
    private Suit trumpSuit;
    private int hakemIndex;
    private int currentTurnIndex;
    private int trickNumber;
    private int team0Tricks;
    private int team1Tricks;
    private int roundSeed;
    private int _myPlayerIndex = -1;

    // ── Match scores (Phase 1) ──
    private int team0MatchScore;
    private int team1MatchScore;
    private int lastRoundWinnerTeam = -1;

    private const int PLAYER_COUNT = 4;
    private const int TRICKS_TO_WIN = 7;

    // ════════════ Events ════════════

    public event System.Action<GamePhase> OnPhaseChanged;
    public event System.Action OnCardsDealt;
    public event System.Action<int> OnTurnChanged;
    public event System.Action<int, Card> OnCardPlayed;
    public event System.Action<int, int, int> OnTrickWon;
    public event System.Action<int> OnRoundOver;
    public event System.Action<int, List<Card>> OnHakemMustChooseTrump;
    public event System.Action<Suit> OnTrumpChosen;
    // ── Phase 1 events ──
    public event System.Action<int, int, int> OnRoundScored;        // winnerTeam, roundPoints, totalScore
    public event System.Action<int> OnMatchOver;                     // winnerTeam

    // ════════════ Properties ════════════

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
            if (OwnerPlayer == null) return 0;
            for (int i = 0; i < Members.Count; i++)
            {
                if (Members[i].PlayerId == OwnerPlayer.PlayerId)
                {
                    _myPlayerIndex = i;
                    return i;
                }
            }
            Debug.LogWarning("[HokmSession] OwnerPlayer not found in Members!");
            return 0;
        }
    }

    // ════════════ Lifecycle ════════════

    public override void NetStart()
    {
        Debug.Log("<color=cyan>[HokmSession] NetStart — Game is starting!</color>");

        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = (i < Members.Count) ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        team0MatchScore = 0;
        team1MatchScore = 0;

        roundSeed = RandomRange(0, 999999);
        hakemIndex = RandomRange(0, PLAYER_COUNT) % PLAYER_COUNT;

        Debug.Log($"<color=cyan>[HokmSession] Seed: {roundSeed}, Hakem: P{hakemIndex}</color>");
        IECall(IE_StartRound());
    }

    // ════════════ Game Sequence ════════════

    private IEnumerator IE_StartRound()
    {
        team0Tricks = 0;
        team1Tricks = 0;
        trickNumber = 0;

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].ClearHand();

        deck = new Deck(roundSeed);
        SetPhase(GamePhase.DealingFirstFive);

        yield return IEWait(0.5f);

        List<Card> firstFive = deck.Deal(5);
        players[hakemIndex].AddCards(firstFive);
        players[hakemIndex].SortHand();

        Debug.Log($"<color=yellow>[HokmSession] Hakem (P{hakemIndex}) got 5 cards</color>");

        SetPhase(GamePhase.ChoosingTrump);
        OnHakemMustChooseTrump?.Invoke(hakemIndex, new List<Card>(firstFive));
        yield break;
    }

    private IEnumerator IE_DealAndStartPlay()
    {
        SetPhase(GamePhase.DealingRemaining);
        yield return IEWait(0.3f);

        for (int i = 1; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(5));
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(4));
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(4));
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            players[i].SortHand();
            Debug.Log($"<color=white>{players[i].DebugHand()} (Count: {players[i].Hand.Count})</color>");

            if (players[i].Hand.Count != 13)
                Debug.LogError($"[HokmSession] CARD COUNT ERROR! P{i} has {players[i].Hand.Count} cards!");
        }

        OnCardsDealt?.Invoke();

        SetPhase(GamePhase.Playing);
        currentTurnIndex = hakemIndex;
        currentTrick = new TrickManager(trumpSuit);
        OnTurnChanged?.Invoke(currentTurnIndex);

        Debug.Log($"<color=cyan>[HokmSession] Playing! First turn: P{currentTurnIndex}</color>");
        yield break;
    }

    // ════════════ Player Actions ════════════

    public void RequestChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    public void RequestPlayCard(int cardId)
    {
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;
        if (currentTrick == null) return;

        Card card = Card.FromId(cardId);
        if (card == null) return;
        if (!players[MyPlayerIndex].HasCard(card)) return;

        List<Card> playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
        if (!playable.Contains(card)) return;

        NetCall("Net_PlayCard", MyPlayerIndex, cardId);
    }

    // ════════════ NetCall Receivers ════════════

    public void Net_ChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump)
        {
            Debug.LogWarning("[HokmSession] Net_ChooseTrump called in wrong phase!");
            return;
        }

        trumpSuit = (Suit)suitIndex;
        Debug.Log($"<color=green>[HokmSession] Trump chosen: {trumpSuit}</color>");
        OnTrumpChosen?.Invoke(trumpSuit);
        IECall(IE_DealAndStartPlay());
    }

    public void Net_PlayCard(int playerIndex, int cardId)
    {
        if (currentPhase != GamePhase.Playing) return;
        if (playerIndex != currentTurnIndex) return;

        Card card = Card.FromId(cardId);
        Player player = players[playerIndex];

        if (!player.HasCard(card))
        {
            Debug.LogError($"[HokmSession] DESYNC! P{playerIndex} doesn't have {card}!");
            return;
        }

        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);

        Debug.Log($"<color=white>[HokmSession] P{playerIndex} played {card.ToEmojiString()}</color>");
        OnCardPlayed?.Invoke(playerIndex, card);

        if (currentTrick.IsComplete)
        {
            IECall(IE_CompleteTrick());
        }
        else
        {
            currentTurnIndex = (currentTurnIndex + 1) % PLAYER_COUNT;
            OnTurnChanged?.Invoke(currentTurnIndex);
        }
    }

    private IEnumerator IE_CompleteTrick()
    {
        int winnerIndex = currentTrick.DetermineWinner();
        int winnerTeam = players[winnerIndex].TeamIndex;

        if (winnerTeam == 0) team0Tricks++;
        else team1Tricks++;
        trickNumber++;

        Debug.Log($"<color=green>[HokmSession] Trick {trickNumber} → P{winnerIndex} (Team {winnerTeam}) | {team0Tricks}-{team1Tricks}</color>");
        OnTrickWon?.Invoke(winnerIndex, team0Tricks, team1Tricks);

        yield return IEWait(1.5f);

        if (team0Tricks >= TRICKS_TO_WIN)
        {
            IECall(IE_EndRound(0));
            yield break;
        }
        if (team1Tricks >= TRICKS_TO_WIN)
        {
            IECall(IE_EndRound(1));
            yield break;
        }

        currentTrick = new TrickManager(trumpSuit);
        currentTurnIndex = winnerIndex;
        OnTurnChanged?.Invoke(currentTurnIndex);
        yield break;
    }

    private IEnumerator IE_EndRound(int winningTeam)
    {
        // Score calculation: kout = loser got 0 tricks
        int loserTricks = (winningTeam == 0) ? team1Tricks : team0Tricks;
        int points = (loserTricks == 0) ? HokmMatchConfig.I.KoutBonusPoints : 1;

        if (winningTeam == 0) team0MatchScore += points;
        else team1MatchScore += points;

        lastRoundWinnerTeam = winningTeam;

        Debug.Log($"<color=magenta>[HokmSession] ROUND OVER! Team {winningTeam} wins (+{points}) | Match: {team0MatchScore}-{team1MatchScore}</color>");

        SetPhase(GamePhase.RoundOver);
        OnRoundOver?.Invoke(winningTeam);
        OnRoundScored?.Invoke(winningTeam, points, winningTeam == 0 ? team0MatchScore : team1MatchScore);

        yield return IEWait(HokmMatchConfig.I.RoundEndDelay);

        // Check if match is over
        if (team0MatchScore >= HokmMatchConfig.I.TargetScore)
        {
            SetPhase(GamePhase.MatchOver);
            OnMatchOver?.Invoke(0);
            FinishGame();
            yield break;
        }
        if (team1MatchScore >= HokmMatchConfig.I.TargetScore)
        {
            SetPhase(GamePhase.MatchOver);
            OnMatchOver?.Invoke(1);
            FinishGame();
            yield break;
        }

        // Auto-start next round
        UpdateHakemForNextRound();
        roundSeed = RandomRange(0, 999999);
        IECall(IE_StartRound());
        yield break;
    }

    /// <summary>Legacy UI hook — rounds auto-start now, kept as no-op to avoid breaking UI.</summary>
    public void RequestNextRound()
    {
        Debug.Log("[HokmSession] RequestNextRound called — rounds are auto-managed.");
    }

    // ════════════ Next Round ════════════

    /// <summary>Hakem rule: if hakem's team lost, hakem passes to next player. If won, hakem stays.</summary>
    private void UpdateHakemForNextRound()
    {
        int hakemTeam = players[hakemIndex].TeamIndex;
        if (lastRoundWinnerTeam != hakemTeam)
            hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;
        // If hakem's team won, hakemIndex stays the same
    }

    // ════════════ Helpers ════════════

    private void SetPhase(GamePhase phase)
    {
        currentPhase = phase;
        Debug.Log($"<color=yellow>[HokmSession] Phase → {phase}</color>");
        OnPhaseChanged?.Invoke(phase);
    }

    public List<Card> GetPlayableCardsForPlayer(int playerIndex)
    {
        if (currentPhase != GamePhase.Playing) return new List<Card>();
        if (players == null || playerIndex < 0 || playerIndex >= players.Length) return new List<Card>();
        if (playerIndex != currentTurnIndex) return new List<Card>();
        return players[playerIndex].GetPlayableCards(currentTrick?.LeadSuit);
    }
}
