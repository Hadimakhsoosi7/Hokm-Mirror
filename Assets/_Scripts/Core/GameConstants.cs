using UnityEngine;

namespace CardGame.Core
{
    public enum Suit { Spades, Clubs, Diamonds, Hearts }
    public enum Rank
    {
        Two = 2, Three, Four, Five, Six, Seven, Eight, Nine, Ten,
        Jack, Queen, King, Ace
    }

    
    [System.Serializable]
    public struct CardData
    {
        public Suit suit;
        public Rank rank;

        public CardData(Suit s, Rank r)
        {
            suit = s;
            rank = r;
        }

        public override string ToString() => $"{rank} of {suit}";
    }
}
