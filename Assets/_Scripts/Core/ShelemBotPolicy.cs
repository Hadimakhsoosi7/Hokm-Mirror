using System.Collections.Generic;
using System.Linq;

namespace Hokm
{
    /// <summary>Shelem has one bot level. Card play reuses the Hard Hokm logic.</summary>
    public sealed class ShelemBotPolicy : IBotPolicy
    {
        // Expected points from a partner the bot cannot see.
        private const float PartnerPoints = 35f;

        private readonly HokmBotPolicy cardPolicy = new HokmBotPolicy();

        public int ChooseTrump(BotContext context)
        {
            context.Difficulty = BotDifficulty.Hard;
            return cardPolicy.ChooseTrump(context);
        }

        public Card ChooseCard(BotContext context)
        {
            context.Difficulty = BotDifficulty.Hard;
            return cardPolicy.ChooseCard(context);
        }

        public int ChooseBid(BotContext context, IAuction auction)
        {
            int minimumBid = auction.MinimumBid;
            bool canMakeBid = EstimatePoints(context.Hand) + PartnerPoints >= minimumBid;

            if (minimumBid <= auction.MaximumBid && (canMakeBid || !auction.CanPass))
            {
                return minimumBid;
            }

            return Auction.PassBid;
        }

        public List<Card> ChooseDiscards(BotContext context, int count)
        {
            Dictionary<Suit, int> suitCounts = context.Hand
                .GroupBy(card => card.Suit)
                .ToDictionary(group => group.Key, group => group.Count());

            Suit longestSuit = suitCounts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;

            // Keep the likely trump suit and the big cards. Set-aside points are safe,
            // so tens and fives go first, then the shortest suits to make them void.
            return context.Hand
                .OrderBy(card => card.Suit == longestSuit || card.Rank == Rank.Ace || card.Rank == Rank.King ? 1 : 0)
                .ThenByDescending(ShelemRules.GetCardPoints)
                .ThenBy(card => suitCounts[card.Suit])
                .ThenBy(card => (int)card.Rank)
                .ThenBy(card => card.Id)
                .Take(count)
                .ToList();
        }

        private static float EstimatePoints(List<Card> hand)
        {
            float points = 0f;
            int[] suitCounts = new int[4];

            foreach (Card card in hand)
            {
                suitCounts[(int)card.Suit]++;
                if (card.Rank == Rank.Ace) points += 18f;
                else if (card.Rank == Rank.King) points += 9f;
                else if (card.Rank == Rank.Queen) points += 3f;
                else if (card.Rank == Rank.Ten) points += 4f;
            }

            // Cards beyond the third in the likely trump suit usually win tricks.
            return points + System.Math.Max(0, suitCounts.Max() - 3) * 9f;
        }
    }
}
