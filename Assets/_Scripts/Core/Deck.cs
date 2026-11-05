using System.Collections.Generic;

namespace Hokm
{
    public class Deck
    {
        private List<Card> cards;
        private int dealIndex;

        public int Remaining => cards.Count - dealIndex;

        private readonly int lowestRank;

        /// <param name="lowestRank">Ranks below this are left out of the deck.</param>
        public Deck(int seed, int lowestRank = 2)
        {
            this.lowestRank = lowestRank;
            cards = new List<Card>(52);
            dealIndex = 0;

            for (int s = 0; s < 4; s++)
                for (int r = lowestRank; r <= 14; r++)
                    cards.Add(new Card((Suit)s, (Rank)r));

            Shuffle(seed);
        }

        private void Shuffle(int seed)
        {
            System.Random rng = new System.Random(seed);
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                Card temp = cards[i];
                cards[i] = cards[j];
                cards[j] = temp;
            }
        }

        public Card DealOne()
        {
            if (dealIndex >= cards.Count) return null;
            Card c = cards[dealIndex];
            dealIndex++;
            return c;
        }

        public List<Card> Deal(int count)
        {
            List<Card> dealt = new List<Card>(count);
            for (int i = 0; i < count; i++)
            {
                Card c = DealOne();
                if (c != null) dealt.Add(c);
            }
            return dealt;
        }

        public void Reset(int newSeed)
        {
            cards.Clear();
            dealIndex = 0;
            for (int s = 0; s < 4; s++)
                for (int r = lowestRank; r <= 14; r++)
                    cards.Add(new Card((Suit)s, (Rank)r));
            Shuffle(newSeed);
        }
    }
}
