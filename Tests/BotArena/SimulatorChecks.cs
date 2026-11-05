using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

/// <summary>
/// Proves that a cloned simulation is independent of its source: playing a clone differently must
/// not change the source, and a clone played the same way must reach the same result.
/// </summary>
internal static class SimulatorChecks
{
    private const int RoundsPerMode = 300;

    public static void Run(string modeName, Func<IGameRules> createRules)
    {
        for (int round = 0; round < RoundsPerMode; round++)
        {
            CheckRound(modeName, createRules(), 100000 + round * 37);
        }
    }

    private static void CheckRound(string modeName, IGameRules rules, int seed)
    {
        var random = new Random(seed);
        RoundSimulator source = CreateRound(rules, seed, random);

        // Clone at a different point of each round, including before bonus cards and trump changes.
        int cloneAfter = random.Next(0, 30);
        for (int i = 0; i < cloneAfter && !source.IsRoundOver; i++)
        {
            PlayRandomCard(source, random);
        }

        if (source.IsRoundOver) return;

        RoundSimulator sameMoves = source.Clone();
        RoundSimulator otherMoves = source.Clone();
        string before = Describe(source);

        var otherRandom = new Random(seed + 1);
        while (!otherMoves.IsRoundOver) PlayRandomCard(otherMoves, otherRandom);

        Require(Describe(source) == before, modeName, "playing a clone changed its source");
        Require(sameMoves.TrumpSuit == source.TrumpSuit, modeName, "a clone has another trump");

        var moves = new Random(seed + 2);
        while (!source.IsRoundOver)
        {
            List<Card> sourcePlayable = source.GetPlayableCards();
            List<Card> clonePlayable = sameMoves.GetPlayableCards();
            Require(sourcePlayable.SequenceEqual(clonePlayable), modeName, "a clone has other playable cards");
            Require(source.CurrentTurn == sameMoves.CurrentTurn, modeName, "a clone has another turn");

            Card card = sourcePlayable[moves.Next(sourcePlayable.Count)];
            source.PlayCard(card);
            sameMoves.PlayCard(card);
        }

        Require(sameMoves.IsRoundOver, modeName, "a clone did not finish with its source");

        RoundScore a = source.GetRoundScore();
        RoundScore b = sameMoves.GetRoundScore();
        Require(
            a.WinningTeam == b.WinningTeam && a.Team0Delta == b.Team0Delta && a.Team1Delta == b.Team1Delta,
            modeName,
            "a clone scored differently");
    }

    private static RoundSimulator CreateRound(IGameRules rules, int seed, Random random)
    {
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

        int bid = 0;
        int discarded = 0;

        IAuction auction = rules.CreateAuction(hakem, 4);
        if (auction != null) bid = auction.FirstBid;

        if (rules.KittySize > 0)
        {
            List<Card> kitty = deck.Deal(rules.KittySize);
            discarded = rules.GetDiscardPoints(kitty);
        }

        return new RoundSimulator(rules, players, hakem, (Suit)random.Next(4), bid, discarded, seed);
    }

    private static void PlayRandomCard(RoundSimulator simulator, Random random)
    {
        List<Card> playable = simulator.GetPlayableCards();
        simulator.PlayCard(playable[random.Next(playable.Count)]);
    }

    private static string Describe(RoundSimulator simulator)
    {
        string played = string.Join(",", simulator.PlayedCards.Select(card => card.Id));
        string playable = string.Join(",", simulator.GetPlayableCards().Select(card => card.Id));
        return $"{simulator.RulesStateHash}|{simulator.TrumpSuit}|{simulator.CurrentTurn}|{simulator.Team0Tricks}|{simulator.Team1Tricks}|" +
               $"{simulator.TrickNumber}|{simulator.CurrentTrick.PlayedCards.Count}|{played}|{playable}";
    }

    private static void Require(bool condition, string modeName, string message)
    {
        if (!condition) throw new InvalidOperationException(modeName + ": " + message);
    }
}
