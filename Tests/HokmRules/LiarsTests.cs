using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class LiarsTests
{
    public static void Run()
    {
        TestSettings();
        TestDeal();
        TestLegalPlays();
        TestTruthAndLie();
        TestJokerIsTruth();
        TestGunChances();
        TestDepletedSkipAndForcedCall();
        TestDevil();
        TestDeterminism();
        TestFullMatches();
    }

    private static void TestSettings()
    {
        var basic = new LiarsSettings();
        Require(basic.DeckSize == 20 && basic.HandSize == 5 && basic.ChamberCount == 6, "the base table has 20 cards, 5 per hand and 6 chambers");
        Require(new LiarsSettings(true).DeckSize == 21, "the devil card adds one card");
        Require(new LiarsSettings(false, 0, 5).HandSize == 4, "the hand shrinks when the deck is too small");
        Require(new LiarsSettings(false, 9, 5, 99).JokerCount == 4, "jokers are capped");
        Require(new LiarsSettings(false, 2, 5, 99).ChamberCount == LiarsSettings.MaxChambers, "chambers are capped");

        var settings = new LiarsSettings(true, 2);
        Require(LiarsGame.GetCardType(0, settings) == LiarsCardType.King, "id 0 is a king");
        Require(LiarsGame.GetCardType(6, settings) == LiarsCardType.Queen, "id 6 is a queen");
        Require(LiarsGame.GetCardType(12, settings) == LiarsCardType.Ace, "id 12 is an ace");
        Require(LiarsGame.GetCardType(18, settings) == LiarsCardType.Joker, "id 18 is a joker");
        Require(LiarsGame.GetCardType(20, settings) == LiarsCardType.Devil, "the last id is the devil");
    }

    private static void TestDeal()
    {
        var game = NewGame(new LiarsSettings(true));
        game.StartRound(11, 2);
        var all = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            Require(game.GetHand(i).Count == 5, "every living player gets 5 cards");
            all.AddRange(game.GetHand(i));
        }

        Require(all.Distinct().Count() == 20 && all.All(game.IsValidCardId), "dealt cards are different and valid");
        Require(game.CurrentTurn == 2 && game.Target != LiarsCardType.Joker && game.Target != LiarsCardType.Devil, "the starter plays first; the target is K, Q or A");
        Require(!game.CanCallLiar(2), "nobody can call before the first play");

        var targets = new HashSet<LiarsCardType>();
        for (int seed = 0; seed < 60; seed++)
        {
            game.StartRound(seed, 0);
            targets.Add(game.Target);
        }

        Require(targets.Count == 3, "all three targets appear");
    }

    private static void TestLegalPlays()
    {
        var game = NewGame(new LiarsSettings(true));
        game.StartRound(5, 0);
        var hand = game.GetHand(0).ToList();
        int other = game.GetHand(1)[0];

        Require(!game.IsLegalPlay(0, new List<int>()), "at least one card");
        Require(!game.IsLegalPlay(0, hand.Take(4).ToList()), "at most three cards");
        Require(!game.IsLegalPlay(0, new List<int> { hand[0], hand[0] }), "no repeated card");
        Require(!game.IsLegalPlay(0, new List<int> { other }), "only own cards");
        Require(!game.IsLegalPlay(1, new List<int> { other }), "only on own turn");
        Require(game.IsLegalPlay(0, hand.Take(3).ToList()) || hand.Take(3).Any(c => game.GetCardType(c) == LiarsCardType.Devil), "three own cards are legal");

        // Find a deal where a player holds the devil card.
        for (int seed = 0; seed < 200; seed++)
        {
            game.StartRound(seed, 0);
            List<int> h = game.GetHand(0).ToList();
            int devil = h.FindIndex(c => game.GetCardType(c) == LiarsCardType.Devil);
            if (devil < 0) continue;

            int another = h.First(c => c != h[devil]);
            Require(!game.IsLegalPlay(0, new List<int> { h[devil], another }), "the devil card cannot join other cards");
            Require(game.IsLegalPlay(0, new List<int> { h[devil] }), "the devil card alone is legal");
            return;
        }

        throw new InvalidOperationException("Liars test failed: no deal with the devil card in hand");
    }

    private static void TestTruthAndLie()
    {
        // Truth: the challenger pulls the trigger.
        var game = FindRound(new LiarsSettings(), g => g.GetHand(0).Any(c => g.GetCardType(c) == g.Target));
        int truthCard = game.GetHand(0).First(c => game.GetCardType(c) == game.Target);
        Require(game.TryPlay(0, new List<int> { truthCard }), "play one true card");
        Require(game.CurrentTurn == 1 && game.CanCallLiar(1), "only the next player may answer");
        Require(!game.CanCallLiar(2), "a later player may not call");

        LiarsShowdown truth = game.CallLiar(1);
        Require(!truth.WasLie && truth.Shots.Count == 1 && truth.Shots[0].PlayerIndex == 1, "a wrong call shoots the challenger");
        Require(truth.NextStarter == (truth.Shots[0].Died ? 2 : 1), "the loser starts the next round");

        // Lie: the liar pulls the trigger.
        game = FindRound(new LiarsSettings(), g => g.GetHand(0).Any(c => !g.IsTruthfulCard(c)));
        int lieCard = game.GetHand(0).First(c => !game.IsTruthfulCard(c));
        game.TryPlay(0, new List<int> { lieCard });
        LiarsShowdown lie = game.CallLiar(1);
        Require(lie.WasLie && lie.Shots.Count == 1 && lie.Shots[0].PlayerIndex == 0, "a caught lie shoots the liar");
        Require(lie.RevealedCards.SequenceEqual(new[] { lieCard }), "the played cards are revealed");
        Require(game.Phase == LiarsPhase.Showdown && game.CurrentTurn == -1, "the round ends at the call");

        // Playing instead of calling hands the right to answer to the next player.
        game = FindRound(new LiarsSettings(), g => true);
        game.TryPlay(0, new List<int> { game.GetHand(0)[0] });
        game.TryPlay(1, new List<int> { game.GetHand(1)[0] });
        Require(game.LastPlayer == 1 && game.CurrentTurn == 2 && game.CanCallLiar(2), "the next player answers only the last play");
        Require(game.PileCount == 2, "the pile counts every card");
    }

    private static void TestJokerIsTruth()
    {
        var game = FindRound(new LiarsSettings(), g => g.GetHand(0).Any(c => g.GetCardType(c) == LiarsCardType.Joker));
        int joker = game.GetHand(0).First(c => game.GetCardType(c) == LiarsCardType.Joker);
        game.TryPlay(0, new List<int> { joker });
        Require(!game.CallLiar(1).WasLie, "a joker is never a lie");

        game = FindRound(new LiarsSettings(), g =>
            g.GetHand(0).Any(c => g.GetCardType(c) == LiarsCardType.Joker) && g.GetHand(0).Any(c => !g.IsTruthfulCard(c)));
        joker = game.GetHand(0).First(c => game.GetCardType(c) == LiarsCardType.Joker);
        int lie = game.GetHand(0).First(c => !game.IsTruthfulCard(c));
        game.TryPlay(0, new List<int> { joker, lie });
        Require(game.CallLiar(1).WasLie, "one wrong card makes the whole play a lie");
    }

    private static void TestGunChances()
    {
        for (int chambers = 2; chambers <= 8; chambers++)
        {
            var deathAt = new int[chambers];
            for (int seed = 0; seed < 3000; seed++)
            {
                var game = new LiarsGame(new LiarsSettings(false, 2, 5, chambers));
                game.StartMatch(seed);
                int pulls = 0;
                while (game.IsAlive(0) && pulls <= chambers)
                {
                    pulls++;
                    LieAndGetCaught(game, seed * 31 + pulls);
                }

                Require(!game.IsAlive(0), "the gun always fires by the last chamber");
                Require(pulls <= chambers, "a player survives at most chambers - 1 pulls");
                deathAt[pulls - 1]++;
            }

            // The bullet chamber is uniform, so every pull number dies about equally often.
            foreach (int count in deathAt)
            {
                Require(Math.Abs(count - 3000 / chambers) < 3000 / chambers / 3, "the bullet position is uniform for " + chambers + " chambers");
            }
        }

        var gunGame = NewGame(new LiarsSettings());
        Require(gunGame.ChambersLeft(0) == 6, "a fresh gun has 6 chambers");
    }

    private static void TestDepletedSkipAndForcedCall()
    {
        // Small hands make players run out quickly.
        var settings = new LiarsSettings(false, 2, 1);
        var game = NewGame(settings);
        game.StartRound(3, 0);

        game.TryPlay(0, new List<int> { game.GetHand(0)[0] });
        Require(game.GetHand(0).Count == 0 && game.CurrentTurn == 1, "player 0 is depleted");
        game.TryPlay(1, new List<int> { game.GetHand(1)[0] });
        game.TryPlay(2, new List<int> { game.GetHand(2)[0] });
        Require(game.CurrentTurn == 3, "player 3 answers");
        Require(game.IsForcedCall && !game.CanPlay(3), "the only player with cards must call");
        Require(game.CallLiar(3).AccusedIndex == 2, "the forced call targets the last play");

        // A depleted player is skipped.
        settings = new LiarsSettings(false, 2, 2);
        game = NewGame(settings);
        game.StartRound(9, 0);
        game.TryPlay(0, game.GetHand(0).ToList());
        game.TryPlay(1, new List<int> { game.GetHand(1)[0] });
        game.TryPlay(2, new List<int> { game.GetHand(2)[0] });
        game.TryPlay(3, new List<int> { game.GetHand(3)[0] });
        Require(game.CurrentTurn == 1, "the depleted player 0 is skipped");
        Require(!game.IsForcedCall, "two players still hold cards");
    }

    private static void TestDevil()
    {
        var settings = new LiarsSettings(true);
        int devilId = settings.DeckSize - 1;
        for (int seed = 0; seed < 300; seed++)
        {
            var game = new LiarsGame(settings);
            game.StartMatch(seed);
            game.StartRound(seed, 0);
            if (!game.GetHand(0).Contains(devilId)) continue;

            game.TryPlay(0, new List<int> { devilId });
            LiarsShowdown result = game.CallLiar(1);
            Require(result.DevilTriggered && !result.WasLie, "the devil card alone is the truth");
            Require(result.Shots.Select(s => s.PlayerIndex).SequenceEqual(new[] { 1, 2, 3 }), "everyone but the devil's owner shoots, challenger first");
            Require(game.IsAlive(0), "the devil's owner is safe");

            // A lie with no devil card only hurts the liar.
            game = new LiarsGame(settings);
            game.StartMatch(seed);
            game = FindRound(settings, g => g.GetHand(0).Any(c => !g.IsTruthfulCard(c)));
            int lie = game.GetHand(0).First(c => !game.IsTruthfulCard(c));
            game.TryPlay(0, new List<int> { lie });
            Require(game.CallLiar(1).Shots.Count == 1, "a normal lie still shoots once");
            return;
        }

        throw new InvalidOperationException("Liars test failed: no deal with the devil card for player 0");
    }

    private static void TestDeterminism()
    {
        Require(PlayMatch(42, new LiarsSettings(true)) == PlayMatch(42, new LiarsSettings(true)), "the same seeds give the same match");
        Require(PlayMatch(42, new LiarsSettings(true)) != PlayMatch(43, new LiarsSettings(true)), "different seeds give different matches");
    }

    private static void TestFullMatches()
    {
        var winners = new int[4];
        foreach (bool devil in new[] { false, true })
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var game = new LiarsGame(new LiarsSettings(devil));
                int hash = PlayMatch(seed, game);
                Require(hash != 0 && game.Phase == LiarsPhase.MatchOver, "every match ends");
                Require(game.AliveCount == 1 && game.IsAlive(game.Winner), "the last living player wins");
                winners[game.Winner]++;
            }
        }

        Require(winners.All(w => w > 100), "every seat can win");
    }

    // ══ Helpers ══

    private static int PlayMatch(int seed, LiarsSettings settings) => PlayMatch(seed, new LiarsGame(settings));

    private static int PlayMatch(int seed, LiarsGame game)
    {
        var random = new Random(seed);
        Func<int, int, int> range = (min, max) => random.Next(min, max);
        game.StartMatch(seed);
        int starter = seed % 4;
        int round = 0;

        while (game.Phase != LiarsPhase.MatchOver)
        {
            if (++round > 200) throw new InvalidOperationException("Liars test failed: the match never ends");
            game.StartRound(seed * 1000 + round, starter);

            int steps = 0;
            while (game.Phase == LiarsPhase.Playing)
            {
                if (++steps > 100) throw new InvalidOperationException("Liars test failed: the round never ends");
                int turn = game.CurrentTurn;
                var difficulty = (BotDifficulty)(turn % 3);
                LiarsBotDecision decision = LiarsBotPolicy.Decide(game, turn, difficulty, range);

                if (decision.CallLiar)
                {
                    Require(game.CallLiar(turn) != null, "the bot only calls when allowed");
                }
                else
                {
                    Require(game.TryPlay(turn, decision.Cards), "the bot only makes legal plays");
                }
            }

            if (game.LastShowdown != null && game.LastShowdown.NextStarter >= 0)
            {
                starter = game.LastShowdown.NextStarter;
                Require(game.IsAlive(starter), "the next starter is alive");
            }
        }

        return game.GetStateHash();
    }

    private static void LieAndGetCaught(LiarsGame game, int seed)
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            game.StartRound(seed + attempt * 7919, 0);
            int lie = game.GetHand(0).FirstOrDefault(c => !game.IsTruthfulCard(c));
            if (!game.GetHand(0).Any(c => !game.IsTruthfulCard(c))) continue;

            game.TryPlay(0, new List<int> { lie });
            game.CallLiar(game.CurrentTurn);
            return;
        }

        throw new InvalidOperationException("Liars test failed: no deal with a lie");
    }

    private static LiarsGame NewGame(LiarsSettings settings)
    {
        var game = new LiarsGame(settings);
        game.StartMatch(1);
        return game;
    }

    private static LiarsGame FindRound(LiarsSettings settings, Func<LiarsGame, bool> condition)
    {
        for (int seed = 0; seed < 500; seed++)
        {
            var game = NewGame(settings);
            game.StartRound(seed, 0);
            if (condition(game)) return game;
        }

        throw new InvalidOperationException("Liars test failed: no matching deal");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Liars test failed: " + message);
    }
}
