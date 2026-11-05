using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Fast Hokm played on round points. The ten-card rule removes 2, 3 and 4, so every player
    /// holds 10 cards and the round target is 6. The speed rule gives 6 seconds per card and
    /// adds 1 point to any trick holding a 10. Both rules can be switched off.
    /// </summary>
    public sealed class ThunderRules : HokmRules
    {
        public const string ModeName = "Thunder";
        public const int DefaultMatchWinsNeeded = 3;
        public const int TenCardLowestRank = 5;
        public const int TenCardRoundTarget = 6;
        public const int FullDeckRoundTarget = 7;
        public const int TenCardTricks = 10;
        public const int FullDeckTricks = 13;
        public const int TenBonusPoints = 1;
        public const float SpeedPlayCardSeconds = 6f;

        private static readonly DealStep[] TenCardSteps =
        {
            new DealStep(1, 5), new DealStep(2, 5), new DealStep(3, 5), new DealStep(0, 5),
            new DealStep(1, 5), new DealStep(2, 5), new DealStep(3, 5)
        };

        private readonly bool tenCard;
        private readonly bool speedRumble;

        public ThunderRules(bool tenCard = true, bool speedRumble = true)
        {
            this.tenCard = tenCard;
            this.speedRumble = speedRumble;
        }

        public bool HasTenBonus => speedRumble;
        public int RoundTarget => tenCard ? TenCardRoundTarget : FullDeckRoundTarget;

        public override bool SupportsReDeal => false;
        public override float PlayCardSeconds => speedRumble ? SpeedPlayCardSeconds : 0f;
        public override IReadOnlyList<DealStep> RemainingDealSteps => tenCard ? TenCardSteps : base.RemainingDealSteps;

        public override Deck CreateDeck(int seed)
        {
            return tenCard ? new Deck(seed, TenCardLowestRank) : new Deck(seed);
        }

        public override int GetTrickPoints(TrickManager trick, int trickNumber)
        {
            int points = 1;

            if (speedRumble)
            {
                foreach (TrickManager.PlayedCard played in trick.PlayedCards)
                {
                    if (played.Card.Rank == Rank.Ten)
                    {
                        points += TenBonusPoints;
                        break;
                    }
                }
            }

            return points;
        }

        public override bool TryGetRoundWinnerByPoints(
            int team0Tricks,
            int team1Tricks,
            int team0Points,
            int team1Points,
            int hakemTeam,
            out int winningTeam)
        {
            return TryGetPointsRoundWinner(
                RoundTarget,
                tenCard ? TenCardTricks : FullDeckTricks,
                team0Tricks,
                team1Tricks,
                team0Points,
                team1Points,
                hakemTeam,
                out winningTeam);
        }

        // Non-zero so the session includes this mode's round points in the desync hash.
        public override int GetRoundStateHash() => 1;
    }
}
