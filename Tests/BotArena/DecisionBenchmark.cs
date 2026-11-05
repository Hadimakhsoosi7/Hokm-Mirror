using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hokm;

/// <summary>Records time and memory of each card decision. Run it on one thread, or the numbers mix.</summary>
internal sealed class TimedPolicy : IBotPolicy
{
    private readonly IBotPolicy inner;

    public readonly List<double> Milliseconds = new List<double>();
    public readonly List<long> AllocatedBytes = new List<long>();

    public TimedPolicy(IBotPolicy inner)
    {
        this.inner = inner;
    }

    public int ChooseTrump(BotContext context) => inner.ChooseTrump(context);

    public int ChooseBid(BotContext context, IAuction auction) => inner.ChooseBid(context, auction);

    public List<Card> ChooseDiscards(BotContext context, int count) => inner.ChooseDiscards(context, count);

    public Card ChooseCard(BotContext context)
    {
        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        long ticksBefore = Stopwatch.GetTimestamp();

        Card card = inner.ChooseCard(context);

        long ticks = Stopwatch.GetTimestamp() - ticksBefore;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;

        // A forced move costs nothing in a real game, so it would hide the real cost.
        if (context.Playable.Count > 1)
        {
            Milliseconds.Add(ticks * 1000.0 / Stopwatch.Frequency);
            AllocatedBytes.Add(bytes);
        }

        return card;
    }

    public void Print(string mode, string bot)
    {
        double[] sorted = Milliseconds.OrderBy(value => value).ToArray();
        double p95 = sorted[(int)(sorted.Length * 0.95)];

        Console.WriteLine(
            $"{mode,-10}{bot,-10}{sorted.Length,10}{sorted.Average(),10:F2}{p95,10:F2}{sorted[sorted.Length - 1],10:F2}" +
            $"{AllocatedBytes.Average() / 1024.0,12:F0}");
    }

    public static void PrintHeader()
    {
        Console.WriteLine($"{"Mode",-10}{"Bot",-10}{"Decisions",10}{"Avg ms",10}{"p95 ms",10}{"Max ms",10}{"KB/decision",12}");
    }
}
