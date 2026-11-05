using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Tarneeb rules. All table-rule choices live in these constants:
    /// bids run from 7 to 13, a passing player leaves the auction, the dealer must
    /// bid when everyone else passed, and the bid winner names trump and leads.
    /// </summary>
    public sealed class TarneebRules : StandardTrickRules
    {
        public const string ModeName = "Tarneeb";
        public const int MatchTargetScore = 31;
        public const int MinimumBidValue = 7;
        public const int MaximumBidValue = 13;
        public const int BidStepValue = 1;

        private const int TricksPerRound = 13;

        private static readonly DealStep[] RemainingSteps =
        {
            new DealStep(1, 5), new DealStep(2, 5), new DealStep(3, 5), new DealStep(0, 5),
            new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4),
            new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4)
        };

        public override int InitialDealCount => 0;
        public override IReadOnlyList<DealStep> RemainingDealSteps => RemainingSteps;
        public override bool SupportsReDeal => false;

        public override IAuction CreateAuction(int dealerIndex, int playerCount)
        {
            return new TarneebAuction(dealerIndex, playerCount);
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
            int bidderTricks = bidderTeam == 0 ? context.Team0Tricks : context.Team1Tricks;
            int otherTricks = bidderTeam == 0 ? context.Team1Tricks : context.Team0Tricks;
            bool bidMade = bidderTricks >= context.WinningBid;

            int bidderDelta = bidMade ? bidderTricks : -context.WinningBid;
            int winningTeam = bidMade ? bidderTeam : 1 - bidderTeam;

            return bidderTeam == 0
                ? new RoundScore(winningTeam, bidderDelta, otherTricks)
                : new RoundScore(winningTeam, otherTricks, bidderDelta);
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

        // A full match is about 31 points, so its score cannot be a GoldenPath value.
        public override int GetRewardPoints(int teamScore) => teamScore > 0 ? 1 : 0;
    }

    public sealed class TarneebAuction : IAuction
    {
        private readonly bool[] hasPassed;
        private int activeBidders;
        private int highestBid;
        private int highestBidder = -1;

        public int CurrentBidder { get; private set; }
        public bool IsComplete { get; private set; }

        public int FirstBid => TarneebRules.MinimumBidValue;
        public int BidStep => TarneebRules.BidStepValue;
        public int MinimumBid => highestBidder < 0 ? FirstBid : highestBid + BidStep;
        public int MaximumBid => TarneebRules.MaximumBidValue;
        public bool CanPass => highestBidder >= 0 || activeBidders > 1;
        public int WinnerIndex => IsComplete ? highestBidder : -1;
        public int WinningBid => IsComplete ? highestBid : 0;

        public TarneebAuction(int dealerIndex, int playerCount)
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

    public static class GameModes
    {
        public static IGameRules CreateRules(string modeName)
        {
            return modeName == TarneebRules.ModeName
                ? (IGameRules)new TarneebRules()
                : new HokmRules();
        }

        public static IBotPolicy CreateBotPolicy(string modeName)
        {
            return modeName == TarneebRules.ModeName
                ? (IBotPolicy)new TarneebBotPolicy()
                : new HokmBotPolicy();
        }
    }
}
