using System;
using System.Collections.Generic;

public enum BotDifficulty
{
    Easy,
    Medium,
    Hard
}

namespace Hokm
{
    /// <summary>What a bot may know when it decides; other players' hands are not included.</summary>
    public sealed class BotContext
    {
        public BotDifficulty Difficulty;
        public int BotIndex;
        public int HakemIndex;
        public Suit TrumpSuit;
        public List<Card> Hand;
        public List<Card> Playable;
        public TrickManager Trick;
        public IReadOnlyList<Card> PlayedCards;

        /// <summary>Returns a value from min (inclusive) to max (exclusive).</summary>
        public Func<int, int, int> RandomRange;
    }

    /// <summary>
    /// Bot decisions run on one client and are sent through NetCall, so they do not
    /// need to be deterministic across clients.
    /// </summary>
    public interface IBotPolicy
    {
        int ChooseTrump(BotContext context);
        Card ChooseCard(BotContext context);
        int ChooseBid(BotContext context, IAuction auction);
        List<Card> ChooseDiscards(BotContext context, int count);
    }
}
