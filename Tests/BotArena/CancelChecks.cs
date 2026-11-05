using System;
using System.Diagnostics;
using System.Threading;
using Hokm;

/// <summary>
/// The game runs the search on a worker thread and cancels it when it is late, the same way as here.
/// A cancelled search must answer soon, with a legal card.
/// </summary>
internal static class CancelChecks
{
    private const int CancelAfterMilliseconds = 20;
    private const int MaxAnswerMilliseconds = 200;

    public static void Run()
    {
        var rules = new HokmRules();
        rules.BeginRound(1234);

        var players = new Player[4];
        for (int i = 0; i < players.Length; i++) players[i] = new Player(i);

        Deck deck = rules.CreateDeck(1234);
        players[0].AddCards(deck.Deal(rules.InitialDealCount));
        foreach (DealStep step in rules.RemainingDealSteps) players[step.SeatOffsetFromHakem].AddCards(deck.Deal(step.CardCount));

        var simulator = new RoundSimulator(rules, players, 0, Suit.Spades, 0, 0, 1234);
        var random = new Random(7);

        var context = new BotContext
        {
            BotIndex = 0,
            HakemIndex = 0,
            TrumpSuit = Suit.Spades,
            RoundTrump = Suit.Spades,
            Hand = simulator.GetHand(0),
            Playable = simulator.GetPlayableCards(),
            Trick = simulator.CurrentTrick,
            PlayedCards = simulator.PlayedCards,
            PlayHistory = simulator.PlayHistory,
            WinsNeeded = 3,
            RandomRange = random.Next
        };

        // Far more deals than the time allows, so only Cancel can end it early.
        var policy = new SearchBotPolicy(
            rules,
            new GenericBotPolicy(rules, new HokmBotPolicy()),
            new SearchSettings { WorldCount = 100000 });

        Card answer = null;
        var worker = new Thread(() => answer = policy.ChooseCard(context));
        var watch = Stopwatch.StartNew();

        worker.Start();
        Thread.Sleep(CancelAfterMilliseconds);
        policy.Cancel();

        if (!worker.Join(MaxAnswerMilliseconds))
        {
            throw new InvalidOperationException("A cancelled search did not answer within " + MaxAnswerMilliseconds + " ms.");
        }

        if (answer == null || !context.Playable.Contains(answer))
        {
            throw new InvalidOperationException("A cancelled search answered with an illegal card.");
        }

        Console.WriteLine($"Cancel check: cancelled at {CancelAfterMilliseconds} ms, answered at {watch.ElapsedMilliseconds} ms.");
    }
}
