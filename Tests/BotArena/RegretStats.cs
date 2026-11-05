using System;
using System.Collections.Generic;
using Hokm;

/// <summary>
/// Judges a bot's card choices with a much larger search. Regret is how much worse, in parts of a
/// match, the chosen card did than the judge's best card in the same deals. Kept per position in the
/// trick (1 = leads, 4 = plays last), to show where a bot loses the most.
/// The judge's rollouts use the generic bot, so it is a strong but not a perfect reference.
/// </summary>
internal sealed class RegretStats : IBotPolicy
{
    // A loss above this is a clear mistake, not a close call.
    private const double MistakeRegret = 0.05;

    private readonly IBotPolicy inner;
    private readonly SearchBotPolicy judge;
    private readonly Random judgeRandom;
    private readonly int judgeEvery;
    private int decisionCount;

    public readonly int[] Decisions = new int[4];
    public readonly double[] Regret = new double[4];
    public readonly int[] Mistakes = new int[4];

    public RegretStats(IBotPolicy inner, SearchBotPolicy judge, int seed, int judgeEvery)
    {
        this.inner = inner;
        this.judge = judge;
        this.judgeEvery = judgeEvery;
        judgeRandom = new Random(seed);
    }

    public int ChooseTrump(BotContext context) => inner.ChooseTrump(context);

    public int ChooseBid(BotContext context, IAuction auction) => inner.ChooseBid(context, auction);

    public List<Card> ChooseDiscards(BotContext context, int count) => inner.ChooseDiscards(context, count);

    public Card ChooseCard(BotContext context)
    {
        Card card = inner.ChooseCard(context);
        if (context.Playable.Count < 2 || decisionCount++ % judgeEvery != 0) return card;

        // The judge gets its own random stream, so judging does not change the game.
        Func<int, int, int> gameRandom = context.RandomRange;
        context.RandomRange = judgeRandom.Next;
        double[] values = judge.EvaluateCards(context, context.Playable);
        context.RandomRange = gameRandom;

        double best = double.MinValue;
        foreach (double value in values) best = Math.Max(best, value);

        double regret = best - values[context.Playable.IndexOf(card)];
        int position = context.Trick.PlayedCards.Count;

        Decisions[position]++;
        Regret[position] += regret;
        if (regret > MistakeRegret) Mistakes[position]++;

        return card;
    }

    public void Add(RegretStats other)
    {
        for (int i = 0; i < 4; i++)
        {
            Decisions[i] += other.Decisions[i];
            Regret[i] += other.Regret[i];
            Mistakes[i] += other.Mistakes[i];
        }
    }

    public static void PrintHeader()
    {
        Console.WriteLine($"{"Mode",-10}{"Bot",-12}{"Seat",6}{"Judged",8}{"Avg regret",12}{"Mistake%",10}");
    }

    public void Print(string mode, string bot)
    {
        for (int i = 0; i < 4; i++)
        {
            double average = Decisions[i] == 0 ? 0 : Regret[i] / Decisions[i];
            double mistakes = Decisions[i] == 0 ? 0 : Mistakes[i] * 100.0 / Decisions[i];
            Console.WriteLine($"{mode,-10}{bot,-12}{i + 1,6}{Decisions[i],8}{average,12:F4}{mistakes,10:F1}");
        }
    }
}
