using System;
using System.Collections.Generic;
using System.Linq;
using Hokm;

internal static class ShelemTests
{
    public static void Run()
    {
        TestDeal();
        TestAuction();
        TestPoints();
        TestScoring();
        TestModeSelection();
        TestDiscards();
        TestBotStrength();
    }

    private static void TestDeal()
    {
        var rules = new ShelemRules();
        Require(rules.RemainingDealSteps.Sum(step => step.CardCount) == 48, "48 cards are dealt");
        for (int seat = 0; seat < 4; seat++)
        {
            int cards = rules.RemainingDealSteps.Where(step => step.SeatOffsetFromHakem == seat).Sum(step => step.CardCount);
            Require(cards == 12, "every seat gets 12 cards");
        }

        Require(rules.KittySize == 4 && !rules.SupportsReDeal && rules.InitialDealCount == 0, "mode settings");
        Require(new HokmRules().KittySize == 0 && new TarneebRules().KittySize == 0, "other modes have no kitty");
    }

    private static void TestAuction()
    {
        var forced = new ShelemAuction(0, 4);
        Require(forced.CurrentBidder == 1, "first bidder follows the dealer");
        Require(forced.TryApply(1, 0) && forced.TryApply(2, 0) && forced.TryApply(3, 0) && !forced.CanPass, "three passes");
        Require(!forced.TryApply(0, 0) && !forced.TryApply(0, 103), "forced dealer cannot pass or leave the step");
        Require(forced.TryApply(0, 100) && forced.IsComplete && forced.WinnerIndex == 0, "forced bid wins");

        var contest = new ShelemAuction(3, 4);
        Require(contest.TryApply(0, 105) && contest.MinimumBid == 110, "next bid is one step higher");
        Require(!contest.TryApply(1, 105) && !contest.TryApply(1, 112) && contest.TryApply(1, 110), "step is enforced");
        Require(contest.TryApply(2, 0) && contest.TryApply(3, 0) && contest.TryApply(0, 0), "the rest pass");
        Require(contest.IsComplete && contest.WinnerIndex == 1 && contest.WinningBid == 110, "highest bidder wins");

        var maximum = new ShelemAuction(0, 4);
        Require(maximum.TryApply(1, 165) && maximum.IsComplete, "bid 165 ends the auction");

        var legal = new ShelemAuction(0, 4);
        for (int value = -5; value <= 200; value++)
        {
            bool expected = value == 0 || (value >= 100 && value <= 165 && value % 5 == 0);
            Require(legal.IsLegalBid(value) == expected, "IsLegalBid for " + value);
        }

        Require(legal.FirstBid + 13 * legal.BidStep == legal.MaximumBid, "the 14 buttons reach the highest bid");
    }

    private static void TestPoints()
    {
        var rules = new ShelemRules();
        int deckPoints = 0;
        foreach (Suit suit in Enum.GetValues(typeof(Suit)))
        {
            for (int rank = 2; rank <= 14; rank++) deckPoints += ShelemRules.GetCardPoints(new Card(suit, (Rank)rank));
        }

        Require(deckPoints == 100, "the deck holds 100 card points");

        var trick = new TrickManager(rules, Suit.Spades);
        trick.AddCard(0, new Card(Suit.Hearts, Rank.Ace));
        trick.AddCard(1, new Card(Suit.Hearts, Rank.Five));
        trick.AddCard(2, new Card(Suit.Hearts, Rank.Two));
        trick.AddCard(3, new Card(Suit.Hearts, Rank.Ten));
        Require(rules.GetTrickPoints(trick, 1) == 30, "trick points");

        Require(rules.GetDiscardPoints(new List<Card> { new Card(Suit.Clubs, Rank.Ten), new Card(Suit.Clubs, Rank.Two) }) == 15, "discard points");
        Require(new TarneebRules().GetTrickPoints(trick, 1) == 0 && new HokmRules().GetTrickPoints(trick, 1) == 0, "other modes count tricks only");
    }

