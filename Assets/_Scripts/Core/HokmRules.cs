using System.Collections.Generic;

namespace Hokm
{
    public sealed class HokmRules : StandardTrickRules
    {
        private const int TricksToWin = 7;
        private const int KoutPoints = 2;
        private const int HakemKoutPoints = 3;

        private static readonly DealStep[] RemainingSteps =
        {
            new DealStep(1, 5), new DealStep(2, 5), new DealStep(3, 5),
            new DealStep(0, 4), new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4),
            new DealStep(0, 4), new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4)
        };

        public override int InitialDealCount => 5;
        public override IReadOnlyList<DealStep> RemainingDealSteps => RemainingSteps;
        public override bool SupportsReDeal => true;

        public override IAuction CreateAuction(int dealerIndex, int playerCount) => null;

        public override bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam)
        {
            if (team0Tricks >= TricksToWin)
            {
                winningTeam = 0;
                return true;
            }

            if (team1Tricks >= TricksToWin)
            {
                winningTeam = 1;
                return true;
            }

            winningTeam = -1;
            return false;
        }

        public override RoundScore ScoreRound(RoundContext context)
        {
            int winningTeam = context.TrickWinningTeam;
            int loserTricks = winningTeam == 0 ? context.Team1Tricks : context.Team0Tricks;
            int losingTeam = winningTeam == 0 ? 1 : 0;

            int points = 1;
            if (loserTricks == 0)
            {
                points = losingTeam == context.HakemTeam ? HakemKoutPoints : KoutPoints;
            }

            return winningTeam == 0
                ? new RoundScore(0, points, 0)
                : new RoundScore(1, 0, points);
        }

        public override bool TryGetMatchWinner(int team0Score, int team1Score, int winsNeeded, out int winningTeam)
        {
            if (team0Score >= winsNeeded)
            {
                winningTeam = 0;
                return true;
            }

            if (team1Score >= winsNeeded)
            {
                winningTeam = 1;
                return true;
            }

            winningTeam = -1;
            return false;
        }

        public override int GetNextHakem(int dealerIndex, int hakemTeam, int winningTeam, int playerCount)
        {
            return winningTeam == hakemTeam ? dealerIndex : (dealerIndex + 1) % playerCount;
        }

        public override int GetRewardPoints(int teamScore) => teamScore;
    }
}
