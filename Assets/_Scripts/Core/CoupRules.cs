namespace Hokm
{
    /// <summary>
    /// Hokm where trump can change during a round. With the cut rule, a trick won by cutting
    /// makes the led suit the new trump. With the Jack rule, a winning Jack makes its own
    /// suit the new trump, and it takes priority when both rules apply to one trick.
    /// </summary>
    public sealed class CoupRules : HokmRules
    {
        public const string ModeName = "Coup";
        public const int MatchWinsNeeded = 3;

        private readonly bool coupOnCut;
        private readonly bool coupOnJack;

        public CoupRules(bool coupOnCut = true, bool coupOnJack = true)
        {
            this.coupOnCut = coupOnCut;
            this.coupOnJack = coupOnJack;
        }

        public override bool SupportsReDeal => false;

        public override bool TryGetTrumpAfterTrick(TrickManager completedTrick, out Suit newTrump)
        {
            Suit currentTrump = completedTrick.TrumpSuit;
            newTrump = currentTrump;

            Card winningCard = completedTrick.GetWinningCard();
            if (winningCard == null) return false;

            if (coupOnJack && winningCard.Rank == Rank.Jack)
            {
                newTrump = winningCard.Suit;
                return newTrump != currentTrump;
            }

            Suit leadSuit = completedTrick.LeadSuit.Value;
            if (coupOnCut && winningCard.Suit == currentTrump && leadSuit != currentTrump)
            {
                newTrump = leadSuit;
                return true;
            }

            return false;
        }
    }
}
