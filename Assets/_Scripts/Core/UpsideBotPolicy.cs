using System.Collections.Generic;
using System.Linq;

namespace Hokm
{
    /// <summary>
    /// Hard bot that judges every card through the rules, so it follows the reversed
    /// order and flame cards. HokmBotPolicy assumes high ranks win and cannot be used here.
    /// </summary>
    public sealed class UpsideBotPolicy : IBotPolicy
    {
        private readonly UpsideRules rules;

        public UpsideBotPolicy(UpsideRules rules)
        {
            this.rules = rules;
        }

        public int ChooseTrump(BotContext context)
        {
            if (rules.HidesCardsUntilTrump) return context.RandomRange(0, 4);

            float[] scores = new float[4];
            foreach (Card card in context.Hand)
            {
                scores[(int)card.Suit] += 1f + rules.GetCardPower(card) / 14f;
            }

            int best = 0;
            for (int suit = 1; suit < scores.Length; suit++)
            {
                if (scores[suit] > scores[best]) best = suit;
            }

            return best;
        }

        public Card ChooseCard(BotContext context)
        {
            List<Card> playable = context.Playable;
            TrickManager trick = context.Trick;
            Suit trump = context.TrumpSuit;

            if (trick.PlayedCards.Count == 0)
            {
                List<Card> winners = playable.Where(card => IsTopCard(card, context)).ToList();
                if (winners.Count > 0)
                {
                    return winners.OrderBy(card => card.Suit == trump ? 1 : 0).ThenByDescending(rules.GetCardPower).First();
                }

                return GetDiscard(playable, trump);
            }

            int partner = (context.BotIndex + 2) % 4;
            if (trick.GetCurrentWinningPlayerIndex() == partner) return GetDiscard(playable, trump);

            Card winning = trick.GetCurrentWinningCard();
            List<Card> beating = playable.Where(card => rules.Beats(card, winning, trick.LeadSuit, trump)).ToList();
            if (beating.Count == 0) return GetDiscard(playable, trump);

            // The last player wins as cheaply as possible; earlier seats play to hold the trick.
            return trick.PlayedCards.Count == 3
                ? beating.OrderBy(rules.GetCardPower).First()
                : beating.OrderByDescending(rules.GetCardPower).First();
        }

        public int ChooseBid(BotContext context, IAuction auction) => Auction.PassBid;

        public List<Card> ChooseDiscards(BotContext context, int count) => new List<Card>();

        private bool IsTopCard(Card card, BotContext context)
        {
            int power = rules.GetCardPower(card);

            for (int rank = 2; rank <= 14; rank++)
            {
                var other = new Card(card.Suit, (Rank)rank);
                if (rules.GetCardPower(other) <= power) continue;
                if (!context.Hand.Contains(other) && !context.PlayedCards.Contains(other)) return false;
            }

            return true;
        }

        private Card GetDiscard(List<Card> playable, Suit trump)
        {
            List<Card> others = playable.Where(card => card.Suit != trump).ToList();
            List<Card> pool = others.Count > 0 ? others : playable;

            return pool
                .OrderBy(rules.GetCardPower)
                .ThenBy(card => pool.Count(same => same.Suit == card.Suit))
                .ThenBy(card => card.Id)
                .First();
        }
    }
}
