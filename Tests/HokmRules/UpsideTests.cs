using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class UpsideTests
{
    public static void Run()
    {
        TestRevolution();
        TestSwitches();
        TestFlame();
        TestOtherModesUnchanged();
        TestModeSettings();
        TestFullMatches();
    }

    private static void TestRevolution()
    {
        var on = new UpsideRules(true, false, false);
        var off = new UpsideRules(false, false, false);
        Card two = new Card(Suit.Hearts, Rank.Two), ace = new Card(Suit.Hearts, Rank.Ace);
        Card trumpTwo = new Card(Suit.Spades, Rank.Two), trumpAce = new Card(Suit.Spades, Rank.Ace);

        Require(on.Beats(two, ace, Suit.Hearts, Suit.Spades), "2 beats Ace when reversed");
        Require(!on.Beats(ace, two, Suit.Hearts, Suit.Spades), "Ace loses to 2 when reversed");
        Require(on.Beats(trumpTwo, trumpAce, Suit.Hearts, Suit.Spades), "the order is reversed in trump too");
        Require(on.Beats(trumpAce, two, Suit.Hearts, Suit.Spades), "the weakest trump still beats other suits");
        Require(off.Beats(ace, two, Suit.Hearts, Suit.Spades), "the switch restores the normal order");

        var trick = new TrickManager(on, Suit.Spades);
        trick.AddCard(0, ace);
        trick.AddCard(1, trumpAce);
        Require(on.IsOverCut(trumpTwo, trick), "over-cutting follows the reversed order");
        Require(!new HokmRules().IsOverCut(trumpTwo, HokmTrick(ace, trumpAce)), "Hokm over-cutting keeps its order");
    }

    private static TrickManager HokmTrick(Card first, Card second)
    {
        var trick = new TrickManager(new HokmRules(), Suit.Spades);
        trick.AddCard(0, first);
        trick.AddCard(1, second);
        return trick;
    }

    private static void TestSwitches()
    {
        Require(new UpsideRules().HidesCardsUntilTrump, "blind Hakem is on by default");
        Require(!new UpsideRules(true, false, true).HidesCardsUntilTrump, "the blind Hakem switch");
        Require(!new UpsideRules().SupportsReDeal, "ReDeal is off");

        Player[] players = Deal(11);
        Require(new UpsideRules(true, true, false).GrantBonusCards(players, 0, 3, 5).Count == 0, "the flame switch");
    }

    private static Player[] Deal(int seed)
    {
        var players = new Player[4];
        var deck = new Deck(seed);
        for (int i = 0; i < 4; i++)
        {
            players[i] = new Player(i);
            players[i].AddCards(deck.Deal(13));
        }

        return players;
    }

    private static void TestFlame()
    {
        var rules = new UpsideRules(true, false, true);
        Player[] players = Deal(21);
        rules.BeginRound(0);

        Require(rules.GrantBonusCards(players, 1, 3, 9).Count == 0, "2 tricks behind is not enough");

        List<Card> granted = rules.GrantBonusCards(players, 0, 3, 9);
        Require(granted.Count == 2, "each player of the team gets one card");
        Require(players[0].HasCard(granted[0]) && players[2].HasCard(granted[1]), "team 0 receives them");
        Require(granted.All(rules.IsBonusCard), "the cards are marked");
        Require(rules.GetRoundStateHash() != 0, "flame state is part of the desync hash");

        Require(rules.GrantBonusCards(players, 0, 4, 10).Count == 0, "only once per round for a team");

        // Even the card that was weakest in its suit now beats the suit's natural best.
        Card flame = granted[0];
        Card rival = new Card(flame.Suit, flame.Rank == Rank.Two ? Rank.Three : Rank.Two);
        Require(rules.Beats(flame, rival, flame.Suit, flame.Suit == Suit.Spades ? Suit.Hearts : Suit.Spades), "flame is strongest of its suit");
        Require(!rules.Beats(flame, new Card(Suit.Clubs, Rank.Two), Suit.Clubs, Suit.Diamonds) || flame.Suit == Suit.Clubs || flame.Suit == Suit.Diamonds, "flame does not beat the led suit from another suit");

        var same = new UpsideRules(true, false, true);
        same.BeginRound(0);
        List<Card> again = same.GrantBonusCards(Deal(21), 0, 3, 9);
        Require(again.Select(c => c.Id).SequenceEqual(granted.Select(c => c.Id)), "the same seed gives every client the same cards");

        rules.BeginRound(0);
        Require(!rules.IsBonusCard(flame) && rules.GetRoundStateHash() != 0, "a new round clears the flame cards");
        Require(rules.GrantBonusCards(players, 3, 0, 12).Count == 2, "the other team and a new round can use it");
    }

    private static void TestOtherModesUnchanged()
    {
        Player[] players = Deal(31);
        foreach (IGameRules rules in new IGameRules[] { new HokmRules(), new TarneebRules(), new ShelemRules(), new CoupRules() })
        {
            Require(!rules.HidesCardsUntilTrump, rules.GetType().Name + " shows the cards");
            Require(rules.GrantBonusCards(players, 0, 7, 1).Count == 0, rules.GetType().Name + " has no bonus cards");
            Require(rules.GetRoundStateHash() == 0, rules.GetType().Name + " adds nothing to the hash");
        }
    }

    private static void TestModeSettings()
    {
        Require(GameModes.CreateRules("Upside") is UpsideRules, "Upside rules");
        Require(GameModes.CreateBotPolicy("Upside") is UpsideBotPolicy, "Upside bots");
        Require(GameModes.ResolveWinsNeeded("Upside", 5, 3) == 5, "the server sets the target");
        Require(GameModes.ResolveWinsNeeded("Upside", 0, 3) == 3, "a missing target uses the fallback");
    }

    private static void TestFullMatches()
    {
        foreach (bool revolution in new[] { true, false })
        {
            const int matches = 200;
            int botWins = 0;
            int flames = 0;

            for (int match = 0; match < matches; match++)
            {
                int botTeam = match % 2;
                var simulation = new Simulation(new UpsideRules(revolution, true, true), 900000 + match * 613, match % 4, botTeam);
                if (simulation.Play() == botTeam) botWins++;
                flames += simulation.FlameCards;
            }

            double winRate = botWins * 100.0 / matches;
            Console.WriteLine($"Upside (revolution {(revolution ? "on" : "off")}): bot team won {winRate:F1}% of {matches} matches against random play, {flames} flame cards.");
            Require(flames > 0, "flame cards must appear");
            Require(winRate >= 70, "the bot must clearly beat random play");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Upside test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly UpsideRules rules;
        private readonly IBotPolicy policy;
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int hakem;
        private int seed;

        public int FlameCards { get; private set; }

        public Simulation(UpsideRules rules, int seed, int hakem, int botTeam)
        {
            this.rules = rules;
            this.seed = seed;
            this.hakem = hakem;
            this.botTeam = botTeam;
            policy = new UpsideBotPolicy(rules);
            random = new Random(seed);
            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public int Play()
        {
            int score0 = 0, score1 = 0;

            for (int round = 0; round < 50; round++)
            {
                PlayRound(ref score0, ref score1);

                if (rules.TryGetMatchWinner(score0, score1, UpsideRules.DefaultMatchWinsNeeded, out int winner)) return winner;
            }

            throw new InvalidOperationException("Upside test failed: match must finish");
        }

        private void PlayRound(ref int score0, ref int score1)
        {
            played.Clear();
            rules.BeginRound(0);
            foreach (Player player in players) player.ClearHand();

            int roundSeed = seed++;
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

            int tricks0 = 0, tricks1 = 0, tricks = 0, turn = hakem, roundWinner;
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
                tricks++;

                FlameCards += rules.GrantBonusCards(players, tricks0, tricks1, unchecked(roundSeed * 31 + tricks)).Count;

                if (rules.TryGetRoundWinner(tricks0, tricks1, out roundWinner)) break;

                trick = new TrickManager(rules, trump);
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
