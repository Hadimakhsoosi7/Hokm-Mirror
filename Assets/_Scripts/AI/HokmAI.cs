using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CardGame.Core; // The namespace where CardData and Suit are located

namespace CardGame.AI
{
    public static class HokmAI
    {
        /// <summary>
        /// Logic for the AI to choose the trump suit based on its first 5 cards.
        /// </summary>
        public static Suit ChooseTrump(List<CardData> firstFiveCards)
        {
            if (firstFiveCards == null || firstFiveCards.Count == 0)
            {
                Debug.LogWarning("AI has no cards to choose trump! Defaulting to Spades.");
                return Suit.Spades;
            }

            // AI Logic:
            // 1. Group cards by suit.
            // 2. Pick the suit with the highest card count.
            // 3. If counts are equal, pick the one with the highest total rank value.
            var bestSuit = firstFiveCards
                .GroupBy(card => card.suit)
                .OrderByDescending(group => group.Count())
                .ThenByDescending(group => group.Sum(card => (int)card.rank))
                .First()
                .Key;

            Debug.Log($"[Hokm AI] Decided Trump Suit: {bestSuit}");
            return bestSuit;
        }

        /// <summary>
        /// Chooses the best card for the AI to play based on the current trick state.
        /// </summary>
        public static CardData ChooseCardToPlay(List<CardData> hand, Suit? leadSuit, Suit hokmSuit)
        {
            if (hand == null || hand.Count == 0)
            {
                Debug.LogError("[Hokm AI] Hand is empty! Cannot choose card.");
                return default; // جایگزین null برای struct
            }

            // 1. AI is leading the trick (First to play)
            if (leadSuit == null)
            {
                // اینجا به جای Rank از rank استفاده شده است
                return hand.OrderByDescending(c => c.rank).First();
            }

            // 2. AI is responding (Must follow Zamineh/Lead Suit)
            // اینجا به جای Suit از suit استفاده شده است
            List<CardData> matchingSuitCards = hand.Where(c => c.suit == leadSuit.Value).ToList();

            if (matchingSuitCards.Count > 0)
            {
                return matchingSuitCards.OrderByDescending(c => c.rank).First();
            }

            // 3. AI is void in the Lead Suit
            List<CardData> hokmCards = hand.Where(c => c.suit == hokmSuit).ToList();

            if (hokmCards.Count > 0)
            {
                return hokmCards.OrderBy(c => c.rank).First();
            }

            // 4. AI is void in both Lead Suit and Hokm Suit
            return hand.OrderBy(c => c.rank).First();
        }
    }
}
