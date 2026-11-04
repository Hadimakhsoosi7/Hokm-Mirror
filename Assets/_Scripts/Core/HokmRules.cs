using System.Collections.Generic;

namespace Hokm
{
    public sealed class HokmRules : IGameRules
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

        public int InitialDealCount => 5;
        public IReadOnlyList<DealStep> RemainingDealSteps => RemainingSteps;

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

        public bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam)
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

        public int GetRoundPoints(int winningTeam, int team0Tricks, int team1Tricks, int hakemTeam)
        {
            int loserTricks = winningTeam == 0 ? team1Tricks : team0Tricks;
            int losingTeam = winningTeam == 0 ? 1 : 0;

            if (loserTricks != 0) return 1;
            return losingTeam == hakemTeam ? HakemKoutPoints : KoutPoints;
        }

        public int GetNextHakem(int hakemIndex, int hakemTeam, int winningTeam, int playerCount)
        {
            return winningTeam == hakemTeam ? hakemIndex : (hakemIndex + 1) % playerCount;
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
