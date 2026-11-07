using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hokm;

// Reference test for the Hokm rules. Rule code is the real IGameRules implementation.
// The round flow mirrors HokmGameSession (IE_StartRound, IE_DealAndStartPlay,
// Net_PlayCard, IE_EndRound, GenerateDeterministicSeed, ComputeRoundStateHash).
// Refactors must keep golden.txt byte-identical.
internal static class Program
{
    private const int PlayerCount = 4;
    private static readonly IGameRules Rules = new HokmRules();

    private static int Main(string[] args)
    {
        string goldenPath = Path.Combine(FindProjectDirectory(), "golden.txt");
        string actual = GenerateReport();
        int botMatches = RunBotSmokeTest();
        Console.WriteLine("Bot smoke test: " + botMatches + " matches played with legal moves.");
        TarneebTests.Run();
        Console.WriteLine("Tarneeb tests passed.");
        ShelemTests.Run();
        Console.WriteLine("Shelem tests passed.");
        CoupTests.Run();
        Console.WriteLine("Coup tests passed.");
        UpsideTests.Run();
        Console.WriteLine("Upside tests passed.");
        TreasureTests.Run();
        Console.WriteLine("Treasure tests passed.");
        ThunderTests.Run();
        Console.WriteLine("Thunder tests passed.");
        LiarsTests.Run();
        Console.WriteLine("Liars tests passed.");

        if (args.Contains("--update"))
        {
            File.WriteAllText(goldenPath, actual, new UTF8Encoding(false));
            Console.WriteLine("Golden file written: " + CountLines(actual) + " lines.");
            return 0;
        }

        if (!File.Exists(goldenPath))
        {
            Console.WriteLine("FAILED: golden.txt is missing. Run with --update once.");
            return 1;
        }

        // Git may check golden.txt out with CRLF; the report always uses LF.
        string expected = File.ReadAllText(goldenPath).Replace("\r\n", "\n");
        if (expected == actual)
        {
            Console.WriteLine("PASSED: " + CountLines(actual) + " lines match golden.txt.");
            return 0;
        }

        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        for (int i = 0; i < Math.Max(expectedLines.Length, actualLines.Length); i++)
        {
            string left = i < expectedLines.Length ? expectedLines[i] : "<none>";
            string right = i < actualLines.Length ? actualLines[i] : "<none>";
            if (left == right) continue;

            Console.WriteLine("FAILED at line " + (i + 1));
            Console.WriteLine("expected: " + left);
            Console.WriteLine("actual:   " + right);
            break;
        }

        return 1;
    }

    private static string GenerateReport()
    {
        int[] winsNeededOptions = { 1, 3, 5, 7 };
        var report = new StringBuilder();

        for (int match = 0; match < 200; match++)
        {
            int winsNeeded = winsNeededOptions[match % winsNeededOptions.Length];
            int seed = 100000 + (match * 4099) % 899999;
            int firstHakem = match % PlayerCount;
            int redealsPerRound = match % 4;
            new MatchDriver(match, seed, firstHakem, winsNeeded, redealsPerRound, report, null).Run();
        }

        return report.ToString();
    }

    private static int RunBotSmokeTest()
    {
        const int matches = 300;
        var ignoredReport = new StringBuilder();

        for (int match = 0; match < matches; match++)
        {
            int seed = 200000 + (match * 7919) % 799999;
            BotDifficulty difficulty = (BotDifficulty)(match % 3);
            new MatchDriver(match, seed, match % PlayerCount, 3, 0, ignoredReport, difficulty).Run();
        }

        return matches;
    }

    private static string FindProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Run.ps1")))
        {
            directory = directory.Parent;
        }

