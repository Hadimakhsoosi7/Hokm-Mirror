namespace Hokm
{
    /// <summary>Tarneeb has one bot level. Card play reuses the Hard Hokm logic.</summary>
    public sealed class TarneebBotPolicy : IBotPolicy
    {
        // Expected tricks from a partner the bot cannot see.
        private const float PartnerTricks = 2f;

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
            // Score comes from tricks won rather than the bid, so the lowest
            // winning bid is enough once the team can expect to make it.
            int minimumBid = auction.MinimumBid;
            bool canMakeBid = EstimateBestTricks(context) + PartnerTricks >= minimumBid;

            if (minimumBid <= auction.MaximumBid && (canMakeBid || !auction.CanPass))
            {
                return minimumBid;
            }

            return Auction.PassBid;
        }

        public System.Collections.Generic.List<Card> ChooseDiscards(BotContext context, int count)
        {
            return new System.Collections.Generic.List<Card>();
        }

        private static float EstimateBestTricks(BotContext context)
        {
            float honourTricks = 0f;
            int[] suitCounts = new int[4];

            foreach (Card card in context.Hand)
            {
                suitCounts[(int)card.Suit]++;
                if (card.Rank == Rank.Ace) honourTricks += 1f;
                else if (card.Rank == Rank.King) honourTricks += 0.6f;
                else if (card.Rank == Rank.Queen) honourTricks += 0.25f;
            }

            int longestSuit = 0;
            foreach (int count in suitCounts)
            {
                if (count > longestSuit) longestSuit = count;
            }

            // Cards beyond the third in the likely trump suit usually win tricks.
            return honourTricks + System.Math.Max(0, longestSuit - 3) * 0.8f;
        }
    }
}
