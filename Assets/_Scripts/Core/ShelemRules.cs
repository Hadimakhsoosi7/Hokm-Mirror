using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Shelem rules. All table-rule choices live in these constants: each player gets
    /// 12 cards and 4 stay in the middle, bids run from 100 to 165 in steps of 5, the bid
    /// winner takes the middle cards, sets 4 cards aside, names trump and leads.
    /// Aces and tens are worth 10, fives are worth 5 and every trick is worth 5;
    /// the set-aside cards count as one more trick for the bidder, so a round totals 165.
    /// </summary>
    public sealed class ShelemRules : StandardTrickRules
    {
        public const string ModeName = "Shelem";
        // Only a fallback: the real target is handsPerRound of the Shelem row in TablesData.
        public const int MatchTargetScore = 1165;
        public const int MinimumBidValue = 100;
        public const int MaximumBidValue = 165;
        public const int BidStepValue = 5;
        public const int KittyCardCount = 4;
        public const int PointsPerTrick = 5;
        public const int TricksPerRound = 12;

        private static readonly DealStep[] RemainingSteps =
        {
            new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4),
            new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4),
            new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4)
        };

        public override int InitialDealCount => 0;
        public override IReadOnlyList<DealStep> RemainingDealSteps => RemainingSteps;
        public override bool SupportsReDeal => false;
        public override int KittySize => KittyCardCount;

        public override IAuction CreateAuction(int dealerIndex, int playerCount)
        {
            return new ShelemAuction(dealerIndex, playerCount);
        }

        public static int GetCardPoints(Card card)
        {
            if (card.Rank == Rank.Ace || card.Rank == Rank.Ten) return 10;
            if (card.Rank == Rank.Five) return 5;
            return 0;
        }

        public override int GetTrickPoints(TrickManager trick, int trickNumber)
        {
            int points = PointsPerTrick;
            foreach (TrickManager.PlayedCard played in trick.PlayedCards)
            {
                points += GetCardPoints(played.Card);
            }

            return points;
        }

        public override int GetDiscardPoints(IReadOnlyList<Card> discards)
        {
            int points = PointsPerTrick;
            foreach (Card card in discards)
            {
                points += GetCardPoints(card);
            }

            return points;
        }

        public override bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam)
        {
            if (team0Tricks + team1Tricks < TricksPerRound)
            {
                winningTeam = -1;
                return false;
            }

            // ScoreRound decides the real winner from the bid.
            winningTeam = team0Tricks > team1Tricks ? 0 : 1;
            return true;
        }

        public override RoundScore ScoreRound(RoundContext context)
        {
            int bidderTeam = context.HakemTeam;
            int bidderPoints = bidderTeam == 0 ? context.Team0Points : context.Team1Points;
            int otherPoints = bidderTeam == 0 ? context.Team1Points : context.Team0Points;
            bool bidMade = bidderPoints >= context.WinningBid;

            int bidderDelta = bidMade ? bidderPoints : -context.WinningBid;
            int winningTeam = bidMade ? bidderTeam : 1 - bidderTeam;

            return bidderTeam == 0
                ? new RoundScore(winningTeam, bidderDelta, otherPoints)
                : new RoundScore(winningTeam, otherPoints, bidderDelta);
        }

        public override bool TryGetMatchWinner(int team0Score, int team1Score, int winsNeeded, out int winningTeam)
        {
            winningTeam = -1;

            if (team0Score < winsNeeded && team1Score < winsNeeded) return false;

            // Both teams can pass the target in one round; a tie plays another round.
            if (team0Score == team1Score) return false;

            winningTeam = team0Score > team1Score ? 0 : 1;
            return true;
        }

        public override int GetNextHakem(int dealerIndex, int hakemTeam, int winningTeam, int playerCount)
        {
            return (dealerIndex + 1) % playerCount;
        }

        // A match score is far above the GoldenPath values, like Tarneeb.
        public override int GetRewardPoints(int teamScore) => teamScore > 0 ? 1 : 0;
    }

    public sealed class ShelemAuction : IAuction
    {
        private readonly bool[] hasPassed;
        private int activeBidders;
        private int highestBid;
        private int highestBidder = -1;

        public int CurrentBidder { get; private set; }
        public bool IsComplete { get; private set; }

        public int FirstBid => ShelemRules.MinimumBidValue;
        public int BidStep => ShelemRules.BidStepValue;
        public int MinimumBid => highestBidder < 0 ? FirstBid : highestBid + BidStep;
        public int MaximumBid => ShelemRules.MaximumBidValue;
        public bool CanPass => highestBidder >= 0 || activeBidders > 1;
        public int WinnerIndex => IsComplete ? highestBidder : -1;
        public int WinningBid => IsComplete ? highestBid : 0;

        public ShelemAuction(int dealerIndex, int playerCount)
        {
            hasPassed = new bool[playerCount];
            activeBidders = playerCount;
            CurrentBidder = (dealerIndex + 1) % playerCount;
        }

        public bool IsLegalBid(int bid)
        {
            if (IsComplete) return false;
            if (bid == Auction.PassBid) return CanPass;

            return bid >= MinimumBid && bid <= MaximumBid && (bid - FirstBid) % BidStep == 0;
        }

        public bool TryApply(int playerIndex, int bid)
        {
            if (playerIndex != CurrentBidder || !IsLegalBid(bid)) return false;

            if (bid == Auction.PassBid)
            {
                hasPassed[playerIndex] = true;
                activeBidders--;
            }
            else
            {
                highestBid = bid;
                highestBidder = playerIndex;
            }

            IsComplete = highestBid == MaximumBid ||
                         (activeBidders == 1 && highestBidder >= 0 && !hasPassed[highestBidder]);

            if (!IsComplete) AdvanceToNextBidder();
            return true;
        }

        private void AdvanceToNextBidder()
        {
            int next = CurrentBidder;
            do
            {
                next = (next + 1) % hasPassed.Length;
            }
            while (hasPassed[next]);

            CurrentBidder = next;
        }
    }
}
