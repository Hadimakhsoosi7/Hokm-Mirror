using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Hokm;

// Plays bots against each other and reports which one is stronger.
// Every pair of games uses the same seeds with the teams swapped, so neither bot gets better cards.
//
// Usage: Program [--pairs N] [--seed N] [--mode NAME] [--a BOT --b BOT]
// Bots:  searchN[c][i][m] (see CreatePolicy), generic, hard, medium, easy, random. Add a new candidate in CreatePolicy.
// Search options: --mismatch W (inference weight, default 0.5), --margin G (blunder margin, default 0.02),
//                 --maxms T (time limit per decision, default none).
internal static class Program
{
    private sealed class ArenaMode
    {
        public string Name;
        public int WinsNeeded;
        public Func<IGameRules> CreateRules;
    }

    // Rule switches and match lengths follow the live TablesData.
    private static readonly ArenaMode[] Modes =
    {
        new ArenaMode { Name = "Hokm", WinsNeeded = 3, CreateRules = () => new HokmRules() },
        new ArenaMode { Name = TarneebRules.ModeName, WinsNeeded = 31, CreateRules = () => new TarneebRules() },
        new ArenaMode { Name = ShelemRules.ModeName, WinsNeeded = 500, CreateRules = () => new ShelemRules() },
        new ArenaMode { Name = CoupRules.ModeName, WinsNeeded = CoupRules.MatchWinsNeeded, CreateRules = () => new CoupRules(true, false) },
        new ArenaMode { Name = UpsideRules.ModeName, WinsNeeded = 3, CreateRules = () => new UpsideRules(true, true, true) },
        new ArenaMode { Name = TreasureRules.ModeName, WinsNeeded = 3, CreateRules = () => new TreasureRules(true, true, true) },
        new ArenaMode { Name = ThunderRules.ModeName, WinsNeeded = 3, CreateRules = () => new ThunderRules(true, true) }
    };

    private static double inferenceMismatchWeight;
    private static double blunderMargin;
    private static int maxMilliseconds;