    private static void TestScoring()
    {
        var rules = new ShelemRules();

        RoundScore made = rules.ScoreRound(new RoundContext(0, 8, 4, 0, 120, 130, 35));
        Require(made.WinningTeam == 0 && made.Team0Delta == 130 && made.Team1Delta == 35, "made bid");

        RoundScore failed = rules.ScoreRound(new RoundContext(0, 6, 6, 0, 120, 100, 65));
        Require(failed.WinningTeam == 1 && failed.Team0Delta == -120 && failed.Team1Delta == 65, "failed bid");

        RoundScore team1 = rules.ScoreRound(new RoundContext(1, 5, 7, 1, 100, 60, 105));
        Require(team1.WinningTeam == 1 && team1.Team0Delta == 60 && team1.Team1Delta == 105, "team 1 bid");

        Require(rules.TryGetMatchWinner(1165, 900, ShelemRules.MatchTargetScore, out int winner) && winner == 0, "target reached");
        Require(!rules.TryGetMatchWinner(1200, 1200, ShelemRules.MatchTargetScore, out _), "tie continues");
        Require(rules.GetRewardPoints(1165) == 1 && rules.GetRewardPoints(-100) == 0, "reward points");
        Require(rules.GetNextHakem(3, 0, 0, 4) == 0, "dealer rotates");
    }

    private static void TestModeSelection()
    {
        Require(GameModes.CreateRules("Shelem") is ShelemRules, "Shelem rules");
        Require(GameModes.CreateBotPolicy("Shelem") is ShelemBotPolicy, "Shelem bots");
        Require(GameModes.CreateRules("Tarneeb") is TarneebRules, "Tarneeb still works");
        Require(GameModes.CreateRules("Table_3") is HokmRules, "tables use Hokm");

        Require(GameModes.ResolveWinsNeeded("Shelem", 500, 1165) == 500, "the server sets the Shelem target");
        Require(GameModes.ResolveWinsNeeded("Shelem", 0, 1165) == 1165, "a missing Shelem target uses the fallback");
        Require(GameModes.ResolveWinsNeeded("Shelem", -5, 1165) == 1165, "an invalid Shelem target uses the fallback");
        Require(GameModes.ResolveWinsNeeded("Tarneeb", 500, 31) == 31, "the Tarneeb target stays on the client");
        Require(GameModes.ResolveWinsNeeded("Table_3", 9, 5) == 5, "Hokm table targets stay on the client");

        var rules = new ShelemRules();
        Require(rules.TryGetMatchWinner(500, 300, 500, out int winner) && winner == 0, "a lower target ends the match");
        Require(!rules.TryGetMatchWinner(499, 300, 500, out _), "the match continues below the target");
    }

    private static void TestDiscards()
    {
        var hand = new List<Card>
        {
            new Card(Suit.Spades, Rank.Ace), new Card(Suit.Spades, Rank.King), new Card(Suit.Spades, Rank.Nine),
            new Card(Suit.Spades, Rank.Eight), new Card(Suit.Spades, Rank.Seven), new Card(Suit.Spades, Rank.Six),
            new Card(Suit.Hearts, Rank.Ace), new Card(Suit.Hearts, Rank.Three),
            new Card(Suit.Clubs, Rank.Ten), new Card(Suit.Clubs, Rank.Two),
            new Card(Suit.Diamonds, Rank.Five), new Card(Suit.Diamonds, Rank.Four),
            new Card(Suit.Diamonds, Rank.Three), new Card(Suit.Diamonds, Rank.Two),
            new Card(Suit.Clubs, Rank.Three), new Card(Suit.Clubs, Rank.Four)
        };

        List<Card> discards = new ShelemBotPolicy().ChooseDiscards(new BotContext { Hand = hand }, 4);
        Require(discards.Count == 4 && discards.Distinct().Count() == 4, "four different discards");
        Require(discards.All(hand.Contains), "discards come from the hand");
        Require(discards.All(card => card.Suit != Suit.Spades && card.Rank != Rank.Ace), "the long suit and aces stay");
        Require(discards.Any(card => card.Rank == Rank.Ten) && discards.Any(card => card.Rank == Rank.Five), "loose points are banked");
    }

