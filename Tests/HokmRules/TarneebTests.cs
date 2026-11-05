using System;
using System.Collections.Generic;
using Hokm;

internal static class TarneebTests
{
    public static void Run()
    {
        TestAuction();
        TestBidContract();
        TestScoring();
        TestMatchWinner();
        TestModeSelection();
        TestBotStrength();
    }

    private static void TestAuction()
    {
        // Dealer 0: bidding starts at seat 1 and the dealer bids last.
        var forced = new TarneebAuction(0, 4);
        Require(forced.CurrentBidder == 1, "first bidder follows the dealer");
        Require(forced.TryApply(1, 0) && forced.TryApply(2, 0) && forced.TryApply(3, 0), "three passes");
        Require(forced.CurrentBidder == 0 && !forced.CanPass, "dealer must bid after three passes");
        Require(!forced.TryApply(0, 0), "forced dealer cannot pass");
        Require(forced.TryApply(0, 7) && forced.IsComplete && forced.WinnerIndex == 0 && forced.WinningBid == 7, "forced bid wins");

        var contest = new TarneebAuction(3, 4);
        Require(!contest.TryApply(1, 7), "wrong bidder is rejected");
        Require(!contest.TryApply(0, 6), "bid below minimum is rejected");
        Require(contest.TryApply(0, 8), "seat 0 bids 8");
        Require(contest.MinimumBid == 9, "next bid must be higher");
        Require(!contest.TryApply(1, 8), "equal bid is rejected");
        Require(contest.TryApply(1, 9) && contest.TryApply(2, 0) && contest.TryApply(3, 0), "bid, pass, pass");
        Require(contest.CurrentBidder == 0 && !contest.IsComplete, "seat 0 can answer");
        Require(contest.TryApply(0, 0) && contest.IsComplete && contest.WinnerIndex == 1 && contest.WinningBid == 9, "seat 1 wins");

        var maximum = new TarneebAuction(0, 4);
        Require(maximum.TryApply(1, 13) && maximum.IsComplete && maximum.WinnerIndex == 1, "bid 13 ends the auction");
        Require(!maximum.TryApply(2, 0), "complete auction rejects bids");
    }

    private static void TestBidContract()
    {
        Require(Auction.PassBid == 0, "pass keeps its network value");

        var auction = new TarneebAuction(0, 4);
        Require(auction.FirstBid == 7 && auction.BidStep == 1, "the UI maps seven buttons to bids 7 to 13");
        Require(auction.FirstBid + 6 * auction.BidStep == auction.MaximumBid, "the last button is the highest bid");

        RequireLegalBidsMatchTryApply(new[] { 8 });
        RequireLegalBidsMatchTryApply(new[] { 0, 9, 0 });
        RequireLegalBidsMatchTryApply(new[] { 0, 0, 0 });
        RequireLegalBidsMatchTryApply(new[] { 13 });
    }

    // Replays the bids, then checks every value against a fresh copy of that state.
    private static void RequireLegalBidsMatchTryApply(int[] bids)
    {
        const int dealer = 0;
        var state = new TarneebAuction(dealer, 4);
        foreach (int bid in bids)
        {
            Require(state.TryApply(state.CurrentBidder, bid), "replayed bid is legal");
        }

        for (int value = -1; value <= 20; value++)
        {
            var copy = new TarneebAuction(dealer, 4);
            foreach (int bid in bids) copy.TryApply(copy.CurrentBidder, bid);

            bool expected = state.IsLegalBid(value);
            Require(copy.TryApply(copy.CurrentBidder, value) == expected, "IsLegalBid agrees with TryApply for " + value);
        }
    }

    private static void TestScoring()
    {
        var rules = new TarneebRules();

        RoundScore made = rules.ScoreRound(new RoundContext(0, 8, 5, 0, 7));
        Require(made.WinningTeam == 0 && made.Team0Delta == 8 && made.Team1Delta == 5, "made bid scores tricks");

        RoundScore failed = rules.ScoreRound(new RoundContext(1, 6, 7, 0, 8));
        Require(failed.WinningTeam == 1 && failed.Team0Delta == -8 && failed.Team1Delta == 7, "failed bid loses the bid");

        RoundScore failedTeam1 = rules.ScoreRound(new RoundContext(0, 7, 6, 1, 7));
        Require(failedTeam1.WinningTeam == 0 && failedTeam1.Team1Delta == -7 && failedTeam1.Team0Delta == 7, "team 1 failed bid");

        Require(!rules.TryGetRoundWinner(6, 6, out _), "round continues before trick 13");
        Require(rules.TryGetRoundWinner(7, 6, out int winner) && winner == 0, "round ends after trick 13");
        Require(rules.GetRewardPoints(35) == 1 && rules.GetRewardPoints(-4) == 0, "reward points stay small");
        Require(rules.GetNextHakem(3, 0, 0, 4) == 0, "dealer rotates every round");
    }

    private static void TestMatchWinner()
    {
        var rules = new TarneebRules();
        Require(!rules.TryGetMatchWinner(30, 12, 31, out _), "below target continues");
        Require(rules.TryGetMatchWinner(33, 31, 31, out int winner) && winner == 0, "higher score wins");
        Require(!rules.TryGetMatchWinner(32, 32, 31, out _), "tie continues");
    }