        if (directory == null) throw new InvalidOperationException("Project directory not found.");
        return directory.FullName;
    }

    private static int CountLines(string text) => text.Count(character => character == '\n');

    private sealed class MatchDriver
    {
        private readonly int matchIndex;
        private readonly int winsNeeded;
        private readonly int redealsPerRound;
        private readonly StringBuilder report;
        private readonly System.Random botRandom;
        private readonly BotDifficulty? botDifficulty;
        private readonly IBotPolicy botPolicy = new HokmBotPolicy();
        private readonly Player[] players = new Player[PlayerCount];
        private readonly List<Card> playedCardsThisRound = new List<Card>();

        private readonly int initialBaseSeed;
        private int roundSeed;
        private int hakemIndex;
        private int currentHandInRound = 1;
        private int redealCountInCurrentHand;
        private int team0Tricks, team1Tricks, trickNumber;
        private int team0MatchScore, team1MatchScore;
        private Suit trumpSuit;
        private Deck deck;

        public MatchDriver(
            int matchIndex,
            int seed,
            int firstHakem,
            int winsNeeded,
            int redealsPerRound,
            StringBuilder report,
            BotDifficulty? botDifficulty)
        {
            this.matchIndex = matchIndex;
            this.winsNeeded = winsNeeded;
            this.redealsPerRound = redealsPerRound;
            this.report = report;
            this.botDifficulty = botDifficulty;
            botRandom = new System.Random(seed ^ 0x5F3759);
            initialBaseSeed = seed;
            roundSeed = seed;
            hakemIndex = firstHakem;

            for (int i = 0; i < PlayerCount; i++) players[i] = new Player(i);
        }

        public void Run()
        {
            while (true)
            {
                StartRound();
                while (redealCountInCurrentHand < redealsPerRound)
                {
                    redealCountInCurrentHand++;
                    roundSeed = GenerateDeterministicSeed();
                    StartRound();
                }

                trumpSuit = (Suit)ChooseTrump();
                DealRemaining();
                int winningTeam = PlayTricks();
                ScoreRound(winningTeam);

                if (Rules.TryGetMatchWinner(team0MatchScore, team1MatchScore, winsNeeded, out int winner))
                {
                    report.Append("match=").Append(matchIndex)
                        .Append(" winner=").Append(winner)
                        .Append(" final=").Append(team0MatchScore).Append('-').Append(team1MatchScore)
                        .Append('\n');
                    return;
                }

                currentHandInRound++;
                redealCountInCurrentHand = 0;
                roundSeed = GenerateDeterministicSeed();
            }
        }

        private void StartRound()
        {
            team0Tricks = team1Tricks = trickNumber = 0;
            playedCardsThisRound.Clear();
            foreach (Player player in players) player.ClearHand();

            deck = Rules.CreateDeck(roundSeed);
            players[hakemIndex].AddCards(deck.Deal(Rules.InitialDealCount));
            players[hakemIndex].SortHand();
        }

        private void DealRemaining()
        {
            foreach (DealStep step in Rules.RemainingDealSteps)
            {
                players[(hakemIndex + step.SeatOffsetFromHakem) % PlayerCount].AddCards(deck.Deal(step.CardCount));
            }

            foreach (Player player in players)
            {
                Require(player.Hand.Count == 13, "every player must hold 13 cards");
                player.SortHand();
            }

            Require(deck.Remaining == 0, "the whole deck must be dealt");
        }

        private int ChooseTrump()
        {
            if (!botDifficulty.HasValue) return Rules.GetFallbackTrump(players[hakemIndex].Hand);

            int suit = botPolicy.ChooseTrump(CreateBotContext(hakemIndex, null, null));
            Require(suit >= 0 && suit < 4, "bot must choose a valid trump");
            return suit;
        }

        private Card ChooseCard(int playerIndex, List<Card> playable, TrickManager trick)
        {
            if (!botDifficulty.HasValue) return playable[botRandom.Next(playable.Count)];

            Card card = botPolicy.ChooseCard(CreateBotContext(playerIndex, playable, trick));
            Require(playable.Contains(card), "bot must choose a playable card");
            return card;
        }

        private BotContext CreateBotContext(int playerIndex, List<Card> playable, TrickManager trick)
        {
            return new BotContext
            {
                Difficulty = botDifficulty.Value,
                BotIndex = playerIndex,
                HakemIndex = hakemIndex,
                TrumpSuit = trumpSuit,
                Hand = players[playerIndex].Hand,
                Playable = playable,
                Trick = trick,
                PlayedCards = playedCardsThisRound,
                RandomRange = botRandom.Next
            };
        }

        private int PlayTricks()
        {
            int turn = hakemIndex;
            var trick = new TrickManager(Rules, trumpSuit);

            while (true)
            {
                Player player = players[turn];
                List<Card> playable = Rules.GetPlayableCards(player, trick);
                Card card = ChooseCard(turn, playable, trick);

                Require(player.PlayCard(card), "played card must be in hand");
                trick.AddCard(turn, card);
                playedCardsThisRound.Add(card);

                if (!trick.IsComplete)
                {
                    turn = (turn + 1) % PlayerCount;
                    continue;
                }

                int winner = trick.DetermineWinner();
                if (players[winner].TeamIndex == 0) team0Tricks++; else team1Tricks++;
                trickNumber++;

                if (Rules.TryGetRoundWinner(team0Tricks, team1Tricks, out int winningTeam)) return winningTeam;

                trick = new TrickManager(Rules, trumpSuit);
                turn = winner;
            }
        }

        private void ScoreRound(int winningTeam)
        {
            int currentHakemTeam = players[hakemIndex].TeamIndex;
            RoundScore score = Rules.ScoreRound(new RoundContext(winningTeam, team0Tricks, team1Tricks, currentHakemTeam, 0));
            winningTeam = score.WinningTeam;

            team0MatchScore += score.Team0Delta;
            team1MatchScore += score.Team1Delta;

            hakemIndex = Rules.GetNextHakem(hakemIndex, currentHakemTeam, winningTeam, PlayerCount);

            report.Append("match=").Append(matchIndex)
                .Append(" hand=").Append(currentHandInRound)
                .Append(" redeals=").Append(redealCountInCurrentHand)
                .Append(" seed=").Append(roundSeed)
                .Append(" trump=").Append((int)trumpSuit)
                .Append(" tricks=").Append(team0Tricks).Append('-').Append(team1Tricks)
                .Append(" score=").Append(team0MatchScore).Append('-').Append(team1MatchScore)
                .Append(" nextHakem=").Append(hakemIndex)
                .Append(" hash=").Append(ComputeRoundStateHash().ToString("x8"))
                .Append('\n');
        }

        private int GenerateDeterministicSeed()
        {
            long calculatedSeed = (long)initialBaseSeed +
                                  (currentHandInRound * 789101L) +
                                  (redealCountInCurrentHand * 456787L);

            return Math.Abs((int)(calculatedSeed % 1000000));
        }

        private uint ComputeRoundStateHash()
        {
            uint hash = 2166136261;
            hash = HashValue(hash, currentHandInRound);
            hash = HashValue(hash, redealCountInCurrentHand);
            hash = HashValue(hash, roundSeed);
            hash = HashValue(hash, hakemIndex);
            hash = HashValue(hash, (int)trumpSuit);
            hash = HashValue(hash, trickNumber);
            hash = HashValue(hash, team0Tricks);
            hash = HashValue(hash, team1Tricks);
            hash = HashValue(hash, team0MatchScore);
            hash = HashValue(hash, team1MatchScore);

            foreach (Card card in playedCardsThisRound) hash = HashValue(hash, card.Id);

            foreach (Player player in players)
            {
                foreach (Card card in player.Hand) hash = HashValue(hash, card.Id);
            }

            return hash;
        }

        private static uint HashValue(uint hash, int value)
        {
            unchecked
            {
                for (int shift = 0; shift < 32; shift += 8)
                {
                    hash ^= (uint)((value >> shift) & 0xFF);
                    hash *= 16777619;
                }

                return hash;
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
