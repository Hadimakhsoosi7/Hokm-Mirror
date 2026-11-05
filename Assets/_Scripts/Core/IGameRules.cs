using System.Collections.Generic;

namespace Hokm
{
    /// <summary>One batch of cards dealt to the seat at this offset from the Hakem.</summary>
    public readonly struct DealStep
    {
        public readonly int SeatOffsetFromHakem;
        public readonly int CardCount;

        public DealStep(int seatOffsetFromHakem, int cardCount)
        {
            SeatOffsetFromHakem = seatOffsetFromHakem;
            CardCount = cardCount;
        }
    }

    public readonly struct RoundContext
    {
        public readonly int TrickWinningTeam;
        public readonly int Team0Tricks;
        public readonly int Team1Tricks;
        public readonly int HakemTeam;
        public readonly int WinningBid;
        public readonly int Team0Points;
        public readonly int Team1Points;

        public RoundContext(
            int trickWinningTeam,
            int team0Tricks,
            int team1Tricks,
            int hakemTeam,
            int winningBid,
            int team0Points = 0,
            int team1Points = 0)
        {
            Team0Points = team0Points;
            Team1Points = team1Points;
            TrickWinningTeam = trickWinningTeam;
            Team0Tricks = team0Tricks;
            Team1Tricks = team1Tricks;
            HakemTeam = hakemTeam;
            WinningBid = winningBid;
        }
    }

    public readonly struct RoundScore
    {
        public readonly int WinningTeam;
        public readonly int Team0Delta;
        public readonly int Team1Delta;

        public RoundScore(int winningTeam, int team0Delta, int team1Delta)
        {
            WinningTeam = winningTeam;
            Team0Delta = team0Delta;
            Team1Delta = team1Delta;
        }
    }

    public static class Auction
    {
        /// <summary>Network value of a pass in every mode, so real bids must be above it.</summary>
        public const int PassBid = 0;
    }

    /// <summary>Auction state of a mode that chooses its Hakem by bidding.</summary>
    public interface IAuction
    {
        int CurrentBidder { get; }

        /// <summary>The lowest bid of this mode. It never changes during the auction.</summary>
        int FirstBid { get; }

        /// <summary>The gap between two consecutive bids of this mode.</summary>
        int BidStep { get; }

        /// <summary>The lowest bid that is legal now.</summary>
        int MinimumBid { get; }
        int MaximumBid { get; }
        bool CanPass { get; }
        bool IsComplete { get; }
        int WinnerIndex { get; }
        int WinningBid { get; }

        /// <summary>Whether the current bidder may make this bid, or pass when bid is Auction.PassBid.</summary>
        bool IsLegalBid(int bid);

        /// <summary>Applies a bid, or a pass when bid is Auction.PassBid; false when it is not legal.</summary>
        bool TryApply(int playerIndex, int bid);
    }

    /// <summary>
    /// Everything that differs between card game modes. Implementations must stay
    /// deterministic, because every client of a table must get the same result.
    /// </summary>
    public interface IGameRules
    {
        /// <summary>An independent copy with the same per-round state, so a simulation cannot change the live rules.</summary>
        IGameRules Clone();

        int InitialDealCount { get; }
        IReadOnlyList<DealStep> RemainingDealSteps { get; }
        bool SupportsReDeal { get; }

        Deck CreateDeck(int seed);

        /// <summary>Returns null for a mode without bidding.</summary>
        IAuction CreateAuction(int dealerIndex, int playerCount);

        /// <summary>Cards the bid winner takes from the middle and sets aside; 0 when the mode has none.</summary>
        int KittySize { get; }

        /// <summary>Points the winner of this completed trick earns; 0 when the mode counts only tricks.</summary>
        /// <param name="trickNumber">The 1-based number of this trick in the round.</param>
        int GetTrickPoints(TrickManager trick, int trickNumber);

        /// <summary>Points the bid winner's team earns from the set-aside cards.</summary>
        int GetDiscardPoints(IReadOnlyList<Card> discards);

        /// <summary>Seconds for each card play; 0 uses the normal turn timer.</summary>
        float PlayCardSeconds { get; }

        /// <summary>Whether the Hakem chooses trump without seeing the first cards.</summary>
        bool HidesCardsUntilTrump { get; }

        /// <summary>Resets per-round rule state. Called at the start of every round on every client, with the same seed.</summary>
        void BeginRound(int seed);

        /// <summary>The round-end check the session uses. By default it only looks at tricks.</summary>
        bool TryGetRoundWinnerByPoints(
            int team0Tricks,
            int team1Tricks,
            int team0Points,
            int team1Points,
            int hakemTeam,
            out int winningTeam);

        /// <summary>Marks and returns any cards this trick's result boosts. The seed must be the same on every client.</summary>
        List<Card> GrantBonusCards(Player[] players, int team0Tricks, int team1Tricks, int seed);

        bool IsBonusCard(Card card);

        /// <summary>Hash of per-round rule state for the desync log; 0 when the mode has none.</summary>
        int GetRoundStateHash();

        /// <summary>Whether this completed trick changes trump for the rest of the round.</summary>
        bool TryGetTrumpAfterTrick(TrickManager completedTrick, out Suit newTrump);

        List<Card> GetPlayableCards(Player player, TrickManager trick);

        /// <summary>The same cards as GetPlayableCards, written into a list the caller reuses.</summary>
        void GetPlayableCards(Player player, TrickManager trick, List<Card> result);
        bool Beats(Card challenger, Card current, Suit? leadSuit, Suit trumpSuit);

        /// <summary>Call before the card is added to the trick.</summary>
        bool IsOverCut(Card card, TrickManager trick);

        bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam);
        RoundScore ScoreRound(RoundContext context);
        bool TryGetMatchWinner(int team0Score, int team1Score, int winsNeeded, out int winningTeam);

        /// <param name="dealerIndex">The Hakem at the start of the round.</param>
        int GetNextHakem(int dealerIndex, int hakemTeam, int winningTeam, int playerCount);

        int GetFallbackTrump(IReadOnlyList<Card> hand);

        /// <summary>Converts a final team score to the MyPoints value of the reward request.</summary>
        int GetRewardPoints(int teamScore);
    }
}
