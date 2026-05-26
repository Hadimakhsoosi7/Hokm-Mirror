using System.Collections.Generic;
using UnityEngine;

namespace Hokm
{
    public class TrickManager
    {
        public struct PlayedCard
        {
            public int PlayerIndex;
            public Card Card;
            public PlayedCard(int playerIndex, Card card)
            {
                PlayerIndex = playerIndex;
                Card = card;
            }
        }

        public List<PlayedCard> PlayedCards { get; private set; }
        public Suit TrumpSuit { get; }

        public Suit? LeadSuit
        {
            get
            {
                if (PlayedCards.Count == 0) return null;
                return PlayedCards[0].Card.Suit;
            }
        }

        public bool IsComplete => PlayedCards.Count >= 4;

        public TrickManager(Suit trumpSuit)
        {
            TrumpSuit = trumpSuit;
            PlayedCards = new List<PlayedCard>(4);
        }

        public bool AddCard(int playerIndex, Card card)
        {
            if (IsComplete) return false;
            PlayedCards.Add(new PlayedCard(playerIndex, card));
            return true;
        }

        public List<(int playerIndex, Card card)> GetAllPlayedCards()
        {
            var result = new List<(int playerIndex, Card card)>();
            for (int i = 0; i < PlayedCards.Count; i++)
            {
                result.Add((PlayedCards[i].PlayerIndex, PlayedCards[i].Card));
            }
            return result;
        }

        public int DetermineWinner()
        {
            if (!IsComplete) return -1;
            return GetCurrentWinningPlayerIndex();
        }

        public Card GetWinningCard()
        {
            if (!IsComplete) return null;
            return GetCurrentWinningCard();
        }

        public int GetCurrentWinningPlayerIndex()
        {
            if (PlayedCards.Count == 0) return -1;

            int winnerIdx = 0;
            Card winning = PlayedCards[0].Card;

            for (int i = 1; i < PlayedCards.Count; i++)
            {
                Card current = PlayedCards[i].Card;
                if (Beats(current, winning))
                {
                    winnerIdx = i;
                    winning = current;
                }
            }
            return PlayedCards[winnerIdx].PlayerIndex;
        }

        public Card GetCurrentWinningCard()
        {
            if (PlayedCards.Count == 0) return null;

            int winnerIdx = 0;
            Card winning = PlayedCards[0].Card;

            for (int i = 1; i < PlayedCards.Count; i++)
            {
                Card current = PlayedCards[i].Card;
                if (Beats(current, winning))
                {
                    winnerIdx = i;
                    winning = current;
                }
            }
            return winning;
        }

        private bool Beats(Card challenger, Card current)
        {
            if (current.Suit == TrumpSuit && challenger.Suit != TrumpSuit)
                return false;
            if (challenger.Suit == TrumpSuit && current.Suit != TrumpSuit)
                return true;
            if (challenger.Suit == TrumpSuit && current.Suit == TrumpSuit)
                return challenger.Rank > current.Rank;
            if (challenger.Suit != LeadSuit)
                return false;
            if (current.Suit != LeadSuit)
                return true;
            return challenger.Rank > current.Rank;
        }

        public void Reset() => PlayedCards.Clear();
    }
}