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

    private const int PLAYER_COUNT = 4;
    private const int TRICKS_TO_WIN = 7;

    // ════════════ Events ════════════

    public event System.Action<GamePhase> OnPhaseChanged;
    public event System.Action OnCardsDealt;
    public event System.Action<int> OnTurnChanged;
    public event System.Action<int, Card> OnCardPlayed;
    public event System.Action<int, int, int> OnTrickWon;          // winnerIndex, t0Score, t1Score
    public event System.Action<int> OnRoundOver;                    // winningTeam
    public event System.Action<int, List<Card>> OnHakemMustChooseTrump; // hakemIndex, first5Cards
    public event System.Action<Suit> OnTrumpChosen;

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

    /// <summary>Resolves local player index by matching OwnerPlayer against Members list. Cached after first lookup.</summary>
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

    /// <summary>Called by Tetra once all players are connected and session is ready.</summary>
    public override void NetStart()
    {
        Debug.Log("<color=cyan>[HokmSession] NetStart — Game is starting!</color>");

        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = (i < Members.Count) ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        // Deterministic seed ensures identical deck on all clients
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

        // Hakem receives 5 cards first to choose trump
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

        // Phased dealing (5-4-4) following standard Hokm distribution

        // Phase 1: 5 cards to each non-Hakem player
        for (int i = 1; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(5));
        }

        // Phase 2: 4 cards to all players
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(4));
        }

        // Phase 3: 4 cards to all players
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            int idx = (hakemIndex + i) % PLAYER_COUNT;
            players[idx].AddCards(deck.Deal(4));
        }

        // Sort hands and verify card counts
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            players[i].SortHand();
            Debug.Log($"<color=white>{players[i].DebugHand()} (Count: {players[i].Hand.Count})</color>");

            if (players[i].Hand.Count != 13)
                Debug.LogError($"[HokmSession] CARD COUNT ERROR! P{i} has {players[i].Hand.Count} cards!");
        }

        OnCardsDealt?.Invoke();

        // Hakem always leads the first trick
        SetPhase(GamePhase.Playing);
        currentTurnIndex = hakemIndex;
        currentTrick = new TrickManager(trumpSuit);
        OnTurnChanged?.Invoke(currentTurnIndex);

        Debug.Log($"<color=cyan>[HokmSession] Playing! First turn: P{currentTurnIndex}</color>");
        yield break;
    }

    // ════════════ Player Actions (Client → Server) ════════════

    /// <summary>Client-side request: only Hakem can call this during ChoosingTrump phase.</summary>
    public void RequestChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    /// <summary>Client-side request: validates ownership, turn, and playability before sending to server.</summary>
    public void RequestPlayCard(int cardId)
    {
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;
        if (currentTrick == null) return;

        Card card = Card.FromId(cardId);
        if (card == null) return;
        if (!players[MyPlayerIndex].HasCard(card)) return;

        // Enforce follow-suit rule on client side as well
        List<Card> playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
        if (!playable.Contains(card)) return;

        NetCall("Net_PlayCard", MyPlayerIndex, cardId);
    }

    // ════════════ NetCall Receivers (Executed on all clients) ════════════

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

        // Brief pause so players can see the completed trick
        yield return IEWait(1.5f);

        // Check win condition — pass winner directly to avoid temp field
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

        // Next trick — winner leads
        currentTrick = new TrickManager(trumpSuit);
        currentTurnIndex = winnerIndex;
        OnTurnChanged?.Invoke(currentTurnIndex);
        yield break;
    }

    private IEnumerator IE_EndRound(int winningTeam)
    {
        SetPhase(GamePhase.RoundOver);
        Debug.Log($"<color=magenta>[HokmSession] ROUND OVER! Team {winningTeam} wins! ({team0Tricks}-{team1Tricks})</color>");
        OnRoundOver?.Invoke(winningTeam);
        yield break;
    }

    // ════════════ Next Round ════════════

    public void RequestNextRound()
    {
        NetCall("Net_NextRound");
    }

    /// <summary>Rotates Hakem and starts a fresh round with a new seed.</summary>
    public void Net_NextRound()
    {
        roundSeed = RandomRange(0, 999999);
        hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;
        IECall(IE_StartRound());
    }

    // ════════════ Helpers ════════════

    private void SetPhase(GamePhase phase)
    {
        currentPhase = phase;
        Debug.Log($"<color=yellow>[HokmSession] Phase → {phase}</color>");
        OnPhaseChanged?.Invoke(phase);
    }

    /// <summary>Returns cards the player is allowed to play this trick. Empty if not their turn.</summary>
    public List<Card> GetPlayableCardsForPlayer(int playerIndex)
    {
        if (currentPhase != GamePhase.Playing) return new List<Card>();
        if (players == null || playerIndex < 0 || playerIndex >= players.Length) return new List<Card>();
        if (playerIndex != currentTurnIndex) return new List<Card>();
        return players[playerIndex].GetPlayableCards(currentTrick?.LeadSuit);
    }
}
