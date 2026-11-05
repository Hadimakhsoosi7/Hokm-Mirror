using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

/// <summary>Checks every sampled world against the real deal it stands for, at every turn of real rounds.</summary>
internal static class WorldChecks
{
    private const int RoundsPerMode = 100;

    public static void Run(string modeName, Func<IGameRules> createRules)
    {
        for (int round = 0; round < RoundsPerMode; round++)
        {
            CheckRound(modeName, createRules(), 200000 + round * 53);
            CheckBeforePlay(modeName, createRules(), 300000 + round * 59);
        }
    }

    /// <summary>The states before play: trump with first cards, bidding, holding the middle cards, after setting aside.</summary>
    private static void CheckBeforePlay(string modeName, IGameRules rules, int seed)
    {
        var random = new Random(seed);
        rules.BeginRound(seed);

        int dealer = seed % 4;
        Deck deck = rules.CreateDeck(seed);
        var full = new List<Card>[4];
        for (int i = 0; i < 4; i++) full[i] = new List<Card>();

        full[dealer].AddRange(deck.Deal(rules.InitialDealCount));
        foreach (DealStep step in rules.RemainingDealSteps)
        {
            full[(dealer + step.SeatOffsetFromHakem) % 4].AddRange(deck.Deal(step.CardCount));
        }

        List<Card> kitty = deck.Deal(rules.KittySize);
        List<Card> allCards = full.SelectMany(hand => hand).Concat(kitty).ToList();

        var states = new List<(int seat, List<Card> hand, List<Card> discards)>();

        if (rules.CreateAuction(dealer, 4) == null)
        {
            // Trump is chosen with the first cards only.
            states.Add((dealer, full[dealer].Take(rules.InitialDealCount).ToList(), null));
        }
        else
        {
            states.Add((random.Next(4), null, null));
        }

        if (rules.KittySize > 0)
        {
            List<Card> withKitty = full[dealer].Concat(kitty).ToList();
            List<Card> setAside = withKitty.Take(rules.KittySize).ToList();
            states.Add((dealer, withKitty, null));
            states.Add((dealer, withKitty.Skip(rules.KittySize).ToList(), setAside));
        }

        var sampler = new WorldSampler(rules);
        var world = new Player[4];
        for (int i = 0; i < world.Length; i++) world[i] = new Player(i, string.Empty);
        var hidden = new List<Card>();

        foreach ((int seat, List<Card> stateHand, List<Card> discards) in states)
        {
            List<Card> hand = stateHand ?? full[seat];
            var context = new BotContext
            {
                BotIndex = seat,
                HakemIndex = dealer,
                Hand = hand,
                Trick = null,
                PlayHistory = new List<TrickManager.PlayedCard>(),
                OwnDiscards = discards,
                RandomRange = random.Next
            };

            sampler.Sample(context, world, hidden);

            for (int other = 0; other < 4; other++)
            {
                int expected = other == seat ? Math.Max(hand.Count, full[other].Count) : full[other].Count;
                Require(world[other].Hand.Count == expected, modeName, "before play, seat " + other + " has the wrong hand size");
            }

            Require(hand.All(world[seat].Hand.Contains), modeName, "before play, the bot lost a card of its own");

            List<int> sampled = world.SelectMany(player => player.Hand).Concat(hidden).Concat(discards ?? new List<Card>())
                .Select(card => card.Id).OrderBy(id => id).ToList();
            List<int> expectedIds = allCards.Select(card => card.Id).OrderBy(id => id).ToList();

            Require(sampled.SequenceEqual(expectedIds), modeName, "before play, the world does not hold every card exactly once");
        }
    }

    private static void CheckRound(string modeName, IGameRules rules, int seed)
    {
        var random = new Random(seed);

        rules.BeginRound(seed);

        var players = new Player[4];
        for (int i = 0; i < players.Length; i++) players[i] = new Player(i);

        int hakem = seed % 4;
        Deck deck = rules.CreateDeck(seed);

        players[hakem].AddCards(deck.Deal(rules.InitialDealCount));
        foreach (DealStep step in rules.RemainingDealSteps)
        {
            players[(hakem + step.SeatOffsetFromHakem) % 4].AddCards(deck.Deal(step.CardCount));
        }

        // Only the Hakem's seat sees these; the other seats must place them as hidden cards.
        List<Card> kitty = deck.Deal(rules.KittySize);
        Suit trump = (Suit)random.Next(4);

        var simulator = new RoundSimulator(rules, players, hakem, trump, 0, 0, seed);
        var sampler = new WorldSampler(rules);
        var world = new Player[4];
        for (int i = 0; i < world.Length; i++) world[i] = new Player(i, string.Empty);
        var hidden = new List<Card>();

        while (!simulator.IsRoundOver)
        {
            int seat = simulator.CurrentTurn;
            var context = new BotContext
            {
                BotIndex = seat,
                HakemIndex = hakem,
                Hand = simulator.GetHand(seat),
                Trick = simulator.CurrentTrick,
                PlayHistory = simulator.PlayHistory,
                OwnDiscards = seat == hakem ? kitty : null,
                RandomRange = random.Next
            };

            sampler.Sample(context, world, hidden);
            CheckWorld(modeName, simulator, context, world, hidden, kitty);

            List<Card> playable = simulator.GetPlayableCards();
            simulator.PlayCard(playable[random.Next(playable.Count)]);
        }
    }

    private static void CheckWorld(
        string modeName,
        RoundSimulator simulator,
        BotContext context,
        Player[] world,
        List<Card> hidden,
        List<Card> kitty)
    {
        for (int seat = 0; seat < 4; seat++)
        {
            Require(world[seat].Hand.Count == simulator.GetHand(seat).Count, modeName, "seat " + seat + " has the wrong hand size");
        }

        Require(world[context.BotIndex].Hand.SequenceEqual(context.Hand), modeName, "the bot's own hand changed");

        // Together, the world's cards must be exactly what the bot cannot see, each once.
        List<int> sampled = world.SelectMany(player => player.Hand).Concat(hidden).Select(card => card.Id).OrderBy(id => id).ToList();
        IEnumerable<Card> real = Enumerable.Range(0, 4).SelectMany(seat => simulator.GetHand(seat));
        real = context.OwnDiscards != null ? real : real.Concat(kitty);
        List<int> expected = real.Select(card => card.Id).OrderBy(id => id).ToList();

        Require(sampled.SequenceEqual(expected), modeName, "the world does not hold exactly the unseen cards");

        for (int i = 0; i < context.PlayHistory.Count; i++)
        {
            TrickManager.PlayedCard played = context.PlayHistory[i];
            Suit lead = context.PlayHistory[i - i % 4].Card.Suit;
            if (played.Card.Suit == lead) continue;

            Require(world[played.PlayerIndex].Hand.All(card => card.Suit != lead), modeName, "a seat received a suit it showed it does not have");
        }
    }

    private static void Require(bool condition, string modeName, string message)
    {
        if (!condition) throw new InvalidOperationException(modeName + ": " + message);
    }
}
