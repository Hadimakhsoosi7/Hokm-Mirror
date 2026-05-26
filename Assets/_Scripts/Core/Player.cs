using System.Collections.Generic;

namespace Hokm
{
    public class Player
    {
        public int Index { get; }
        public int TeamIndex => Index % 2;
        public string DisplayName { get; set; }
        public List<Card> Hand { get; private set; }
        public List<Card> PlayedCards { get; private set; }

        public Player(int index, string displayName = null)
        {
            Index = index;
            DisplayName = displayName ?? $"Player {index}";
            Hand = new List<Card>(13);
            PlayedCards = new List<Card>(13);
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
            bool removed = Hand.Remove(card);
            if (removed)
            {
                PlayedCards.Add(card);
            }
            return removed;
        }

        public bool RemoveCard(Card card)
        {
            if (card == null) return false;
            return Hand.Remove(card);
        }

        public List<Card> GetPlayableCards(Suit? leadSuit)
        {
            if (!leadSuit.HasValue) return new List<Card>(Hand);
            List<Card> sameSuit = GetCardsOfSuit(leadSuit.Value);
            if (sameSuit.Count > 0) return sameSuit;
            return new List<Card>(Hand);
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

        public void ClearHand()
        {
            Hand.Clear();
        }

        public void ClearPlayedCards()
        {
            PlayedCards.Clear();
        }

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