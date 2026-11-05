using System.Collections.Generic;
using System.Linq;

namespace Hokm
{
    public sealed class HokmBotPolicy : IBotPolicy
    {
        public int ChooseTrump(BotContext context)
        {
            switch (context.Difficulty)
            {
                case BotDifficulty.Easy:
                    return context.RandomRange(0, 4);

                case BotDifficulty.Medium:
                    int[] countScores = new int[4];
                    foreach (var card in context.Hand) countScores[(int)card.Suit]++;
                    return GetMaxIndex(countScores);

                case BotDifficulty.Hard:
                    float[] weightedScores = new float[4];
                    foreach (var card in context.Hand)
                    {
                        int suitIdx = (int)card.Suit;
                        weightedScores[suitIdx] += 1f;

                        int val = GetCardValue(card);
                        if (val == 14) weightedScores[suitIdx] += 2.0f;
                        if (val == 13) weightedScores[suitIdx] += 1.5f;
                        if (val == 12) weightedScores[suitIdx] += 1.0f;
                    }
                    return GetMaxIndex(weightedScores);

                default:
                    return 0;
            }
        }

        public Card ChooseCard(BotContext context)
        {
            List<Card> playable = context.Playable;

            switch (context.Difficulty)
            {
                case BotDifficulty.Easy:
                    return playable[context.RandomRange(0, playable.Count)];

                case BotDifficulty.Medium:
                    return playable.OrderByDescending(c => GetCardValue(c)).First();

                case BotDifficulty.Hard:
                    return GetHardBotCard(context);

                default:
                    return playable[0];
            }
        }

        public int ChooseBid(BotContext context, IAuction auction) => 0;

        public List<Card> ChooseDiscards(BotContext context, int count) => new List<Card>();

        private Card GetHardBotCard(BotContext context)
        {
            List<Card> playable = context.Playable;
            TrickManager trick = context.Trick;
            Suit trumpSuit = context.TrumpSuit;
            int cardsPlayedSoFar = trick.PlayedCards.Count;
            var botHand = context.Hand;
            int partnerIndex = (context.BotIndex + 2) % 4;

            // ==========================================
            // ۱. نفر اول هستیم (شروع کننده دست)
            // ==========================================
            if (cardsPlayedSoFar == 0)
            {
                // الف) آیا یار ما حاکم است؟ اگر بله، حکم‌کشی می‌کنیم!
                if (context.HakemIndex == partnerIndex)
                {
                    var trumps = playable.Where(c => c.Suit == trumpSuit).ToList();
                    if (trumps.Count > 0)
                    {
                        // بزرگترین حکم را می‌زنیم تا حکم‌های حریف را بیرون بکشیم
                        return trumps.OrderByDescending(c => (int)c.Rank).First();
                    }
                }

                // ب) پیدا کردن کارت‌های «سر» (Boss Cards)
                var bossNonTrumps = playable.Where(c => c.Suit != trumpSuit && IsCardBoss(c, botHand, context.PlayedCards)).ToList();
                if (bossNonTrumps.Count > 0)
                    return bossNonTrumps.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();

                var bossTrumps = playable.Where(c => c.Suit == trumpSuit && IsCardBoss(c, botHand, context.PlayedCards)).ToList();
                if (bossTrumps.Count > 0)
                    return bossTrumps.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();

                // ج) اگر هیچ کارت سری نداریم، محتاطانه یک کارت بی‌ارزش می‌زنیم
                return GetBestDiscardCard(playable, trumpSuit);
            }

            // ==========================================
            // بازی در وسط دست (Turn 2, 3, 4)
            // ==========================================
            bool isPartnerWinning = trick.GetCurrentWinningPlayerIndex() == partnerIndex;

            // ۲. یار ما در حال حاضر سر است
            if (isPartnerWinning)
            {
                return GetBestDiscardCard(playable, trumpSuit);
            }

            // ۳ و ۴. حریف سر است
            Card currentWinningCard = trick.GetCurrentWinningCard();
            var winningCards = playable.Where(c => CanBeatCard(c, currentWinningCard, trumpSuit)).ToList();

            if (winningCards.Count > 0)
            {
                if (cardsPlayedSoFar == 3)
                {
                    // نفر چهارم (آخرین نفر): اقتصادی‌ترین برد ممکن
                    return winningCards.OrderBy(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
                }

                // نفر دوم یا سوم: بزرگترین کارتی که حریف را می‌برد
                return winningCards.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
            }

            // ۵. توان بردن نداریم (رد دادن)
            return GetBestDiscardCard(playable, trumpSuit);
        }

        // ========================================================
        // متدهای کمکی برای هوش مصنوعی (کاملاً دترمینستیک و ریاضی)
        // ========================================================

        private static bool IsCardBoss(Card card, List<Card> botHand, IReadOnlyList<Card> playedCards)
        {
            int expectedHigherCards = 14 - (int)card.Rank;
            if (expectedHigherCards == 0) return true;

            int higherPlayed = playedCards.Count(c => c.Suit == card.Suit && (int)c.Rank > (int)card.Rank);
            int higherInHand = botHand.Count(c => c.Suit == card.Suit && (int)c.Rank > (int)card.Rank);

            return (higherPlayed + higherInHand) == expectedHigherCards;
        }

        private static Card GetBestDiscardCard(List<Card> playable, Suit trumpSuit)
        {
            var nonTrumpCards = playable.Where(c => c.Suit != trumpSuit).ToList();

            if (nonTrumpCards.Count > 0)
            {
                var suitGroups = nonTrumpCards.GroupBy(c => c.Suit)
                                              .OrderBy(g => g.Count())
                                              .ThenBy(g => (int)g.Key);

                var targetSuit = suitGroups.First().Key;

                return nonTrumpCards.Where(c => c.Suit == targetSuit)
                                    .OrderBy(c => (int)c.Rank)
                                    .First();
            }

            return playable.OrderBy(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
        }

        private static int GetMaxIndex(int[] array)
        {
            int maxIdx = 0;
            for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
            return maxIdx;
        }

        private static int GetMaxIndex(float[] array)
        {
            int maxIdx = 0;
            for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
            return maxIdx;
        }

        private static int GetCardValue(Card card)
        {
            return (int)card.Rank;
        }

        private static bool CanBeatCard(Card a, Card b, Suit trump)
        {
            if (a.Suit == b.Suit) return GetCardValue(a) > GetCardValue(b);
            if (a.Suit == trump) return true;
            return false;
        }
    }
}
