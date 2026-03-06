using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using CardGame.Visuals;
using UnityEngine;

namespace CardGame.AI
{
    public static class AICardPicker
    {
        /// <param name="trumpSuit">اگه null باشه trump هنوز انتخاب نشده</param>
        public static CardView SelectCard(
            List<CardView> hand,
            Suit? leadSuit,
            Suit? trumpSuit,   // ← Suit? شد
            AIDifficulty difficulty)
        {
            // ── اگه trump انتخاب نشده → فقط random بازی کن ──
            if (trumpSuit == null)
            {
                Debug.LogWarning("Trump not selected yet. AI plays random.");
                return hand[Random.Range(0, hand.Count)];
            }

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
                    return SelectMedium(legalMoves, leadSuit, trumpSuit.Value);

                case AIDifficulty.Hard:
                    return SelectHard(legalMoves, leadSuit, trumpSuit.Value);

                default:
                    return legalMoves[0];
            }
        }

        // ═══════════════════════════════════════════
        //  DIFFICULTY STRATEGIES
        // ═══════════════════════════════════════════

        private static CardView SelectEasy(List<CardView> legalMoves)
        {
            return legalMoves[Random.Range(0, legalMoves.Count)];
        }

        private static CardView SelectMedium(
            List<CardView> legalMoves,
            Suit? leadSuit,
            Suit trumpSuit)
        {
            var trickCards = TrickManager.Instance?.cardsOnTable ?? new List<CardView>();
            var currentBest = GetCurrentBestCard(trickCards, leadSuit, trumpSuit);

            if (currentBest == null)
                return GetLowestCard(legalMoves);

            var winningCard = GetSmallestWinningCard(legalMoves, currentBest, leadSuit, trumpSuit);
            return winningCard ?? GetLowestCard(legalMoves);
        }

        private static CardView SelectHard(
            List<CardView> legalMoves,
            Suit? leadSuit,
            Suit trumpSuit)
        {
            var trickCards = TrickManager.Instance?.cardsOnTable ?? new List<CardView>();
            bool isLast = trickCards.Count == 3;
            var currentBest = GetCurrentBestCard(trickCards, leadSuit, trumpSuit);

            if (currentBest == null)
                return GetLowestCard(legalMoves);

            var winningCard = GetSmallestWinningCard(legalMoves, currentBest, leadSuit, trumpSuit);

            if (winningCard != null)
            {
                // TODO: اگه isLast بود و شریک داره میبره → نیازی به بازی نیست
                return winningCard;
            }

            return GetLowestCard(legalMoves);
        }

        // ═══════════════════════════════════════════
        //  HELPERS
        // ═══════════════════════════════════════════

        private static List<CardView> GetLegalMoves(List<CardView> hand, Suit? leadSuit)
        {
            if (leadSuit == null) return hand;
            var followSuit = hand.Where(c => c.Model.Data.suit == leadSuit.Value).ToList();
            return followSuit.Count > 0 ? followSuit : hand;
        }

        private static CardView GetCurrentBestCard(
            List<CardView> cards,
            Suit? leadSuit,
            Suit trumpSuit)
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

        private static bool IsBetterCard(
            CardView a,
            CardView b,
            Suit? leadSuit,
            Suit trumpSuit)
        {
            var aData = a.Model.Data;
            var bData = b.Model.Data;

            // ── trump هر چیزی رو میبره ──
            if (aData.suit == trumpSuit)
            {
                if (bData.suit != trumpSuit) return true;
                return (int)aData.rank > (int)bData.rank;
            }
            if (bData.suit == trumpSuit) return false;

            // ── lead suit ──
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
            return cards.OrderBy(c => (int)c.Model.Data.rank).First();
        }

        private static CardView GetSmallestWinningCard(
            List<CardView> legalMoves,
            CardView currentBest,
            Suit? leadSuit,
            Suit trumpSuit)
        {
            return legalMoves
                .Where(c => IsBetterCard(c, currentBest, leadSuit, trumpSuit))
                .OrderBy(c => (int)c.Model.Data.rank)
                .FirstOrDefault();
        }
    }
}