    private static void TestBotStrength()
    {
        const int matches = 200;
        int botWins = 0;
        long rounds = 0;
        long bidRounds = 0;
        long bidsMade = 0;

        for (int match = 0; match < matches; match++)
        {
            int botTeam = match % 2;
            var simulation = new Simulation(500000 + match * 613, match % 4, botTeam);
            if (simulation.Play() == botTeam) botWins++;
            rounds += simulation.Rounds;
            bidRounds += simulation.BotBidRounds;
            bidsMade += simulation.BotBidsMade;
        }

        double winRate = botWins * 100.0 / matches;
        double makeRate = bidRounds == 0 ? 0 : bidsMade * 100.0 / bidRounds;
        Console.WriteLine($"Shelem: bot team won {winRate:F1}% of {matches} matches against random play, average {rounds / (double)matches:F1} rounds, {makeRate:F0}% of its bids made.");
        Require(winRate >= 80, "Shelem bot must clearly beat random play");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Shelem test failed: " + message);
    }

    private sealed class Simulation
    {
        private const int PlayerCount = 4;

        private readonly IGameRules rules = new ShelemRules();
        private readonly IBotPolicy policy = new ShelemBotPolicy();
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> played = new List<Card>();
        private readonly Random random;
        private readonly int botTeam;
        private int dealer;
        private int currentHakem = -1;
        private int seed;

        public int Rounds { get; private set; }
        public int BotBidRounds { get; private set; }
        public int BotBidsMade { get; private set; }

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

                if (rules.TryGetMatchWinner(score0, score1, ShelemRules.MatchTargetScore, out int winner))
                {
                    return winner;
                }

                Require(Rounds < 500, "match must finish");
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

            Require(deck.Remaining == rules.KittySize, "the kitty stays in the deck");
            foreach (Player player in players) player.SortHand();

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

            players[hakem].AddCards(deck.Deal(rules.KittySize));
            players[hakem].SortHand();
            Require(players[hakem].Hand.Count == 16 && deck.Remaining == 0, "the bidder takes the kitty");

            List<Card> discards = IsBot(hakem)
                ? policy.ChooseDiscards(Context(hakem, null, null, default(Suit)), rules.KittySize)
                : players[hakem].Hand.OrderBy(card => random.Next()).Take(rules.KittySize).ToList();

            Require(discards.Count == rules.KittySize, "the bidder sets four cards aside");
            foreach (Card card in discards) Require(players[hakem].PlayCard(card), "discard must be in hand");
            foreach (Player player in players) Require(player.Hand.Count == 12, "every player holds 12 cards");

            int discardPoints = rules.GetDiscardPoints(discards);

            Suit trump = IsBot(hakem)
                ? (Suit)policy.ChooseTrump(Context(hakem, null, null, default(Suit)))
                : (Suit)rules.GetFallbackTrump(players[hakem].Hand);

            int tricks0 = 0, tricks1 = 0, points0 = 0, points1 = 0, turn = hakem, roundWinner;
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

                if (rules.TryGetRoundWinner(tricks0, tricks1, out roundWinner)) break;

                trick = new TrickManager(rules, trump);
                turn = winner;
            }

            Require(tricks0 + tricks1 == ShelemRules.TricksPerRound, "a round has 12 tricks");

            if (hakemTeam == 0) points0 += discardPoints; else points1 += discardPoints;
            Require(points0 + points1 == 165, "a round totals 165 points");

            RoundScore score = rules.ScoreRound(new RoundContext(roundWinner, tricks0, tricks1, hakemTeam, auction.WinningBid, points0, points1));
            score0 += score.Team0Delta;
            score1 += score.Team1Delta;

            if (hakemTeam == botTeam)
            {
                BotBidRounds++;
                if (score.WinningTeam == botTeam) BotBidsMade++;
            }

            dealer = rules.GetNextHakem(dealer, hakemTeam, score.WinningTeam, PlayerCount);
        }

        private bool IsBot(int playerIndex) => players[playerIndex].TeamIndex == botTeam;

        private int ChooseRandomBid(IAuction auction)
        {
            if (auction.CanPass && random.Next(100) < 70) return Auction.PassBid;
            return auction.MinimumBid;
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
