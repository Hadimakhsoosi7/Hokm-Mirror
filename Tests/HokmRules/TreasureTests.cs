using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class TreasureTests
{
    public static void Run()
    {
        TestSpecialCards();
        TestTrickPoints();
        TestRoundEnd();
        TestScoring();
        TestModeSettings();
        TestOtherModesUnchanged();
        TestFullMatches();
    }

    private static void TestSpecialCards()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            var rules = new TreasureRules();
            rules.BeginRound(seed);

            Require(rules.StarCards.Count == 2 && !rules.StarCards[0].Equals(rules.StarCards[1]), "two different stars");
            Require(rules.BombCard != null && !rules.IsStar(rules.BombCard), "the bomb is not a star");
            Require(rules.GoldenTrick >= 3 && rules.GoldenTrick <= 7, "the golden trick is 3 to 7");

            var same = new TreasureRules();
            same.BeginRound(seed);
            Require(same.GetRoundStateHash() == rules.GetRoundStateHash(), "the same seed gives every client the same cards");
            Require(same.GetRoundStateHash() != 0, "the state is part of the desync hash");
        }

        var off = new TreasureRules(false, false, false);
        off.BeginRound(5);
        Require(off.StarCards.Count == 0 && off.BombCard == null && off.GoldenTrick == 0, "all switches off");

        var starsOnly = new TreasureRules(true, false, false);
        starsOnly.BeginRound(5);
        Require(starsOnly.StarCards.Count == 2 && starsOnly.BombCard == null && starsOnly.GoldenTrick == 0, "stars switch alone");

        var bombOnly = new TreasureRules(false, true, false);
        bombOnly.BeginRound(5);
        Require(bombOnly.StarCards.Count == 0 && bombOnly.BombCard != null && bombOnly.GoldenTrick == 0, "bomb switch alone");

        var goldenOnly = new TreasureRules(false, false, true);
        goldenOnly.BeginRound(5);
        Require(goldenOnly.StarCards.Count == 0 && goldenOnly.BombCard == null && goldenOnly.GoldenTrick >= 3, "golden switch alone");
    }

    private static List<Card> Others(TreasureRules rules, int count)
    {
        var cards = new List<Card>();
        for (int id = 0; id < 52 && cards.Count < count; id++)
        {
            Card card = Card.FromId(id);
            if (!rules.IsStar(card) && !rules.IsBomb(card)) cards.Add(card);
        }

        return cards;
    }

    private static TrickManager Trick(IGameRules rules, IEnumerable<Card> cards)
    {
        var trick = new TrickManager(rules, Suit.Spades);
        int player = 0;
        foreach (Card card in cards) trick.AddCard(player++, card);
        return trick;
    }

    private static void TestTrickPoints()
    {
        var rules = new TreasureRules();
        rules.BeginRound(7);
        int normal = rules.GoldenTrick == 1 ? 2 : 1;

        List<Card> plain = Others(rules, 4);
        Require(rules.GetTrickPoints(Trick(rules, plain), normal) == 1, "a plain trick is worth 1");
        Require(rules.GetTrickPoints(Trick(rules, plain), rules.GoldenTrick) == 3, "the golden trick adds 2");

        var withStar = new List<Card>(plain) { [0] = rules.StarCards[0] };
        Require(rules.GetTrickPoints(Trick(rules, withStar), normal) == 2, "a star adds 1");

        var twoStars = new List<Card>(withStar) { [1] = rules.StarCards[1] };
        Require(rules.GetTrickPoints(Trick(rules, twoStars), normal) == 3, "each star adds 1");

        var withBomb = new List<Card>(plain) { [0] = rules.BombCard };
        Require(rules.GetTrickPoints(Trick(rules, withBomb), normal) == -1, "the bomb makes it -1");
        Require(rules.GetTrickPoints(Trick(rules, withBomb), rules.GoldenTrick) == 1, "bomb and golden add up");

        var off = new TreasureRules(false, false, false);
        off.BeginRound(7);
        Require(off.GetTrickPoints(Trick(off, plain), 5) == 1, "with all switches off every trick is 1");
    }

    private static void TestRoundEnd()
    {
        var rules = new TreasureRules();
        int winner;

        Require(!rules.TryGetRoundWinnerByPoints(6, 3, 6, 3, 0, out _), "6 points does not end the round");
        Require(rules.TryGetRoundWinnerByPoints(5, 3, 7, 3, 1, out winner) && winner == 0, "team 0 reaches 7");
        Require(rules.TryGetRoundWinnerByPoints(3, 5, 3, 8, 0, out winner) && winner == 1, "team 1 passes 7");
        Require(!rules.TryGetRoundWinnerByPoints(7, 5, 6, 3, 0, out _), "7 tricks alone do not end the round");
        Require(rules.TryGetRoundWinnerByPoints(8, 5, 6, 3, 1, out winner) && winner == 0, "after 13 tricks the higher score wins");
        Require(rules.TryGetRoundWinnerByPoints(5, 8, 4, 4, 0, out winner) && winner == 1, "a tie goes against the Hakem team 0");
        Require(rules.TryGetRoundWinnerByPoints(5, 8, 4, 4, 1, out winner) && winner == 0, "a tie goes against the Hakem team 1");
        Require(rules.TryGetRoundWinnerByPoints(5, 8, -1, -2, 0, out winner) && winner == 0, "negative scores still compare");

        var hokm = new HokmRules();
        Require(hokm.TryGetRoundWinnerByPoints(7, 0, 0, 0, 0, out winner) && winner == 0, "Hokm still ends on 7 tricks");
        Require(!hokm.TryGetRoundWinnerByPoints(6, 6, 50, 50, 0, out _), "Hokm ignores points");
    }

    private static void TestScoring()
    {
        var rules = new TreasureRules();

        RoundScore normal = rules.ScoreRound(new RoundContext(0, 5, 2, 0, 0, 7, 2));
        Require(normal.WinningTeam == 0 && normal.Team0Delta == 1, "a normal round is worth 1");

        RoundScore kout = rules.ScoreRound(new RoundContext(0, 4, 0, 0, 0, 7, 0));
        Require(kout.Team0Delta == 2, "kout is worth 2");

        RoundScore hakemKout = rules.ScoreRound(new RoundContext(0, 4, 0, 1, 0, 7, 0));
        Require(hakemKout.Team0Delta == 3, "kout of the Hakem is worth 3");
    }

    private static void TestModeSettings()
    {
        Require(GameModes.CreateRules("Treasure") is TreasureRules, "Treasure rules");
        Require(GameModes.CreateBotPolicy("Treasure") is TreasureBotPolicy, "Treasure bots");
        Require(GameModes.ResolveWinsNeeded("Treasure", 5, 3) == 5, "the server sets the target");
        Require(!new TreasureRules().SupportsReDeal, "ReDeal is off");
    }

    private static void TestOtherModesUnchanged()
    {
        Card[] cards =
        {
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Hearts, Rank.Two),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };

        foreach (IGameRules rules in new IGameRules[] { new HokmRules(), new TarneebRules(), new CoupRules() })
        {
            rules.BeginRound(3);
            Require(rules.GetTrickPoints(Trick(rules, cards), 3) == 0, rules.GetType().Name + " has no trick points");
        }

        var shelem = new ShelemRules();
        Require(shelem.GetTrickPoints(Trick(shelem, cards), 3) == 20, "Shelem counts its cards and the trick");
        Require(shelem.GetTrickPoints(Trick(shelem, cards), 9) == 20, "Shelem points do not depend on the trick number");
    }

    private static void TestFullMatches()
    {
        const int matches = 200;
        int botWins = 0;
        long rounds = 0;

        for (int match = 0; match < matches; match++)
        {
            int botTeam = match % 2;
            var simulation = new Simulation(1100000 + match * 613, match % 4, botTeam);
            if (simulation.Play() == botTeam) botWins++;
            rounds += simulation.Rounds;
        }

        double winRate = botWins * 100.0 / matches;
        Console.WriteLine($"Treasure: bot team won {winRate:F1}% of {matches} matches against random play, average {rounds / (double)matches:F1} rounds.");
        Require(winRate >= 80, "the bot must clearly beat random play");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Treasure test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly TreasureRules rules = new TreasureRules();
        private readonly IBotPolicy policy;
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int hakem;
        private int seed;

        public int Rounds { get; private set; }

        public Simulation(int seed, int hakem, int botTeam)
        {
            this.seed = seed;
            this.hakem = hakem;
            this.botTeam = botTeam;
            policy = new TreasureBotPolicy(rules);
            random = new Random(seed);
            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public int Play()
        {
            int score0 = 0, score1 = 0;

            for (int round = 0; round < 60; round++)
            {
                PlayRound(ref score0, ref score1);

                if (rules.TryGetMatchWinner(score0, score1, TreasureRules.DefaultMatchWinsNeeded, out int winner)) return winner;
            }

            throw new InvalidOperationException("Treasure test failed: match must finish");
        }

        private void PlayRound(ref int score0, ref int score1)
        {
            Rounds++;
            played.Clear();
            foreach (Player player in players) player.ClearHand();

            int roundSeed = seed++;
            rules.BeginRound(roundSeed);

            Deck deck = rules.CreateDeck(roundSeed);
            players[hakem].AddCards(deck.Deal(rules.InitialDealCount));

            Suit trump = (Suit)(IsBot(hakem)
                ? policy.ChooseTrump(Context(hakem, null, null, default(Suit)))
                : rules.GetFallbackTrump(players[hakem].Hand));

            foreach (DealStep step in rules.RemainingDealSteps)
            {
                players[(hakem + step.SeatOffsetFromHakem) % PlayerCount].AddCards(deck.Deal(step.CardCount));
            }

            foreach (Player player in players) player.SortHand();

            int hakemTeam = players[hakem].TeamIndex;
            int tricks0 = 0, tricks1 = 0, points0 = 0, points1 = 0, tricks = 0, turn = hakem, roundWinner;
            var trick = new TrickManager(rules, trump);

            while (true)
            {
                List<Card> playable = rules.GetPlayableCards(players[turn], trick);
                Card card = IsBot(turn)
                    ? policy.ChooseCard(Context(turn, playable, trick, trump))
                    : playable[random.Next(playable.Count)];

                Require(playable.Contains(card) && players[turn].PlayCard(card), "card must be legal");
                trick.AddCard(turn, card);
                played.Add(card);

                if (!trick.IsComplete)
                {
                    turn = (turn + 1) % PlayerCount;
                    continue;
                }

                int winner = trick.DetermineWinner();
                int trickPoints = rules.GetTrickPoints(trick, tricks + 1);
                tricks++;

                if (players[winner].TeamIndex == 0)
                {
                    tricks0++;
                    points0 += trickPoints;
                }
                else
                {
                    tricks1++;
                    points1 += trickPoints;
                }

                if (rules.TryGetRoundWinnerByPoints(tricks0, tricks1, points0, points1, hakemTeam, out roundWinner)) break;

                Require(tricks < 13, "a round has at most 13 tricks");

                trick = new TrickManager(rules, trump);
                turn = winner;
            }

            RoundScore score = rules.ScoreRound(new RoundContext(roundWinner, tricks0, tricks1, hakemTeam, 0, points0, points1));
            Require(score.WinningTeam == roundWinner, "the points winner wins the round");
            score0 += score.Team0Delta;
            score1 += score.Team1Delta;
            hakem = rules.GetNextHakem(hakem, hakemTeam, score.WinningTeam, PlayerCount);
        }

        private bool IsBot(int playerIndex) => players[playerIndex].TeamIndex == botTeam;

        private BotContext Context(int playerIndex, List<Card> playable, TrickManager trick, Suit trump)
        {
            return new BotContext
            {
                Difficulty = BotDifficulty.Hard,
                BotIndex = playerIndex,
                HakemIndex = hakem,
                TrumpSuit = trump,
                Hand = players[playerIndex].Hand,
                Playable = playable,
                Trick = trick,
                PlayedCards = played,
                RandomRange = random.Next
            };
        }
    }
}