    private static int Main(string[] args)
    {
        inferenceMismatchWeight = ReadDouble(args, "--mismatch", 0.5);
        blunderMargin = ReadDouble(args, "--margin", 0.02);
        maxMilliseconds = ReadInt(args, "--maxms", 0);

        int pairs = ReadInt(args, "--pairs", 2000);
        int seed = ReadInt(args, "--seed", 1);
        string onlyMode = ReadText(args, "--mode", null);
        string botA = ReadText(args, "--a", null);
        string botB = ReadText(args, "--b", null);

        if ((botA == null) != (botB == null) && !args.Contains("--bench") && !args.Contains("--style") && !args.Contains("--regret"))
        {
            Console.WriteLine("Give both --a and --b, or neither.");
            return 2;
        }

        List<ArenaMode> modes = Modes
            .Where(mode => onlyMode == null || string.Equals(mode.Name, onlyMode, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (modes.Count == 0)
        {
            Console.WriteLine("Unknown mode: " + onlyMode);
            return 2;
        }

        CancelChecks.Run();

        foreach (ArenaMode mode in modes)
        {
            SimulatorChecks.Run(mode.Name, mode.CreateRules);
            WorldChecks.Run(mode.Name, mode.CreateRules);
        }

        if (args.Contains("--regret"))
        {
            RunRegret(modes, (botA ?? "hard,generic,search16m").Split(','), pairs, seed, ReadInt(args, "--judge", 200));
            return 0;
        }

        if (args.Contains("--style"))
        {
            RunStyle(modes, (botA ?? "hard,generic,search16").Split(','), pairs, seed);
            return 0;
        }

        if (args.Contains("--bench"))
        {
            RunBenchmark(modes, botA ?? "search30", pairs, seed);
            return 0;
        }

        Console.WriteLine($"{"Mode",-10}{"A",-13}{"B",-13}{"A win%",8}{"95% +-",8}{"Team0%",8}{"Rounds",8}{"Unfin.",8}{"ms/game",9}  Result");

        bool mirrorsAreFair = true;

        foreach (ArenaMode mode in modes)
        {
            if (botA != null)
            {
                mirrorsAreFair &= RunAndPrint(mode, botA, botB, pairs, seed);
                continue;
            }

            mirrorsAreFair &= RunAndPrint(mode, "hard", "hard", pairs, seed);
            mirrorsAreFair &= RunAndPrint(mode, "hard", "random", pairs, seed);
            mirrorsAreFair &= RunAndPrint(mode, "generic", "generic", pairs, seed);
            mirrorsAreFair &= RunAndPrint(mode, "generic", "random", pairs, seed);
            mirrorsAreFair &= RunAndPrint(mode, "generic", "hard", pairs, seed);
        }

        if (!mirrorsAreFair)
        {
            Console.WriteLine("FAILED: a bot against itself must score exactly 50%, so the arena favours a seat or a game is not repeatable.");
            return 1;
        }

        Console.WriteLine("PASSED: all actions were legal and any mirror match above scored exactly 50%.");
        return 0;
    }

    /// <summary>Each bot's regret per position in the trick, judged by a large search, in games against the generic bot.</summary>
    private static void RunRegret(List<ArenaMode> modes, string[] bots, int games, int seed, int judgeWorlds)
    {
        RegretStats.PrintHeader();

        foreach (ArenaMode mode in modes)
        {
            foreach (string bot in bots)
            {
                var all = new RegretStats(null, null, 0, 1);
                var gate = new object();

                Parallel.For(0, games, game =>
                {
                    IGameRules rules = mode.CreateRules();
                    var seats = new ArenaSeat[4];
                    var trackers = new List<RegretStats>();

                    for (int seat = 0; seat < seats.Length; seat++)
                    {
                        bool tracked = seat % 2 == game % 2;
                        seats[seat] = CreateSeat(tracked ? bot : "generic", mode, rules, unchecked(seed * 31 + game * 17 + seat));

                        if (tracked)
                        {
                            var judge = new SearchBotPolicy(
                                rules,
                                CreateGeneric(mode, rules),
                                new SearchSettings { WorldCount = judgeWorlds, SearchesBeforePlay = false, MinimumGain = 0 });

                            // Every third decision is judged, to keep the run short.
                            var tracker = new RegretStats(seats[seat].Policy, judge, unchecked(seed * 7 + game * 13 + seat), 3);
                            seats[seat].Policy = tracker;
                            trackers.Add(tracker);
                        }
                    }

                    new ArenaGame(rules, seats, mode.WinsNeeded, 100000 + ((seed + game) * 4099) % 899999, game % 4).Play();

                    lock (gate)
                    {
                        foreach (RegretStats tracker in trackers) all.Add(tracker);
                    }
                });

                all.Print(mode.Name, bot);
            }
        }
    }

    /// <summary>How often each bot throws a high card or wins with a higher card than needed, against the generic bot.</summary>
    private static void RunStyle(List<ArenaMode> modes, string[] bots, int games, int seed)
    {
        StyleStats.PrintHeader();

        foreach (ArenaMode mode in modes)
        {
            foreach (string bot in bots)
            {
                var all = new StyleStats(null, null);
                var gate = new object();

                Parallel.For(0, games, game =>
                {
                    IGameRules rules = mode.CreateRules();
                    var seats = new ArenaSeat[4];
                    var trackers = new List<StyleStats>();

                    for (int seat = 0; seat < seats.Length; seat++)
                    {
                        bool tracked = seat % 2 == game % 2;
                        seats[seat] = CreateSeat(tracked ? bot : "generic", mode, rules, unchecked(seed * 31 + game * 17 + seat));

                        if (tracked)
                        {
                            var tracker = new StyleStats(seats[seat].Policy, rules);
                            seats[seat].Policy = tracker;
                            trackers.Add(tracker);
                        }
                    }

                    new ArenaGame(rules, seats, mode.WinsNeeded, 100000 + ((seed + game) * 4099) % 899999, game % 4).Play();

                    lock (gate)
                    {
                        foreach (StyleStats tracker in trackers)
                        {
                            all.Sheds += tracker.Sheds;
                            all.HighSheds += tracker.HighSheds;
                            all.Wins += tracker.Wins;
                            all.HighWins += tracker.HighWins;
                            all.LastSeatWins += tracker.LastSeatWins;
                            all.LastSeatHighWins += tracker.LastSeatHighWins;
                        }
                    }
                });

                all.Print(mode.Name, bot);
            }
        }
    }

    /// <summary>The cost of one bot's card decisions on one thread, against the generic bot.</summary>
    private static void RunBenchmark(List<ArenaMode> modes, string bot, int games, int seed)
    {
        TimedPolicy.PrintHeader();

        foreach (ArenaMode mode in modes)
        {
            var timed = new List<TimedPolicy>();

            // The first games only warm up the JIT, which a phone's IL2CPP build does not have.
            for (int game = -5; game < games; game++)
            {
                IGameRules rules = mode.CreateRules();
                var seats = new ArenaSeat[4];

                for (int seat = 0; seat < seats.Length; seat++)
                {
                    seats[seat] = CreateSeat(seat % 2 == 0 ? bot : "generic", mode, rules, unchecked(seed * 31 + game * 17 + seat));
                }

                var timer = new TimedPolicy(seats[0].Policy);
                seats[0].Policy = timer;
                if (game >= 0) timed.Add(timer);

                new ArenaGame(rules, seats, mode.WinsNeeded, 100000 + ((seed + game + 5) * 4099) % 899999, (game + 5) % 4).Play();
            }

            var all = new TimedPolicy(null);
            foreach (TimedPolicy timer in timed)
            {
                all.Milliseconds.AddRange(timer.Milliseconds);
                all.AllocatedBytes.AddRange(timer.AllocatedBytes);
            }

            all.Print(mode.Name, bot);
        }
    }

    /// <summary>Returns false only when a mirror match breaks the fairness check.</summary>
    private static bool RunAndPrint(ArenaMode mode, string botA, string botB, int pairs, int seed)
    {
        var scores = new double[pairs];
        var team0Wins = new int[pairs];
        var rounds = new int[pairs];
        var unfinished = new int[pairs];

        var watch = Stopwatch.StartNew();

        Parallel.For(0, pairs, pair =>
        {
            // Stays inside the session's round seed range.
            int baseSeed = 100000 + (int)((seed * 7919L + pair * 4099L) % 899999);
            int firstHakem = pair % 4;

            ArenaGameResult aOnEvenSeats = PlayGame(mode, botA, botB, baseSeed, firstHakem);
            ArenaGameResult aOnOddSeats = PlayGame(mode, botB, botA, baseSeed, firstHakem);

            scores[pair] = (ScoreForTeam(aOnEvenSeats, 0) + ScoreForTeam(aOnOddSeats, 1)) / 2.0;
            team0Wins[pair] = (aOnEvenSeats.WinnerTeam == 0 ? 1 : 0) + (aOnOddSeats.WinnerTeam == 0 ? 1 : 0);
            rounds[pair] = aOnEvenSeats.Rounds + aOnOddSeats.Rounds;
            unfinished[pair] = (aOnEvenSeats.WinnerTeam < 0 ? 1 : 0) + (aOnOddSeats.WinnerTeam < 0 ? 1 : 0);
        });

        watch.Stop();

        int games = pairs * 2;
        double mean = scores.Average();
        double variance = pairs > 1 ? scores.Sum(score => (score - mean) * (score - mean)) / (pairs - 1) : 0;
        double margin = 1.96 * Math.Sqrt(variance / pairs);

        string result = mean - margin > 0.5 ? "A stronger" : mean + margin < 0.5 ? "B stronger" : "no clear difference";

        Console.WriteLine(
            $"{mode.Name,-10}{botA,-13}{botB,-13}{mean * 100,8:F1}{margin * 100,8:F1}" +
            $"{team0Wins.Sum() * 100.0 / games,8:F1}{(double)rounds.Sum() / games,8:F1}{unfinished.Sum(),8}" +
            $"{watch.Elapsed.TotalMilliseconds / games,9:F2}  {result}");

        return botA != botB || Math.Abs(mean - 0.5) < 1e-9;
    }

    private static double ScoreForTeam(ArenaGameResult result, int team)
    {
        if (result.WinnerTeam < 0) return 0.5;
        return result.WinnerTeam == team ? 1.0 : 0.0;
    }

    /// <param name="evenBot">Plays seats 0 and 2, which are team 0.</param>
    /// <param name="oddBot">Plays seats 1 and 3, which are team 1.</param>
    private static ArenaGameResult PlayGame(ArenaMode mode, string evenBot, string oddBot, int baseSeed, int firstHakem)
    {
        // Policies and rules hold per-round state, so every game gets new ones.
        IGameRules rules = mode.CreateRules();
        var seats = new ArenaSeat[4];

        for (int seat = 0; seat < seats.Length; seat++)
        {
            seats[seat] = CreateSeat(seat % 2 == 0 ? evenBot : oddBot, mode, rules, unchecked(baseSeed * 31 + seat));
        }

        return new ArenaGame(rules, seats, mode.WinsNeeded, baseSeed, firstHakem).Play();
    }

    private static ArenaSeat CreateSeat(string bot, ArenaMode mode, IGameRules rules, int randomSeed)
    {
        return new ArenaSeat
        {
            Policy = CreatePolicy(bot, mode, rules),
            Difficulty = ParseDifficulty(bot),
            Random = new Random(randomSeed)
        };
    }

    private static IBotPolicy CreatePolicy(string bot, ArenaMode mode, IGameRules rules)
    {
        // searchN[flags]: N worlds per decision. c = card play only, i = inference, m = blunder margin.
        // x = the same number of deals for a lead as for other cards (the setting before LeadWorldFactor).
        var match = System.Text.RegularExpressions.Regex.Match(bot, @"^search(\d+)([cimx]*)$");
        if (match.Success)
        {
            string flags = match.Groups[2].Value;
            var settings = new SearchSettings
            {
                WorldCount = int.Parse(match.Groups[1].Value),
                SearchesBeforePlay = !flags.Contains('c'),
                MismatchWeight = flags.Contains('i') ? inferenceMismatchWeight : 1.0,
                MinimumGain = flags.Contains('m') ? blunderMargin : 0.0,
                MaxMilliseconds = maxMilliseconds,
                LeadWorldFactor = flags.Contains('x') ? 1 : new SearchSettings().LeadWorldFactor
            };

            return new SearchBotPolicy(rules, CreateGeneric(mode, rules), settings);
        }

        switch (bot)
        {
            case "random":
                return new RandomBotPolicy();

            // Generic card play and trump; bids and set-aside cards stay with the mode's bot.
            case "generic":
                return CreateGeneric(mode, rules);

            // The bots of the live game. Only Hokm and Coup use the difficulty;
            // the other modes have one level, so medium and easy equal hard there.
            case "hard":
            case "medium":
            case "easy":
                return GameModes.CreateBotPolicy(mode.Name, rules);

            default:
                throw new ArgumentException("Unknown bot: " + bot);
        }
    }

    private static GenericBotPolicy CreateGeneric(ArenaMode mode, IGameRules rules)
    {
        return new GenericBotPolicy(rules, GameModes.CreateBotPolicy(mode.Name, rules));
    }

    private static BotDifficulty ParseDifficulty(string bot)
    {
        if (bot == "easy") return BotDifficulty.Easy;
        return bot == "medium" ? BotDifficulty.Medium : BotDifficulty.Hard;
    }

    private static double ReadDouble(string[] args, string name, double fallback)
    {
        string text = ReadText(args, name, null);
        return text == null ? fallback : double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static int ReadInt(string[] args, string name, int fallback)
    {
        string text = ReadText(args, name, null);
        return text == null ? fallback : int.Parse(text);
    }

    private static string ReadText(string[] args, string name, string fallback)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
    }
}
