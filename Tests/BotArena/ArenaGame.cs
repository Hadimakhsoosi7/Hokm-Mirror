using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

/// <summary>A bot in one seat. Each seat has its own random stream, so a seat plays the same way in a repeated game.</summary>
internal sealed class ArenaSeat
{
    public IBotPolicy Policy;
    public BotDifficulty Difficulty;
    public Random Random;
}

internal readonly struct ArenaGameResult
{
    /// <summary>The winning team, or -1 when the round limit ended the match.</summary>
    public readonly int WinnerTeam;
    public readonly int Rounds;

    public ArenaGameResult(int winnerTeam, int rounds)
    {
        WinnerTeam = winnerTeam;
        Rounds = rounds;
    }
}

/// <summary>
/// One full match without Unity or the network. The flow mirrors HokmGameSession
/// (IE_StartRound, IE_DealAndStartBidding, Net_PlaceBid, IE_BeginKittyExchange, Net_DiscardKitty,
/// IE_DealAndStartPlay, IE_EndRound); RoundSimulator plays the tricks.
/// Re-deal is left out because it is a human request; bots never ask for it.
/// An illegal bot action throws, so a passing run also proves that every action was legal.
/// </summary>
internal sealed class ArenaGame
{
    private const int PlayerCount = 4;
    private const int MaxRounds = 2000;

    private readonly IGameRules rules;
    private readonly ArenaSeat[] seats;
    private readonly int winsNeeded;
    private readonly int baseSeed;
    private readonly Player[] players = new Player[PlayerCount];
    private static readonly List<Card> NoPlayedCards = new List<Card>();
    private static readonly List<TrickManager.PlayedCard> NoHistory = new List<TrickManager.PlayedCard>();

    private int hakemIndex;
    private Suit trumpSuit;
    private RoundSimulator simulator;
    private List<Card> hakemDiscards;
    private int team0Score;
    private int team1Score;
    private int winningBidOfRound;

    public ArenaGame(IGameRules rules, ArenaSeat[] seats, int winsNeeded, int baseSeed, int firstHakem)
    {
        this.rules = rules;
        this.seats = seats;
        this.winsNeeded = winsNeeded;
        this.baseSeed = baseSeed;
        hakemIndex = firstHakem;

        for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
    }

    public ArenaGameResult Play()
    {
        int roundSeed = baseSeed;

        for (int round = 1; round <= MaxRounds; round++)
        {
            RoundScore score = PlayRound(roundSeed);
            team0Score += score.Team0Delta;
            team1Score += score.Team1Delta;

            if (rules.TryGetMatchWinner(team0Score, team1Score, winsNeeded, out int matchWinner))
            {
                return new ArenaGameResult(matchWinner, round);
            }

            // Same formula as GenerateDeterministicSeed.
            roundSeed = (int)((baseSeed + round * 789101L) % 1000000);
        }

        return new ArenaGameResult(-1, MaxRounds);
    }

    private RoundScore PlayRound(int roundSeed)
    {
        rules.BeginRound(roundSeed);
        simulator = null;
        hakemDiscards = null;
        winningBidOfRound = 0;
        foreach (Player player in players) player.ClearHand();

        Deck deck = rules.CreateDeck(roundSeed);
        int roundDealer = hakemIndex;
        int winningBid = 0;
        int discardedPoints = 0;

        IAuction auction = rules.CreateAuction(hakemIndex, PlayerCount);

        if (auction != null)
        {
            DealRemaining(deck);
            winningBid = RunAuction(auction);
            winningBidOfRound = winningBid;

            if (rules.KittySize > 0)
            {
                discardedPoints = RunKitty(deck);
            }

            ChooseTrump();
        }
        else
        {
            players[hakemIndex].AddCards(deck.Deal(rules.InitialDealCount));
            players[hakemIndex].SortHand();
            ChooseTrump();
            DealRemaining(deck);
        }

        return PlayTricks(roundSeed, roundDealer, winningBid, discardedPoints);
    }

    private void DealRemaining(Deck deck)
    {
        foreach (DealStep step in rules.RemainingDealSteps)
        {
            players[(hakemIndex + step.SeatOffsetFromHakem) % PlayerCount].AddCards(deck.Deal(step.CardCount));
        }

        foreach (Player player in players) player.SortHand();
    }

