using System.Collections.Generic;

namespace Hokm
{
    /// <summary>Follow-suit, highest-trump-wins trick play shared by Hokm and Tarneeb.</summary>
    public abstract class StandardTrickRules : IGameRules
    {
        public abstract int InitialDealCount { get; }
        public abstract IReadOnlyList<DealStep> RemainingDealSteps { get; }
        public abstract bool SupportsReDeal { get; }
        public abstract IAuction CreateAuction(int dealerIndex, int playerCount);
        public abstract bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam);
        public abstract RoundScore ScoreRound(RoundContext context);
        public abstract bool TryGetMatchWinner(int team0Score, int team1Score, int winsNeeded, out int winningTeam);
        public abstract int GetNextHakem(int dealerIndex, int hakemTeam, int winningTeam, int playerCount);
        public abstract int GetRewardPoints(int teamScore);

        public virtual int KittySize => 0;
        public virtual int GetTrickPoints(TrickManager trick) => 0;
        public virtual int GetDiscardPoints(IReadOnlyList<Card> discards) => 0;

        public virtual bool TryGetTrumpAfterTrick(TrickManager completedTrick, out Suit newTrump)
        {
            newTrump = completedTrick.TrumpSuit;
            return false;
        }

        public Deck CreateDeck(int seed) => new Deck(seed);

        public List<Card> GetPlayableCards(Player player, TrickManager trick)
        {
            return player.GetPlayableCards(trick?.LeadSuit);
        }

        public bool Beats(Card challenger, Card current, Suit? leadSuit, Suit trumpSuit)
        {
            if (current.Suit == trumpSuit && challenger.Suit != trumpSuit)
                return false;
            if (challenger.Suit == trumpSuit && current.Suit != trumpSuit)
                return true;
            if (challenger.Suit == trumpSuit && current.Suit == trumpSuit)
                return challenger.Rank > current.Rank;
            if (challenger.Suit != leadSuit)
                return false;
            if (current.Suit != leadSuit)
                return true;
            return challenger.Rank > current.Rank;
        }

        public bool IsOverCut(Card card, TrickManager trick)
        {
            Suit? leadSuit = trick.LeadSuit;
            Suit trumpSuit = trick.TrumpSuit;

            if (!leadSuit.HasValue || leadSuit.Value == trumpSuit) return false;
            if (card.Suit != trumpSuit) return false;

            Card winningCard = trick.GetCurrentWinningCard();
            if (winningCard == null) return false;

            return winningCard.Suit != trumpSuit || card.Rank > winningCard.Rank;
        }

        public int GetFallbackTrump(IReadOnlyList<Card> hand)
        {
            int[] suitCounts = new int[4];
            foreach (Card card in hand)
            {
                int suitIndex = (int)card.Suit;
                if (suitIndex >= 0 && suitIndex < suitCounts.Length)
                {
                    suitCounts[suitIndex]++;
                }
            }

            int bestSuit = 0;
            for (int i = 1; i < suitCounts.Length; i++)
            {
                if (suitCounts[i] > suitCounts[bestSuit])
                {
                    bestSuit = i;
                }
            }

            return bestSuit;
        }
    }
}
