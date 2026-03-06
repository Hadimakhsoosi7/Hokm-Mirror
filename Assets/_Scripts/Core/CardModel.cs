using UnityEngine;

namespace CardGame.Core
{
    public class CardModel
    {
        public CardData Data { get; private set; }
        public bool IsFaceUp { get; set; }
        public int OwnerIndex { get; set; } 

        public CardModel(CardData data)
        {
            Data = data;
            IsFaceUp = false;
            OwnerIndex = -1;
        }
    }
}