    private int RunAuction(IAuction auction)
    {
        while (!auction.IsComplete)
        {
            int bidder = auction.CurrentBidder;
            int bid = seats[bidder].Policy.ChooseBid(CreateContext(bidder, null), auction);

            if (!auction.TryApply(bidder, bid))
            {
                throw new InvalidOperationException("Illegal bid " + bid + " by seat " + bidder);
            }
        }

        hakemIndex = auction.WinnerIndex;
        return auction.WinningBid;
    }

    private int RunKitty(Deck deck)
    {
        Player hakem = players[hakemIndex];
        hakem.AddCards(deck.Deal(rules.KittySize));
        hakem.SortHand();

        List<Card> discards = seats[hakemIndex].Policy.ChooseDiscards(CreateContext(hakemIndex, null), rules.KittySize);

        if (discards == null ||
            discards.Count != rules.KittySize ||
            discards.Distinct().Count() != discards.Count ||
            discards.Any(card => !hakem.HasCard(card)))
        {
            throw new InvalidOperationException("Illegal discards by seat " + hakemIndex);
        }

        // ChooseDiscards may hold references into the hand, so copy before removing.
        hakemDiscards = discards.ToList();
        foreach (Card card in hakemDiscards) hakem.PlayCard(card);

        hakem.SortHand();
        return rules.GetDiscardPoints(discards);
    }

    private void ChooseTrump()
    {
        int suit = seats[hakemIndex].Policy.ChooseTrump(CreateContext(hakemIndex, null));

        if (suit < (int)Suit.Clubs || suit > (int)Suit.Spades)
        {
            throw new InvalidOperationException("Illegal trump " + suit + " by seat " + hakemIndex);
        }

        trumpSuit = (Suit)suit;
    }

    private RoundScore PlayTricks(int roundSeed, int roundDealer, int winningBid, int discardedPoints)
    {
        winningBidOfRound = winningBid;
        simulator = new RoundSimulator(rules, players, hakemIndex, trumpSuit, winningBid, discardedPoints, roundSeed);

        while (!simulator.IsRoundOver)
        {
            int turn = simulator.CurrentTurn;
            trumpSuit = simulator.TrumpSuit;
            simulator.PlayCard(seats[turn].Policy.ChooseCard(CreateContext(turn, simulator.GetPlayableCards())));
        }

        trumpSuit = simulator.TrumpSuit;

        if (rules is ShelemRules && simulator.GetFinalPointsTotal() != ShelemRules.MaximumBidValue)
        {
            throw new InvalidOperationException("A Shelem round must total 165, got " + simulator.GetFinalPointsTotal());
        }

        RoundScore score = simulator.GetRoundScore();
        hakemIndex = rules.GetNextHakem(roundDealer, players[hakemIndex].TeamIndex, score.WinningTeam, PlayerCount);
        return score;
    }

    private BotContext CreateContext(int seat, List<Card> playable)
    {
        Random random = seats[seat].Random;

        return new BotContext
        {
            Difficulty = seats[seat].Difficulty,
            BotIndex = seat,
            HakemIndex = hakemIndex,
            TrumpSuit = trumpSuit,
            Hand = players[seat].Hand,
            Playable = playable,
            Trick = simulator?.CurrentTrick,
            PlayedCards = simulator != null ? simulator.PlayedCards : NoPlayedCards,
            PlayHistory = simulator != null ? simulator.PlayHistory : NoHistory,
            OwnDiscards = seat == hakemIndex ? hakemDiscards : null,
            RoundTrump = simulator?.RoundTrump ?? trumpSuit,
            TrickNumber = simulator?.TrickNumber ?? 0,
            WinningBid = winningBidOfRound,
            Team0Tricks = simulator?.Team0Tricks ?? 0,
            Team1Tricks = simulator?.Team1Tricks ?? 0,
            Team0RoundPoints = simulator?.Team0Points ?? 0,
            Team1RoundPoints = simulator?.Team1Points ?? 0,
            Team0MatchScore = team0Score,
            Team1MatchScore = team1Score,
            WinsNeeded = winsNeeded,
            RandomRange = random.Next
        };
    }
}
