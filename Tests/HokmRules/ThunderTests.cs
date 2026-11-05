using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class ThunderTests
{
    public static void Run()
    {
        TestDeck();
        TestDeal();
        TestPoints();
        TestRoundEnd();
        TestSwitches();
        TestModeSettings();
        TestFullMatches();
    }

    private static void TestDeck()
    {
        Deck deck = new ThunderRules().CreateDeck(5);
        List<Card> cards = deck.Deal(100);
        Require(cards.Count == 40 && cards.Distinct().Count() == 40, "the deck has 40 different cards");
        Require(cards.All(card => card.Rank >= Rank.Five), "2, 3 and 4 are removed");

        Require(new ThunderRules(false, true).CreateDeck(5).Remaining == 52, "the full deck without the ten-card rule");

        List<int> oldOrder = new Deck(77).Deal(52).Select(card => card.Id).ToList();
        List<int> newOrder = new Deck(77, 2).Deal(52).Select(card => card.Id).ToList();
        Require(oldOrder.SequenceEqual(newOrder), "the normal deck keeps its shuffle");

        Deck reset = new ThunderRules().CreateDeck(5);
        reset.Reset(9);
        Require(reset.Remaining == 40, "a reset keeps the short deck");
    }

    private static void TestDeal()
    {
        var rules = new ThunderRules();
        Require(rules.InitialDealCount == 5, "the Hakem sees 5 cards");

        var counts = new int[4];
        counts[0] = rules.InitialDealCount;
        foreach (DealStep step in rules.RemainingDealSteps) counts[step.SeatOffsetFromHakem] += step.CardCount;
        Require(counts.All(count => count == 10), "every player gets 10 cards");

        var full = new ThunderRules(false, true);
        var fullCounts = new int[4];
        fullCounts[0] = full.InitialDealCount;
        foreach (DealStep step in full.RemainingDealSteps) fullCounts[step.SeatOffsetFromHakem] += step.CardCount;
        Require(fullCounts.All(count => count == 13), "the full deck gives 13 cards");
    }

    private static TrickManager Trick(IGameRules rules, params Card[] cards)
    {
        var trick = new TrickManager(rules, Suit.Spades);
        for (int i = 0; i < cards.Length; i++) trick.AddCard(i, cards[i]);
        return trick;
    }

    private static void TestPoints()
    {
        var rules = new ThunderRules();
        Card[] plain = { new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Hearts, Rank.Six), new Card(Suit.Hearts, Rank.Seven), new Card(Suit.Hearts, Rank.Eight) };
        Card[] oneTen = { new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Hearts, Rank.Ten), new Card(Suit.Hearts, Rank.Seven), new Card(Suit.Hearts, Rank.Eight) };
        Card[] twoTens = { new Card(Suit.Hearts, Rank.Ten), new Card(Suit.Spades, Rank.Ten), new Card(Suit.Hearts, Rank.Seven), new Card(Suit.Hearts, Rank.Eight) };

        Require(rules.GetTrickPoints(Trick(rules, plain), 1) == 1, "a plain trick is worth 1");
        Require(rules.GetTrickPoints(Trick(rules, oneTen), 1) == 2, "a 10 adds 1");
        Require(rules.GetTrickPoints(Trick(rules, twoTens), 1) == 2, "two tens still add only 1");

        var noSpeed = new ThunderRules(true, false);
        Require(noSpeed.GetTrickPoints(Trick(noSpeed, oneTen), 1) == 1, "no bonus without the speed rule");
    }

    private static void TestRoundEnd()
    {
        var rules = new ThunderRules();
        int winner;

        Require(!rules.TryGetRoundWinnerByPoints(5, 2, 5, 2, 0, out _), "5 points does not end the round");
        Require(rules.TryGetRoundWinnerByPoints(4, 2, 6, 2, 1, out winner) && winner == 0, "the target is 6");
        Require(rules.TryGetRoundWinnerByPoints(5, 5, 5, 5, 1, out winner) && winner == 0, "after 10 tricks a tie goes against the Hakem");

        var full = new ThunderRules(false, false);
        Require(!full.TryGetRoundWinnerByPoints(6, 3, 6, 3, 0, out _), "the full deck target is 7");
        Require(full.TryGetRoundWinnerByPoints(7, 3, 7, 3, 0, out winner) && winner == 0, "7 points ends the full deck round");
        Require(!full.TryGetRoundWinnerByPoints(5, 5, 5, 5, 0, out _), "the full deck plays past 10 tricks");
    }

    private static void TestSwitches()
    {
        Require(new ThunderRules().PlayCardSeconds == 6f, "6 seconds per card");
        Require(new ThunderRules(true, false).PlayCardSeconds == 0f, "the normal timer without the speed rule");
        Require(new HokmRules().PlayCardSeconds == 0f && new TreasureRules().PlayCardSeconds == 0f, "other modes keep the normal timer");
        Require(new HokmRules().CreateDeck(1).Remaining == 52 && new ShelemRules().CreateDeck(1).Remaining == 52, "other modes keep the full deck");
        Require(new ThunderRules().GetRoundStateHash() != 0, "round points are part of the desync hash");
    }

    private static void TestModeSettings()
    {
        Require(GameModes.CreateRules("Thunder") is ThunderRules, "Thunder rules");
        Require(GameModes.CreateBotPolicy("Thunder") is ThunderBotPolicy, "Thunder bots");
        Require(GameModes.ResolveWinsNeeded("Thunder", 5, 3) == 5, "the server sets the target");
        Require(!new ThunderRules().SupportsReDeal, "ReDeal is off");
    }

    private static void TestFullMatches()
    {
        const int matches = 200;
        int botWins = 0;

        for (int match = 0; match < matches; match++)
        {
            int botTeam = match % 2;
            if (new Simulation(1300000 + match * 613, match % 4, botTeam).Play() == botTeam) botWins++;
        }

        double winRate = botWins * 100.0 / matches;
        Console.WriteLine($"Thunder: bot team won {winRate:F1}% of {matches} matches against random play.");
        Require(winRate >= 80, "the bot must clearly beat random play");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Thunder test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly ThunderRules rules = new ThunderRules();
        private readonly IBotPolicy policy;
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int hakem;
        private int seed;

        public Simulation(int seed, int hakem, int botTeam)
        {
            this.seed = seed;
            this.hakem = hakem;
            this.botTeam = botTeam;
            policy = new ThunderBotPolicy(rules);
            random = new Random(seed);
            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public int Play()
        {
            int score0 = 0, score1 = 0;

            for (int round = 0; round < 60; round++)
            {
                PlayRound(ref score0, ref score1);

                if (rules.TryGetMatchWinner(score0, score1, ThunderRules.DefaultMatchWinsNeeded, out int winner)) return winner;
            }

            throw new InvalidOperationException("Thunder test failed: match must finish");
        }

        private void PlayRound(ref int score0, ref int score1)
        {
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

            Require(deck.Remaining == 0, "the whole short deck is dealt");
            foreach (Player player in players)
            {
                Require(player.Hand.Count == 10, "every player holds 10 cards");
                player.SortHand();
            }

            int hakemTeam = players[hakem].TeamIndex;
            int tricks0 = 0, tricks1 = 0, points0 = 0, points1 = 0, turn = hakem, roundWinner;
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
                int trickPoints = rules.GetTrickPoints(trick, tricks0 + tricks1 + 1);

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

                Require(tricks0 + tricks1 < 10, "a round has at most 10 tricks");

                trick = new TrickManager(rules, trump);
                turn = winner;
            }

            RoundScore score = rules.ScoreRound(new RoundContext(roundWinner, tricks0, tricks1, hakemTeam, 0, points0, points1));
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
