using System.Collections.Generic;
using System.Linq;

namespace Hokm
{
    /// <summary>Hard Hokm play that gives tens to a winning partner and keeps them from a winning opponent.</summary>
    public sealed class ThunderBotPolicy : IBotPolicy
    {
        private readonly ThunderRules rules;
        private readonly HokmBotPolicy cardPolicy = new HokmBotPolicy();

        public ThunderBotPolicy(ThunderRules rules)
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

            Card planned = cardPolicy.ChooseCard(context);
            TrickManager trick = context.Trick;

            if (!rules.HasTenBonus || trick.PlayedCards.Count == 0) return planned;

            List<Card> playable = context.Playable;

            if (trick.GetCurrentWinningPlayerIndex() == (context.BotIndex + 2) % 4)
            {
                return playable.FirstOrDefault(card => card.Rank == Rank.Ten) ?? planned;
            }

            Card winning = trick.GetCurrentWinningCard();
            bool plannedLoses = !rules.Beats(planned, winning, trick.LeadSuit, trick.TrumpSuit);

            if (plannedLoses && planned.Rank == Rank.Ten)
            {
                Card other = playable
                    .Where(card => card.Rank != Rank.Ten && !rules.Beats(card, winning, trick.LeadSuit, trick.TrumpSuit))
                    .OrderBy(card => (int)card.Rank)
                    .ThenBy(card => card.Id)
                    .FirstOrDefault();

                return other ?? planned;
            }

            return planned;
        }

        public int ChooseBid(BotContext context, IAuction auction) => Auction.PassBid;

        public List<Card> ChooseDiscards(BotContext context, int count) => new List<Card>();
    }
}
