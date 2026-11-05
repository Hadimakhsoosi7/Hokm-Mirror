using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class CoupTests
{
    public static void Run()
    {
        TestRuleSwitches();
        TestOtherModesKeepTrump();
        TestModeSettings();
        TestFullMatches();
    }

    private static TrickManager Trick(IGameRules rules, Suit trump, params Card[] cards)
    {
        var trick = new TrickManager(rules, trump);
        for (int i = 0; i < cards.Length; i++) trick.AddCard(i, cards[i]);
        return trick;
    }

    private static void TestRuleSwitches()
    {
        var both = new CoupRules(true, true);
        var cutOnly = new CoupRules(true, false);
        var jackOnly = new CoupRules(false, true);
        var none = new CoupRules(false, false);

        Card[] cut =
        {
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Spades, Rank.Two),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };
        RequireCoup(both, Suit.Spades, cut, Suit.Hearts, "cut makes the led suit trump");
        RequireCoup(cutOnly, Suit.Spades, cut, Suit.Hearts, "cut rule alone");
        RequireNoCoup(jackOnly, Suit.Spades, cut, "cut rule is off");
        RequireNoCoup(none, Suit.Spades, cut, "both rules are off");

        Card[] jackWins =
        {
            new Card(Suit.Hearts, Rank.Jack), new Card(Suit.Hearts, Rank.Two),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };
        RequireCoup(both, Suit.Spades, jackWins, Suit.Hearts, "winning Jack makes its suit trump");
        RequireCoup(jackOnly, Suit.Spades, jackWins, Suit.Hearts, "Jack rule alone");
        RequireNoCoup(cutOnly, Suit.Spades, jackWins, "Jack rule is off");
        RequireNoCoup(none, Suit.Spades, jackWins, "both rules are off for the Jack");

        // A trump Jack that cuts: the Jack rule takes priority and trump stays.
        Card[] jackCut =
        {
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Spades, Rank.Jack),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };
        RequireNoCoup(both, Suit.Spades, jackCut, "Jack priority keeps its own suit");
        RequireCoup(cutOnly, Suit.Spades, jackCut, Suit.Hearts, "without the Jack rule it is a normal cut");

        Card[] plain =
        {
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Hearts, Rank.Two),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };
        RequireNoCoup(both, Suit.Spades, plain, "a plain trick keeps trump");

        Card[] trumpLed =
        {
            new Card(Suit.Spades, Rank.Ace), new Card(Suit.Spades, Rank.Two),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };
        RequireNoCoup(both, Suit.Spades, trumpLed, "trump led is not a cut");
    }

    private static void RequireCoup(IGameRules rules, Suit trump, Card[] cards, Suit expected, string message)
    {
        Require(rules.TryGetTrumpAfterTrick(Trick(rules, trump, cards), out Suit newTrump) && newTrump == expected, message);
    }

    private static void RequireNoCoup(IGameRules rules, Suit trump, Card[] cards, string message)
    {
        Require(!rules.TryGetTrumpAfterTrick(Trick(rules, trump, cards), out Suit newTrump) && newTrump == trump, message);
    }

    private static void TestOtherModesKeepTrump()
    {
        Card[] cards =
        {
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Spades, Rank.Jack),
            new Card(Suit.Hearts, Rank.Five), new Card(Suit.Hearts, Rank.Six)
        };

        foreach (IGameRules rules in new IGameRules[] { new HokmRules(), new TarneebRules(), new ShelemRules() })
        {
            RequireNoCoup(rules, Suit.Spades, cards, rules.GetType().Name + " never changes trump");
        }
    }

    private static void TestModeSettings()
    {
        Require(GameModes.CreateRules("Coup") is CoupRules, "Coup rules");
        Require(GameModes.CreateBotPolicy("Coup") is HokmBotPolicy, "Coup uses Hokm bots");
        Require(!new CoupRules().SupportsReDeal && new HokmRules().SupportsReDeal, "ReDeal is off only for Coup");
    }

    private static void TestFullMatches()
    {
        const int matches = 200;
        int botWins = 0;
        int coups = 0;

        for (int match = 0; match < matches; match++)
        {
            int botTeam = match % 2;
            var simulation = new Simulation(700000 + match * 613, match % 4, botTeam);
            if (simulation.Play() == botTeam) botWins++;
            coups += simulation.Coups;
        }

        Console.WriteLine($"Coup: bot team won {botWins * 100.0 / matches:F1}% of {matches} matches against random play, {coups} trump changes.");
        Require(coups > 0, "trump must change during play");
        Require(botWins * 100.0 / matches >= 60, "Hokm bots must still beat random play");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Coup test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly IGameRules rules = new CoupRules();
        private readonly IBotPolicy policy = new HokmBotPolicy();
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int hakem;
        private int seed;

        public int Coups { get; private set; }

        public Simulation(int seed, int hakem, int botTeam)
        {
            this.seed = seed;
            this.hakem = hakem;
            this.botTeam = botTeam;
            random = new Random(seed);
            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public int Play()
        {
            int score0 = 0, score1 = 0;

            for (int round = 0; round < 50; round++)
            {
                PlayRound(ref score0, ref score1);

                if (rules.TryGetMatchWinner(score0, score1, CoupRules.MatchWinsNeeded, out int winner)) return winner;
            }

            throw new InvalidOperationException("Coup test failed: match must finish");
        }

        private void PlayRound(ref int score0, ref int score1)
        {
            played.Clear();
            foreach (Player player in players) player.ClearHand();

            Deck deck = rules.CreateDeck(seed++);
            players[hakem].AddCards(deck.Deal(rules.InitialDealCount));
            Suit trump = (Suit)(IsBot(hakem) ? policy.ChooseTrump(Context(hakem, null, null, default(Suit))) : rules.GetFallbackTrump(players[hakem].Hand));

            foreach (DealStep step in rules.RemainingDealSteps)
            {
                players[(hakem + step.SeatOffsetFromHakem) % PlayerCount].AddCards(deck.Deal(step.CardCount));
            }

            foreach (Player player in players) player.SortHand();

            int tricks0 = 0, tricks1 = 0, turn = hakem, roundWinner;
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
                if (players[winner].TeamIndex == 0) tricks0++; else tricks1++;

                if (rules.TryGetTrumpAfterTrick(trick, out Suit newTrump))
                {
                    Require(newTrump != trump, "a coup changes the suit");
                    trump = newTrump;
                    Coups++;
                }

                if (rules.TryGetRoundWinner(tricks0, tricks1, out roundWinner)) break;

                trick = new TrickManager(rules, trump);
                Require(trick.TrumpSuit == trump, "the next trick uses the new trump");
                turn = winner;
            }

            int hakemTeam = players[hakem].TeamIndex;
            RoundScore score = rules.ScoreRound(new RoundContext(roundWinner, tricks0, tricks1, hakemTeam, 0));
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