    private static void TestModeSelection()
    {
        Require(GameModes.CreateRules("Tarneeb") is TarneebRules, "Tarneeb rules");
        Require(GameModes.CreateRules("Table_1_v2") is HokmRules, "table mode uses Hokm");
        Require(GameModes.CreateRules("Friendly") is HokmRules, "friendly mode uses Hokm");
        Require(GameModes.CreateRules(null) is HokmRules, "missing mode uses Hokm");
        Require(GameModes.CreateBotPolicy("Tarneeb") is TarneebBotPolicy, "Tarneeb bots");
    }

    private static void TestBotStrength()
    {
        const int matches = 400;
        int botWins = 0;
        long rounds = 0;

        for (int match = 0; match < matches; match++)
        {
            // Bots always sit on one team and random legal players on the other.
            int botTeam = match % 2;
            var simulation = new Simulation(300000 + match * 613, match % 4, botTeam);
            if (simulation.Play() == botTeam) botWins++;
            rounds += simulation.Rounds;
        }

        double winRate = botWins * 100.0 / matches;
        Console.WriteLine($"Tarneeb: bot team won {winRate:F1}% of {matches} matches against random play, average {rounds / (double)matches:F1} rounds.");
        Require(winRate >= 80, "Tarneeb bot must clearly beat random play");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Tarneeb test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly IGameRules rules = new TarneebRules();
        private readonly IBotPolicy policy = new TarneebBotPolicy();
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int dealer;
        private int currentHakem = -1;
        private int seed;

        public int Rounds { get; private set; }

        public Simulation(int seed, int dealer, int botTeam)
        {
            this.seed = seed;
            this.dealer = dealer;
            this.botTeam = botTeam;
            random = new Random(seed);
            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public int Play()
        {
            int score0 = 0, score1 = 0;

            while (true)
            {
                PlayRound(ref score0, ref score1);

                if (rules.TryGetMatchWinner(score0, score1, TarneebRules.MatchTargetScore, out int winner))
                {
                    return winner;
                }

                Require(Rounds < 200, "match must finish");
            }
        }

        private void PlayRound(ref int score0, ref int score1)
        {
            Rounds++;
            played.Clear();
            foreach (Player player in players) player.ClearHand();

            Deck deck = rules.CreateDeck(seed++);
            foreach (DealStep step in rules.RemainingDealSteps)
            {
                players[(dealer + step.SeatOffsetFromHakem) % PlayerCount].AddCards(deck.Deal(step.CardCount));
            }

            Require(deck.Remaining == 0, "the whole deck must be dealt");
            foreach (Player player in players)
            {
                Require(player.Hand.Count == 13, "every player must hold 13 cards");
                player.SortHand();
            }

            IAuction auction = rules.CreateAuction(dealer, PlayerCount);
            while (!auction.IsComplete)
            {
                int bidder = auction.CurrentBidder;
                int bid = IsBot(bidder)
                    ? policy.ChooseBid(Context(bidder, null, null, default(Suit)), auction)
                    : ChooseRandomBid(auction);
                Require(auction.TryApply(bidder, bid), "bid must be legal");
            }

            int hakem = auction.WinnerIndex;
            currentHakem = hakem;
            int hakemTeam = players[hakem].TeamIndex;
            Suit trump = IsBot(hakem)
                ? (Suit)policy.ChooseTrump(Context(hakem, null, null, default(Suit)))
                : (Suit)rules.GetFallbackTrump(players[hakem].Hand);

            int tricks0 = 0, tricks1 = 0, turn = hakem, roundWinner;
            var trick = new TrickManager(rules, trump);

            while (true)
            {
                List<Card> playable = rules.GetPlayableCards(players[turn], trick);
                Card card = IsBot(turn)
                    ? policy.ChooseCard(Context(turn, playable, trick, trump))
                    : playable[random.Next(playable.Count)];

                Require(playable.Contains(card), "card must be playable");
                Require(players[turn].PlayCard(card), "card must be in hand");
                trick.AddCard(turn, card);
                played.Add(card);

                if (!trick.IsComplete)
                {
                    turn = (turn + 1) % PlayerCount;
                    continue;
                }

                int winner = trick.DetermineWinner();
                if (players[winner].TeamIndex == 0) tricks0++; else tricks1++;

                if (rules.TryGetRoundWinner(tricks0, tricks1, out roundWinner)) break;

                trick = new TrickManager(rules, trump);
                turn = winner;
            }

            Require(tricks0 + tricks1 == 13, "a round has 13 tricks");

            RoundScore score = rules.ScoreRound(new RoundContext(roundWinner, tricks0, tricks1, hakemTeam, auction.WinningBid));
            score0 += score.Team0Delta;
            score1 += score.Team1Delta;
            dealer = rules.GetNextHakem(dealer, hakemTeam, score.WinningTeam, PlayerCount);
        }

        private bool IsBot(int playerIndex) => players[playerIndex].TeamIndex == botTeam;

        private int ChooseRandomBid(IAuction auction)
        {
            if (auction.CanPass && random.Next(100) < 70) return Auction.PassBid;
            int bid = auction.MinimumBid;
            if (bid <= auction.MaximumBid) return bid;
            return Auction.PassBid;
        }

        private BotContext Context(int playerIndex, List<Card> playable, TrickManager trick, Suit trump)
        {
            return new BotContext
            {
                BotIndex = playerIndex,
                HakemIndex = currentHakem,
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
