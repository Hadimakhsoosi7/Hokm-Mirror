namespace Hokm
{
    public enum Suit
    {
        Clubs = 0,
        Diamonds = 1,
        Hearts = 2,
        Spades = 3
    }

    public enum Rank
    {
        Two = 2,
        Three = 3,
        Four = 4,
        Five = 5,
        Six = 6,
        Seven = 7,
        Eight = 8,
        Nine = 9,
        Ten = 10,
        Jack = 11,
        Queen = 12,
        King = 13,
        Ace = 14
    }

    public class Card : System.IEquatable<Card>, System.IComparable<Card>
    {
        public Suit Suit { get; }
        public Rank Rank { get; }

        public Card(Suit suit, Rank rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public int Id => (int)Suit * 13 + ((int)Rank - 2);

        // Cards are immutable, so bot simulations can share these instead of allocating.
        private static readonly Card[] CardsById = CreateCardsById();

        public static Card FromId(int id) => CardsById[id];

        private static Card[] CreateCardsById()
        {
            var cards = new Card[52];

            for (int id = 0; id < cards.Length; id++)
            {
                cards[id] = new Card((Suit)(id / 13), (Rank)(id % 13 + 2));
            }

            return cards;
        }

        public string ToShortString()
        {
            string r;
            switch (Rank)
            {
                case Rank.Jack: r = "J"; break;
                case Rank.Queen: r = "Q"; break;
                case Rank.King: r = "K"; break;
                case Rank.Ace: r = "A"; break;
                default: r = ((int)Rank).ToString(); break;
            }
            char s;
            switch (Suit)
            {
                case Suit.Clubs: s = 'C'; break;
                case Suit.Diamonds: s = 'D'; break;
                case Suit.Hearts: s = 'H'; break;
                case Suit.Spades: s = 'S'; break;
                default: s = '?'; break;
            }
            return r + s;
        }

        public string ToEmojiString()
        {
            string r;
            switch (Rank)
            {
                case Rank.Jack: r = "J"; break;
                case Rank.Queen: r = "Q"; break;
                case Rank.King: r = "K"; break;
                case Rank.Ace: r = "A"; break;
                default: r = ((int)Rank).ToString(); break;
            }
            string s;
            switch (Suit)
            {
                case Suit.Clubs: s = "♣"; break;
                case Suit.Diamonds: s = "♦"; break;
                case Suit.Hearts: s = "♥"; break;
                case Suit.Spades: s = "♠"; break;
                default: s = "?"; break;
            }
            return r + s;
        }

        public int CompareTo(Card other)
        {
            if (other == null) return 1;
            int sc = Suit.CompareTo(other.Suit);
            return sc != 0 ? sc : Rank.CompareTo(other.Rank);
        }

        public bool Equals(Card other)
        {
            if (other == null) return false;
            return Suit == other.Suit && Rank == other.Rank;
        }

        public override bool Equals(object obj) => Equals(obj as Card);
        public override int GetHashCode() => Id;
        public override string ToString() => ToEmojiString();

        public static bool operator ==(Card a, Card b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.Equals(b);
        }
        public static bool operator !=(Card a, Card b) => !(a == b);
    }
}
