using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using CardGame.Visuals;
using UnityEngine;
/*
namespace CardGame.AI
{
    public static class AICardPicker
    {
        public static CardView SelectCard(List<CardView> hand, Suit? leadSuit, Suit trumpSuit, AIDifficulty difficulty)
        {
            List<CardView> legalMoves = GetLegalMoves(hand, leadSuit);
            if (legalMoves.Count == 0)
            {
                Debug.LogWarning("No legal moves? Returning first card.");
                return hand[0];
            }

            switch (difficulty)
            {
                case AIDifficulty.Easy:
                    return SelectEasy(legalMoves);
                case AIDifficulty.Medium:
                    return SelectMedium(legalMoves, leadSuit, trumpSuit);
                case AIDifficulty.Hard:
                    return SelectHard(legalMoves, leadSuit, trumpSuit);
                default:
                    return legalMoves[0];
            }
        }

        private static CardView SelectEasy(List<CardView> legalMoves)
        {
            return legalMoves[Random.Range(0, legalMoves.Count)];
        }

        private static CardView SelectMedium(List<CardView> legalMoves, Suit? leadSuit, Suit trumpSuit)
        {
            var trickCards = TrickManager.Instance?.cardsOnTable ?? new List<CardView>();
            CardView currentBest = GetCurrentBestCard(trickCards, leadSuit, trumpSuit);

            if (currentBest == null)
            {
                return GetLowestCard(legalMoves);
            }
            else
            {
                CardView winningCard = GetSmallestWinningCard(legalMoves, currentBest, leadSuit, trumpSuit);
                if (winningCard != null)
                    return winningCard;
                else
                    return GetLowestCard(legalMoves);
            }
        }

        private static CardView SelectHard(List<CardView> legalMoves, Suit? leadSuit, Suit trumpSuit)
        {
            var trickCards = TrickManager.Instance?.cardsOnTable ?? new List<CardView>();
            int cardsPlayed = trickCards.Count; 
            bool isLastPlayer = (cardsPlayed == 3);

            CardView currentBest = GetCurrentBestCard(trickCards, leadSuit, trumpSuit);

            if (currentBest == null) 
            {
                return GetLowestCard(legalMoves);
            }
            else
            {
                CardView winningCard = GetSmallestWinningCard(legalMoves, currentBest, leadSuit, trumpSuit);
                if (winningCard != null)
                {
                    if (isLastPlayer)
                        return winningCard;
                    else
                    {
                        return winningCard;
                    }
                }
                else 
                {
                    return GetLowestCard(legalMoves);
                }
            }
        }


        private static List<CardView> GetLegalMoves(List<CardView> hand, Suit? leadSuit)
        {
            if (leadSuit == null) return hand;
            var followSuit = hand.Where(c => c.Model.Data.suit == leadSuit.Value).ToList();
            return followSuit.Count > 0 ? followSuit : hand;
        }

        private static CardView GetCurrentBestCard(List<CardView> cards, Suit? leadSuit, Suit trumpSuit)
        {
            if (cards == null || cards.Count == 0) return null;
            CardView best = cards[0];
            for (int i = 1; i < cards.Count; i++)
            {
                if (IsBetterCard(cards[i], best, leadSuit, trumpSuit))
                    best = cards[i];
            }
            return best;
        }

        private static bool IsBetterCard(CardView a, CardView b, Suit? leadSuit, Suit trumpSuit)
        {
            var aData = a.Model.Data;
            var bData = b.Model.Data;

            if (aData.suit == trumpSuit)
            {
                if (bData.suit != trumpSuit) return true;
                return (int)aData.rank > (int)bData.rank;
            }
            if (bData.suit == trumpSuit) return false;

            if (leadSuit.HasValue)
            {
                if (aData.suit == leadSuit.Value)
                {
                    if (bData.suit != leadSuit.Value) return true;
                    return (int)aData.rank > (int)bData.rank;
                }
                if (bData.suit == leadSuit.Value) return false;
            }

            return (int)aData.rank > (int)bData.rank;
        }

        private static CardView GetLowestCard(List<CardView> cards)
        {
            CardView lowest = cards[0];
            int lowestRank = (int)lowest.Model.Data.rank;
            foreach (var card in cards)
            {
                int rank = (int)card.Model.Data.rank;
                if (rank < lowestRank)
                {
                    lowest = card;
                    lowestRank = rank;
                }
            }
            return lowest;
        }

        private static CardView GetSmallestWinningCard(List<CardView> legalMoves, CardView currentBest, Suit? leadSuit, Suit trumpSuit)
        {
            CardView smallestWinner = null;
            int smallestRank = int.MaxValue;
            foreach (var card in legalMoves)
            {
                if (IsBetterCard(card, currentBest, leadSuit, trumpSuit))
                {
                    int rank = (int)card.Model.Data.rank;
                    if (rank < smallestRank)
                    {
                        smallestRank = rank;
                        smallestWinner = card;
                    }
                }
            }
            return smallestWinner;
        }
    }
}*/