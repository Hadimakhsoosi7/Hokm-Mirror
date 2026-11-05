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
        /// <summary>The current trick; null before the play starts (bidding, set-aside cards, trump).</summary>
        public TrickManager Trick;
        public IReadOnlyList<Card> PlayedCards;

        // ─── Round and match state for a policy that simulates the rest of the round ───

        /// <summary>Every card of this round in play order, with its seat, including the current trick.</summary>
        public IReadOnlyList<TrickManager.PlayedCard> PlayHistory;

        /// <summary>The cards this bot set aside as Hakem; empty for everyone else.</summary>
        public IReadOnlyList<Card> OwnDiscards;

        /// <summary>Trump when the play of this round started; Coup can change TrumpSuit later.</summary>
        public Suit RoundTrump;

        public int TrickNumber;
        public int WinningBid;
        public int Team0Tricks;
        public int Team1Tricks;

        /// <summary>Points from won tricks only; set-aside cards are not included.</summary>
        public int Team0RoundPoints;
        public int Team1RoundPoints;

        public int Team0MatchScore;
        public int Team1MatchScore;
        public int WinsNeeded;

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
