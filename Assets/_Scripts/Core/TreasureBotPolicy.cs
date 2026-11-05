using System.Collections.Generic;
using System.Linq;

namespace Hokm
{
    /// <summary>
    /// Hard Hokm play adjusted for special cards: gives stars to a winning partner,
    /// gives the bomb to a winning opponent, and leaves a bomb trick to the opponent.
    /// </summary>
    public sealed class TreasureBotPolicy : IBotPolicy
    {
        private readonly TreasureRules rules;
        private readonly HokmBotPolicy cardPolicy = new HokmBotPolicy();

        public TreasureBotPolicy(TreasureRules rules)
        {
            this.rules = rules;
        }

        public int ChooseTrump(BotContext context)
        {
            context.Difficulty = BotDifficulty.Hard;
            return cardPolicy.ChooseTrump(context);
        }

        public Card ChooseCard(BotContext context)
        {
            context.Difficulty = BotDifficulty.Hard;

            List<Card> playable = context.Playable;
            TrickManager trick = context.Trick;
            Card planned = cardPolicy.ChooseCard(context);

            if (trick.PlayedCards.Count == 0)
            {
                return rules.IsBomb(planned) ? GetLowest(playable.Where(card => !rules.IsBomb(card)), planned) : planned;
            }

            bool partnerWinning = trick.GetCurrentWinningPlayerIndex() == (context.BotIndex + 2) % 4;

            if (partnerWinning)
            {
                Card star = playable.FirstOrDefault(rules.IsStar);
                if (star != null) return star;

                return rules.IsBomb(planned) ? GetLowest(playable.Where(card => !rules.IsBomb(card)), planned) : planned;
            }

            Card winning = trick.GetCurrentWinningCard();
            List<Card> losing = playable
                .Where(card => !rules.Beats(card, winning, trick.LeadSuit, trick.TrumpSuit))
                .ToList();

            Card bomb = losing.FirstOrDefault(rules.IsBomb);
            if (bomb != null) return bomb;

            // The opponent can keep a trick that would cost its winner points.
            if (trick.PlayedCards.Any(played => rules.IsBomb(played.Card)) && losing.Count > 0)
            {
                return GetLowest(losing.Where(card => !rules.IsStar(card)), losing[0]);
            }

            bool plannedLoses = losing.Contains(planned);
            return plannedLoses && rules.IsStar(planned)
                ? GetLowest(losing.Where(card => !rules.IsStar(card)), planned)
                : planned;
        }

        public int ChooseBid(BotContext context, IAuction auction) => Auction.PassBid;

        public List<Card> ChooseDiscards(BotContext context, int count) => new List<Card>();

        private static Card GetLowest(IEnumerable<Card> cards, Card fallback)
        {
            return cards.OrderBy(card => (int)card.Rank).ThenBy(card => card.Id).FirstOrDefault() ?? fallback;
        }
    }
}
