using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Decides by trying each option in many possible deals of the unseen cards and playing every deal
    /// to the end of the round with the rules of the mode and the generic bot. Every option faces the
    /// same deals, and the best average result wins. Cards, trump, bids and set-aside cards all work
    /// this way, so the policy has no mode-specific code.
    /// </summary>
    public sealed class SearchSettings
    {
        /// <summary>Possible deals tried per decision. More is stronger and slower, in direct proportion.</summary>
        public int WorldCount = 20;

        /// <summary>False leaves trump, bids and set-aside cards to the generic bot.</summary>
        public bool SearchesBeforePlay = true;

        /// <summary>
        /// Trump, bids and set-aside cards use this many times WorldCount. They come once per round and
        /// their options differ by little, so they need more deals than a card to beat the noise.
        /// </summary>
        public int BeforePlayWorldFactor = 5;

        /// <summary>
        /// Leading a trick uses this many times WorldCount. A lead has the most options, and the
        /// arena showed it was the weakest seat: with 3x the deals its clear mistakes halved.
        /// </summary>
        public int LeadWorldFactor = 3;

        /// <summary>
        /// Inference: a deal loses this factor of its weight for each past card another player would not
        /// have played in it, by the generic bot's judgement. 1 turns inference off.
        /// Off by default: in the arena 0.5 and 0.2 made the bot weaker, not stronger.
        /// </summary>
        public double MismatchWeight = 1.0;

        /// <summary>
        /// How much better, in parts of a match, a card must look before it replaces the generic bot's
        /// choice. Above 0 it keeps the bot from odd-looking plays that the search only slightly prefers.
        /// 0.02 cost no measurable strength in the arena.
        /// </summary>
        public double MinimumGain = 0.02;

        /// <summary>
        /// Time limit per decision in milliseconds; 0 means none. The search stops between deals, so it
        /// always tries at least one deal and may run a little over. Fewer deals mean a weaker choice.
        /// </summary>
        public int MaxMilliseconds;
    }

    /// <summary>One instance per thread: it keeps state while it decides. Cancel may be called from any thread.</summary>
    public sealed class SearchBotPolicy : IBotPolicy
    {
        private const int SeatCount = 4;
        private const int SuitCount = 4;

        // A small part of the result, only to separate rounds with the same score.
        private const double TrickTieBreak = 0.0001;

        private readonly IGameRules rules;
        private readonly GenericBotPolicy generic;
        private readonly WorldSampler sampler;
        private readonly int worldCount;
        private readonly int beforePlayWorldCount;
        private readonly int leadWorldCount;
        private readonly bool searchesBeforePlay;
        private readonly double mismatchWeight;
        private readonly double minimumGain;
        private readonly int maxMilliseconds;
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private volatile bool cancelled;

        public SearchBotPolicy(IGameRules rules, GenericBotPolicy generic, SearchSettings settings)
        {
            this.rules = rules;
            this.generic = generic;
            worldCount = settings.WorldCount;
            beforePlayWorldCount = settings.WorldCount * settings.BeforePlayWorldFactor;
            leadWorldCount = settings.WorldCount * settings.LeadWorldFactor;
            searchesBeforePlay = settings.SearchesBeforePlay;
            mismatchWeight = settings.MismatchWeight;
            minimumGain = settings.MinimumGain;
            maxMilliseconds = settings.MaxMilliseconds;
            sampler = new WorldSampler(rules);
        }

        /// <summary>Makes a running decision stop after its current deal and answer with what it has.</summary>
        public void Cancel() => cancelled = true;

        private void StartClock() => clock.Restart();

        /// <summary>True once the time is up or the decision was cancelled, after at least one deal.</summary>
        private bool MustStop(int dealsDone)
        {
            if (dealsDone == 0) return false;
            return cancelled || (maxMilliseconds > 0 && clock.ElapsedMilliseconds >= maxMilliseconds);
        }

        // ─── Card play ───

        public Card ChooseCard(BotContext context)
        {
            Card preferred = generic.ChooseCard(context);
            if (context.Playable.Count == 1) return preferred;

            List<Card> playable = GetCandidates(context);
            preferred = GetLowestInterchangeable(context, preferred);

            if (playable.Count == 1) return playable[0];

            double[] values = EvaluateCards(context, playable);

            // The generic choice stays unless another card is better by the required margin.
            int preferredIndex = playable.IndexOf(preferred);
            int best = PickBest(values, preferredIndex);
            bool gainIsEnough = values[best] - values[preferredIndex] > minimumGain;

            return gainIsEnough ? playable[best] : preferred;
        }

        /// <summary>
        /// The average result of each card over the sampled deals, in parts of a match.
        /// Public for measuring other bots' choices; a decision uses ChooseCard.
        /// </summary>
        public double[] EvaluateCards(BotContext context, List<Card> cards)
        {
            StartClock();
            var totals = new double[cards.Count];
            var world = CreatePlayers();
            var hiddenDiscards = new List<Card>(rules.KittySize);
            double totalWeight = 0;
            int deals = context.Trick.PlayedCards.Count == 0 ? leadWorldCount : worldCount;

            for (int w = 0; w < deals && !MustStop(w); w++)
            {
                sampler.Sample(context, world, hiddenDiscards);

                double weight = GetWorldWeight(context, world);
                totalWeight += weight;

                int worldSeed = context.RandomRange(0, int.MaxValue);
                int discardedPoints = rules.GetDiscardPoints(HasOwnDiscards(context) ? context.OwnDiscards : hiddenDiscards);

                for (int c = 0; c < cards.Count; c++)
                {
                    IGameRules simulationRules = rules.Clone();
                    var simulator = new RoundSimulator(simulationRules, CopyPlayers(world), context, discardedPoints, worldSeed);
                    simulator.PlayLegalCard(cards[c]);
                    PlayToEnd(simulator, simulationRules, context.HakemIndex);
                    totals[c] += weight * GetResult(context, simulator, simulator.GetRoundScore());
                }
            }

            for (int c = 0; c < cards.Count; c++) totals[c] /= totalWeight;
            return totals;
        }

        /// <summary>
        /// The playable cards minus those that do the same as a lower card of their suit: both lose the
        /// trick, or both take it as the last card, and both put the same points in it. Players read
        /// the higher card as a mistake, and with few deals the search would sometimes pick it by chance.
        /// A winner before the last seat is always kept, as only a higher one may hold against later cards.
        /// </summary>
        private List<Card> GetCandidates(BotContext context)
        {
            var candidates = new List<Card>(context.Playable.Count);

            foreach (Card card in context.Playable)
            {
                if (GetLowestInterchangeable(context, card) == card) candidates.Add(card);
            }

            return candidates;
        }

        /// <summary>Applies both rules until neither finds a lower card, so the result is always a candidate.</summary>
        private Card GetLowestInterchangeable(BotContext context, Card card)
        {
            for (int step = 0; step < 13; step++)
            {
                Card lower = generic.GetLowestTouchingCard(context, GetLowestEquivalent(context, card, context.Playable));
                if (lower == card) return card;
                card = lower;
            }

            return card;
        }

        /// <summary>The lowest card of the same suit that does exactly what this card does to the current trick.</summary>
        private Card GetLowestEquivalent(BotContext context, Card card, List<Card> cards)
        {
            TrickManager trick = context.Trick;
            if (trick.PlayedCards.Count == 0) return card;

            Card winning = trick.GetCurrentWinningCard();
            bool lastSeat = trick.PlayedCards.Count == SeatCount - 1;
            bool wins = rules.Beats(card, winning, trick.LeadSuit, trick.TrumpSuit);

            if (wins && !lastSeat) return card;

            int points = GetPointsWith(context, card);
            Card lowest = card;

            foreach (Card other in cards)
            {
                if (other.Suit != card.Suit || other == lowest) continue;
                if (!rules.Beats(lowest, other, card.Suit, trick.TrumpSuit)) continue;
                if (rules.Beats(other, winning, trick.LeadSuit, trick.TrumpSuit) != wins) continue;
                if (GetPointsWith(context, other) != points) continue;

                lowest = other;
            }

            return lowest;
        }

        /// <summary>The points of the current trick with this card added.</summary>
        private int GetPointsWith(BotContext context, Card card)
        {
            var probe = new TrickManager(rules, context.Trick.TrumpSuit);
            foreach (TrickManager.PlayedCard played in context.Trick.PlayedCards) probe.AddCard(played.PlayerIndex, played.Card);
            probe.AddCard(context.BotIndex, card);
            return rules.GetTrickPoints(probe, context.TrickNumber + 1);
        }

        /// <summary>
        /// How well this deal explains what the other players did: each of their past cards that the
        /// generic bot would not have played in this deal lowers the weight.
        /// </summary>
        private double GetWorldWeight(BotContext context, Player[] world)
        {
            if (mismatchWeight >= 1.0 || context.PlayHistory.Count == 0) return 1.0;

            // Rebuild the hands at the start of play by returning every played card to its seat.
            Player[] players = CopyPlayers(world);
            for (int i = 0; i < context.PlayHistory.Count; i++)
            {
                players[context.PlayHistory[i].PlayerIndex].AddCard(context.PlayHistory[i].Card);
            }

            // Rules that change during a round (Upside's flame cards) are already in their later
            // state here, so an early trick may be judged with them. That only blurs the weight.
            IGameRules simulationRules = rules.Clone();
            var simulator = new RoundSimulator(
                simulationRules, players, context.HakemIndex, context.RoundTrump, context.WinningBid, 0, 0);
            GenericBotPolicy judge = generic.WithRules(simulationRules);
            var judgeContext = new BotContext { HakemIndex = context.HakemIndex };

            double weight = 1.0;

            for (int i = 0; i < context.PlayHistory.Count; i++)
            {
                TrickManager.PlayedCard played = context.PlayHistory[i];

                // The replay no longer follows the real round, so it cannot tell the deals apart further.
                if (simulator.IsRoundOver || simulator.CurrentTurn != played.PlayerIndex) return weight;

                if (played.PlayerIndex != context.BotIndex)
                {
                    judgeContext.BotIndex = played.PlayerIndex;
                    judgeContext.TrumpSuit = simulator.TrumpSuit;
                    judgeContext.Hand = simulator.GetHand(played.PlayerIndex);
                    judgeContext.Playable = simulator.GetPlayableCardsReused();
                    judgeContext.Trick = simulator.CurrentTrick;
                    judgeContext.PlayedCards = simulator.PlayedCards;

                    if (judge.ChooseCard(judgeContext) != played.Card) weight *= mismatchWeight;
                }

                simulator.PlayLegalCard(played.Card);
            }

            return weight;
        }

        // ─── Trump ───

        public int ChooseTrump(BotContext context)
        {
            if (!searchesBeforePlay) return generic.ChooseTrump(context);

            // A blind Hakem has not seen its cards, so any suit is as good as another.
            if (rules.HidesCardsUntilTrump) return context.RandomRange(0, SuitCount);

            StartClock();
            var totals = new double[SuitCount];
            var world = CreatePlayers();
            var hiddenDiscards = new List<Card>(rules.KittySize);
            List<Card> setAside = HasOwnDiscards(context) ? new List<Card>(context.OwnDiscards) : null;

            for (int w = 0; w < beforePlayWorldCount && !MustStop(w); w++)
            {
                sampler.Sample(context, world, hiddenDiscards);
                int worldSeed = context.RandomRange(0, int.MaxValue);

                for (int suit = 0; suit < SuitCount; suit++)
                {
                    RoundSimulator simulator = PlayFromStart(
                        world, context.HakemIndex, (Suit)suit, context.WinningBid, setAside ?? hiddenDiscards, worldSeed);
                    totals[suit] += GetResult(context, simulator, simulator.GetRoundScore());
                }
            }

            return PickBest(totals, generic.ChooseTrump(context));
        }

        // ─── Set-aside cards ───

        public List<Card> ChooseDiscards(BotContext context, int count)
        {
            if (!searchesBeforePlay) return generic.ChooseDiscards(context, count);

            // One candidate per trump the bot may name; each keeps that suit.
            var candidates = new List<List<Card>>();
            for (int suit = 0; suit < SuitCount; suit++)
            {
                List<Card> candidate = GetDiscardsKeeping(context.Hand, count, (Suit)suit);
                if (!candidates.Exists(other => SameCards(other, candidate))) candidates.Add(candidate);
            }

            StartClock();
            var totals = new double[candidates.Count][];
            var world = CreatePlayers();
            var hiddenDiscards = new List<Card>();

            for (int c = 0; c < candidates.Count; c++) totals[c] = new double[SuitCount];

            for (int w = 0; w < beforePlayWorldCount && !MustStop(w); w++)
            {
                sampler.Sample(context, world, hiddenDiscards);
                int worldSeed = context.RandomRange(0, int.MaxValue);

                for (int c = 0; c < candidates.Count; c++)
                {
                    Player[] players = CopyPlayers(world);
                    foreach (Card card in candidates[c]) players[context.BotIndex].PlayCard(card);

                    AddResultPerTrump(context, players, context.HakemIndex, context.WinningBid, candidates[c], worldSeed, totals[c]);
                }
            }

            var candidateValues = new double[candidates.Count];
            for (int c = 0; c < candidates.Count; c++) candidateValues[c] = Max(totals[c]);

            return candidates[PickBest(candidateValues, 0)];
        }

        // ─── Bidding ───

        public int ChooseBid(BotContext context, IAuction auction)
        {
            if (!searchesBeforePlay) return generic.ChooseBid(context, auction);

            int minimumBid = auction.MinimumBid;
            if (minimumBid > auction.MaximumBid) return Auction.PassBid;

            // A higher bid only adds risk, so the choice is the lowest bid or a pass.
            StartClock();
            var totals = new double[SuitCount];
            var world = CreatePlayers();
            var hiddenDiscards = new List<Card>(rules.KittySize);

            for (int w = 0; w < beforePlayWorldCount && !MustStop(w); w++)
            {
                sampler.Sample(context, world, hiddenDiscards);
                int worldSeed = context.RandomRange(0, int.MaxValue);

                // In this world the bot wins the auction and takes the middle cards.
                Player[] players = CopyPlayers(world);
                List<Card> setAside = null;

                if (rules.KittySize > 0)
                {
                    players[context.BotIndex].AddCards(hiddenDiscards);
                    setAside = GetDiscardsKeeping(players[context.BotIndex].Hand, rules.KittySize, GetLongestSuit(players[context.BotIndex].Hand));
                    foreach (Card card in setAside) players[context.BotIndex].PlayCard(card);
                }

                AddResultPerTrump(context, players, context.BotIndex, minimumBid, setAside, worldSeed, totals);
            }

            // One trump for all worlds, as the bot will not know the other hands when it names it.
            // Passing is valued at 0: the round is then about as likely to go either way.
            bool bidPays = Max(totals) > 0;
            return bidPays || !auction.CanPass ? minimumBid : Auction.PassBid;
        }

        // ─── Simulation ───

        /// <summary>
        /// Adds this world's result for each trump. The caller picks one trump over all worlds: taking
        /// the best trump per world would assume the other hands are known, and overrate every hand.
        /// </summary>
        private void AddResultPerTrump(
            BotContext context,
            Player[] players,
            int hakemIndex,
            int winningBid,
            List<Card> setAside,
            int worldSeed,
            double[] totals)
        {
            for (int suit = 0; suit < SuitCount; suit++)
            {
                RoundSimulator simulator = PlayFromStart(players, hakemIndex, (Suit)suit, winningBid, setAside, worldSeed);
                totals[suit] += GetResult(context, simulator, simulator.GetRoundScore(winningBid));
            }
        }

        private static double Max(double[] values)
        {
            double best = values[0];
            for (int i = 1; i < values.Length; i++) if (values[i] > best) best = values[i];
            return best;
        }

        private RoundSimulator PlayFromStart(
            Player[] world,
            int hakemIndex,
            Suit trump,
            int winningBid,
            List<Card> setAside,
            int worldSeed)
        {
            IGameRules simulationRules = rules.Clone();
            int discardedPoints = setAside != null ? rules.GetDiscardPoints(setAside) : 0;

            var simulator = new RoundSimulator(
                simulationRules, CopyPlayers(world), hakemIndex, trump, winningBid, discardedPoints, worldSeed);

            PlayToEnd(simulator, simulationRules, hakemIndex);
            return simulator;
        }

        private void PlayToEnd(RoundSimulator simulator, IGameRules simulationRules, int hakemIndex)
        {
            GenericBotPolicy rollout = generic.WithRules(simulationRules);
            var rolloutContext = new BotContext { HakemIndex = hakemIndex };

            while (!simulator.IsRoundOver)
            {
                int turn = simulator.CurrentTurn;

                rolloutContext.BotIndex = turn;
                rolloutContext.TrumpSuit = simulator.TrumpSuit;
                rolloutContext.Hand = simulator.GetHand(turn);
                rolloutContext.Playable = simulator.GetPlayableCardsReused();
                rolloutContext.Trick = simulator.CurrentTrick;
                rolloutContext.PlayedCards = simulator.PlayedCards;

                simulator.PlayLegalCard(rollout.ChooseCard(rolloutContext));
            }
        }

        /// <summary>The round's result for the bot's team, in parts of a full match.</summary>
        private double GetResult(BotContext context, RoundSimulator simulator, RoundScore score)
        {
            int team = simulator.GetTeam(context.BotIndex);

            int myDelta = team == 0 ? score.Team0Delta : score.Team1Delta;
            int otherDelta = team == 0 ? score.Team1Delta : score.Team0Delta;
            int myTricks = team == 0 ? simulator.Team0Tricks : simulator.Team1Tricks;
            int otherTricks = team == 0 ? simulator.Team1Tricks : simulator.Team0Tricks;

            double result = (double)(myDelta - otherDelta) / System.Math.Max(1, context.WinsNeeded);

            if (rules.TryGetMatchWinner(
                    context.Team0MatchScore + score.Team0Delta,
                    context.Team1MatchScore + score.Team1Delta,
                    context.WinsNeeded,
                    out int matchWinner))
            {
                result += matchWinner == team ? 1.0 : -1.0;
            }

            return result + (myTricks - otherTricks) * TrickTieBreak;
        }

        // ─── Set-aside heuristics, used only to build candidates ───

        /// <summary>
        /// Keeps the given suit and the cards nobody can beat. Of the rest, cards worth points
        /// when set aside go first, then cards of short suits, then weak cards.
        /// </summary>
        private List<Card> GetDiscardsKeeping(List<Card> hand, int count, Suit keptSuit)
        {
            var suitCounts = new int[SuitCount];
            foreach (Card card in hand) suitCounts[(int)card.Suit]++;

            int noPoints = rules.GetDiscardPoints(new List<Card>());
            var ordered = new List<Card>(hand);

            ordered.Sort((a, b) =>
            {
                int aKeep = IsKept(a, hand, keptSuit) ? 1 : 0;
                int bKeep = IsKept(b, hand, keptSuit) ? 1 : 0;
                if (aKeep != bKeep) return aKeep - bKeep;

                int aPoints = rules.GetDiscardPoints(new List<Card> { a }) - noPoints;
                int bPoints = rules.GetDiscardPoints(new List<Card> { b }) - noPoints;
                if (aPoints != bPoints) return bPoints - aPoints;

                int length = suitCounts[(int)a.Suit] - suitCounts[(int)b.Suit];
                if (length != 0) return length;

                int strength = CountStronger(b, hand, keptSuit) - CountStronger(a, hand, keptSuit);
                return strength != 0 ? strength : a.Id - b.Id;
            });

            return ordered.GetRange(0, count);
        }

        private bool IsKept(Card card, List<Card> hand, Suit keptSuit)
        {
            return card.Suit == keptSuit || CountStronger(card, hand, keptSuit) == 0;
        }

        /// <summary>Cards of the same suit, outside this hand, that beat this card.</summary>
        private int CountStronger(Card card, List<Card> hand, Suit trump)
        {
            int count = 0;
            int firstId = (int)card.Suit * 13;

            for (int id = firstId; id < firstId + 13; id++)
            {
                Card other = Card.FromId(id);
                if (id != card.Id && !hand.Contains(other) && rules.Beats(other, card, card.Suit, trump)) count++;
            }

            return count;
        }

        private static Suit GetLongestSuit(List<Card> hand)
        {
            var counts = new int[SuitCount];
            foreach (Card card in hand) counts[(int)card.Suit]++;

            int best = 0;
            for (int suit = 1; suit < SuitCount; suit++)
            {
                if (counts[suit] > counts[best]) best = suit;
            }

            return (Suit)best;
        }

        // ─── Helpers ───

        private static int PickBest(double[] totals, int preferred)
        {
            int best = preferred;

            for (int i = 0; i < totals.Length; i++)
            {
                if (totals[i] > totals[best]) best = i;
            }

            return best;
        }

        private static bool HasOwnDiscards(BotContext context) => context.OwnDiscards != null && context.OwnDiscards.Count > 0;

        private static bool SameCards(List<Card> a, List<Card> b) => a.Count == b.Count && a.TrueForAll(b.Contains);

        private static Player[] CreatePlayers()
        {
            var players = new Player[SeatCount];
            for (int seat = 0; seat < SeatCount; seat++) players[seat] = new Player(seat, string.Empty);
            return players;
        }

        private static Player[] CopyPlayers(Player[] source)
        {
            Player[] players = CreatePlayers();
            for (int seat = 0; seat < SeatCount; seat++) players[seat].AddCards(source[seat].Hand);
            return players;
        }
    }
}
