using System.Collections.Generic;

namespace Hokm
{
    public class Player
    {
        public int Index { get; }
        public int TeamIndex => Index % 2;
        public string DisplayName { get; set; }
        public List<Card> Hand { get; private set; }

        public Player(int index, string displayName = null)
        {
            Index = index;
            DisplayName = displayName ?? $"Player {index}";
            Hand = new List<Card>(13);
        }

        public void AddCards(List<Card> cards) => Hand.AddRange(cards);
        public void AddCard(Card card) => Hand.Add(card);
        public bool HasCard(Card card) => Hand.Contains(card);

        public bool HasSuit(Suit suit)
        {
            for (int i = 0; i < Hand.Count; i++)
                if (Hand[i].Suit == suit) return true;
            return false;
        }

        public List<Card> GetCardsOfSuit(Suit suit)
        {
            List<Card> result = new List<Card>();
            for (int i = 0; i < Hand.Count; i++)
                if (Hand[i].Suit == suit) result.Add(Hand[i]);
            return result;
        }

        public bool PlayCard(Card card)
        {
            if (card == null) return false;
            return Hand.Remove(card);  
        }

        public List<Card> GetPlayableCards(Suit? leadSuit)
        {
            var result = new List<Card>(Hand.Count);
            GetPlayableCards(leadSuit, result);
            return result;
        }

        /// <summary>Fills a caller's list instead of allocating one; bot simulations call this very often.</summary>
        public void GetPlayableCards(Suit? leadSuit, List<Card> result)
        {
            result.Clear();

            if (leadSuit.HasValue)
            {
                for (int i = 0; i < Hand.Count; i++)
                {
                    if (Hand[i].Suit == leadSuit.Value) result.Add(Hand[i]);
                }

                if (result.Count > 0) return;
            }

            result.AddRange(Hand);
        }

        private static readonly Dictionary<Suit, int> SuitOrder = new Dictionary<Suit, int>
        {
            { Suit.Spades,   0 },
            { Suit.Hearts,   1 },
            { Suit.Clubs,    2 },
            { Suit.Diamonds, 3 }
        };

        public void SortHand()
        {
            Hand.Sort((a, b) =>
            {
                int suitCmp = SuitOrder[a.Suit].CompareTo(SuitOrder[b.Suit]);
                if (suitCmp != 0) return suitCmp;
                return b.Rank.CompareTo(a.Rank);
            });
        }

        public void ClearHand() => Hand.Clear();

        public string DebugHand()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append($"[{DisplayName}] (Team {TeamIndex}) Hand({Hand.Count}): ");
            for (int i = 0; i < Hand.Count; i++)
            {
                sb.Append(Hand[i].ToEmojiString());
                if (i < Hand.Count - 1) sb.Append(", ");
            }
            return sb.ToString();
        }
    }
}
