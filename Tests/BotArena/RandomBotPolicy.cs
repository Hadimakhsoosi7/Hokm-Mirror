using System.Collections.Generic;
using Hokm;

/// <summary>The floor of the arena: any legal action, chosen at random. A real bot must beat it clearly.</summary>
internal sealed class RandomBotPolicy : IBotPolicy
{
    public int ChooseTrump(BotContext context) => context.RandomRange(0, 4);

    public Card ChooseCard(BotContext context) => context.Playable[context.RandomRange(0, context.Playable.Count)];

    public int ChooseBid(BotContext context, IAuction auction)
    {
        bool wantsToPass = auction.CanPass && context.RandomRange(0, 2) == 0;
        return wantsToPass || auction.MinimumBid > auction.MaximumBid ? Auction.PassBid : auction.MinimumBid;
    }

    public List<Card> ChooseDiscards(BotContext context, int count)
    {
        var pool = new List<Card>(context.Hand);
        var discards = new List<Card>(count);

        for (int i = 0; i < count; i++)
        {
            int index = context.RandomRange(0, pool.Count);
            discards.Add(pool[index]);
            pool.RemoveAt(index);
        }

        return discards;
    }
}
