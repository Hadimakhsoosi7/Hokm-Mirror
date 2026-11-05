using System;
using System.Collections.Generic;
using Hokm;

/// <summary>
/// Counts plays that players complain about: throwing away a high card while a lower card of the
/// same suit would lose the same way, and winning with a higher card than needed. A lower card counts
/// only when it also puts the same points in the trick, so giving an Ace's points to a partner in
/// Shelem is not a mistake. Choices between suits never count.
/// </summary>
internal sealed class StyleStats : IBotPolicy
{
    private readonly IBotPolicy inner;
    private readonly IGameRules rules;

    public int Sheds;
    public int HighSheds;
    public int Wins;
    public int HighWins;
    public int LastSeatWins;
    public int LastSeatHighWins;

    public StyleStats(IBotPolicy inner, IGameRules rules)
    {
        this.inner = inner;
        this.rules = rules;
    }

    public int ChooseTrump(BotContext context) => inner.ChooseTrump(context);

    public int ChooseBid(BotContext context, IAuction auction) => inner.ChooseBid(context, auction);

    public List<Card> ChooseDiscards(BotContext context, int count) => inner.ChooseDiscards(context, count);

    public Card ChooseCard(BotContext context)
    {
        Card card = inner.ChooseCard(context);
        TrickManager trick = context.Trick;

        if (context.Playable.Count < 2 || trick.PlayedCards.Count == 0) return card;

        Card winning = trick.GetCurrentWinningCard();
        bool lastSeat = trick.PlayedCards.Count == 3;
        bool wins = rules.Beats(card, winning, trick.LeadSuit, trick.TrumpSuit);
        int points = PointsWith(context, card);
        bool lowerDoesTheSame = false;

        foreach (Card other in context.Playable)
        {
            if (other.Suit != card.Suit || other == card) continue;
            if (!rules.Beats(card, other, card.Suit, trick.TrumpSuit)) continue;
            if (rules.Beats(other, winning, trick.LeadSuit, trick.TrumpSuit) != wins) continue;
            if (PointsWith(context, other) != points) continue;

            lowerDoesTheSame = true;
        }

        if (wins)
        {
            Wins++;
            if (lowerDoesTheSame) HighWins++;

            if (lastSeat)
            {
                LastSeatWins++;
                if (lowerDoesTheSame) LastSeatHighWins++;
            }
        }
        else
        {
            Sheds++;
            if (lowerDoesTheSame) HighSheds++;
        }

        return card;
    }

    private int PointsWith(BotContext context, Card card)
    {
        var probe = new TrickManager(rules, context.Trick.TrumpSuit);
        foreach (TrickManager.PlayedCard played in context.Trick.PlayedCards) probe.AddCard(played.PlayerIndex, played.Card);
        probe.AddCard(context.BotIndex, card);
        return rules.GetTrickPoints(probe, context.TrickNumber + 1);
    }

    public static void PrintHeader()
    {
        Console.WriteLine($"{"Mode",-10}{"Bot",-12}{"Sheds",8}{"High shed%",12}{"Wins",8}{"High win%",11}{"Last-seat high win%",21}");
    }

    public void Print(string mode, string bot)
    {
        Console.WriteLine(
            $"{mode,-10}{bot,-12}{Sheds,8}{Percent(HighSheds, Sheds),12:F1}{Wins,8}{Percent(HighWins, Wins),11:F1}" +
            $"{Percent(LastSeatHighWins, LastSeatWins),21:F1}");
    }

    private static double Percent(int part, int whole) => whole == 0 ? 0 : part * 100.0 / whole;
}
