using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Card play and trump choice for every mode, with no mode-specific code: card order comes from
    /// IGameRules.Beats and card values from IGameRules.GetTrickPoints, so reversed ranks, flame cards,
    /// stars, the bomb, the golden trick, Shelem points and Thunder tens are all seen the same way.
    /// Bids and set-aside cards still come from another policy.
    /// </summary>
    public sealed class GenericBotPolicy : IBotPolicy
    {
        private const int SuitCount = 4;
        private const int DeckSize = 52;
        private const int SeatCount = 4;
        private const int RanksPerSuit = 13;

        private readonly IGameRules rules;
        private readonly IBotPolicy auctionPolicy;
        private readonly bool[] inDeck;
        private View reusableView;

        public GenericBotPolicy(IGameRules rules, IBotPolicy auctionPolicy)
        {
            this.rules = rules;
            this.auctionPolicy = auctionPolicy;

            inDeck = new bool[DeckSize];

            Deck deck = rules.CreateDeck(0);
            for (Card card = deck.DealOne(); card != null; card = deck.DealOne())
            {
                inDeck[card.Id] = true;
            }
        }

        private GenericBotPolicy(GenericBotPolicy source, IGameRules rules)
        {
            this.rules = rules;
            auctionPolicy = source.auctionPolicy;
            inDeck = source.inDeck;
        }

        /// <summary>The same bot judging cards with a simulation's own copy of the rules.</summary>
        public GenericBotPolicy WithRules(IGameRules simulationRules) => new GenericBotPolicy(this, simulationRules);

        public int ChooseBid(BotContext context, IAuction auction) => auctionPolicy.ChooseBid(context, auction);

        public List<Card> ChooseDiscards(BotContext context, int count) => auctionPolicy.ChooseDiscards(context, count);

        public int ChooseTrump(BotContext context)
        {
            if (rules.HidesCardsUntilTrump) return context.RandomRange(0, SuitCount);

            int bestSuit = 0;
            float bestScore = float.MinValue;

            for (int suit = 0; suit < SuitCount; suit++)
            {
                float score = 0f;

                foreach (Card card in context.Hand)
                {
                    if ((int)card.Suit != suit) continue;

                    score += 1f;

                    int aboveCard = CountStrongerInDeck(card, card.Suit);
                    if (aboveCard == 0) score += 2f;
                    else if (aboveCard == 1) score += 1.5f;
                    else if (aboveCard == 2) score += 1f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestSuit = suit;
                }
            }

            return bestSuit;
        }

        /// <summary>Not thread-safe: each thread needs its own instance (WithRules makes one).</summary>
        public Card ChooseCard(BotContext context)
        {
            if (reusableView == null) reusableView = new View(this);

            reusableView.Reset(context);

            if (context.Trick.PlayedCards.Count == 0) return ChooseLead(reusableView);

            // Of interchangeable cards, people play the lowest, and a higher one looks like a mistake.
            return reusableView.LowestTouching(ChooseFollow(reusableView));
        }

        /// <summary>
        /// The lowest card of the hand that is interchangeable with this one: same suit, no unseen card
        /// between them, and the same points in the current trick. Holding K and Q, playing K or Q wins
        /// and loses in exactly the same situations.
        /// </summary>
        public Card GetLowestTouchingCard(BotContext context, Card card)
        {
            if (reusableView == null) reusableView = new View(this);

            reusableView.Reset(context);
            return reusableView.LowestTouching(card);
        }

        // The filters and comparisons below take the view as an argument and capture nothing, so the
        // compiler keeps one delegate for each: a search calls them thousands of times per decision.

        private Card ChooseLead(View view)
        {
            Suit trump = view.Trump;
            bool onHakemTeam = view.Context.HakemIndex % 2 == view.Context.BotIndex % 2;

            // The Hakem's team draws trumps while it holds the top one.
            if (onHakemTeam && view.UnseenInSuit[(int)trump] > 0)
            {
                Card topTrump = FindBest(
                    view,
                    (v, card) => card.Suit == v.Trump && v.IsTop(card),
                    (v, a, b) => v.Strength(b) - v.Strength(a));

                if (topTrump != null) return topTrump;
            }

            // A top card of a side suit wins while the others still hold that suit.
            Card topSide = FindBest(
                view,
                (v, card) => card.Suit != v.Trump && v.IsTop(card) && v.CardValue(card) >= 0,
                (v, a, b) => v.UnseenInSuit[(int)b.Suit] - v.UnseenInSuit[(int)a.Suit]);

            if (topSide != null && view.UnseenInSuit[(int)topSide.Suit] >= SeatCount - 1) return topSide;

            // Otherwise open cheaply from the longest side suit.
            return FindBest(view, (v, card) => true, (v, a, b) =>
            {
                int aValue = System.Math.Abs(v.CardValue(a));
                int bValue = System.Math.Abs(v.CardValue(b));
                if (aValue != bValue) return aValue - bValue;

                bool aTrump = a.Suit == v.Trump;
                bool bTrump = b.Suit == v.Trump;
                if (aTrump != bTrump) return aTrump ? 1 : -1;

                int aLength = v.HandCountInSuit[(int)a.Suit];
                int bLength = v.HandCountInSuit[(int)b.Suit];
                if (aLength != bLength) return bLength - aLength;

                return v.Strength(a) - v.Strength(b);
            });
        }

        private Card ChooseFollow(View view)
        {
            TrickManager trick = view.Context.Trick;
            int partner = (view.Context.BotIndex + 2) % SeatCount;
            int seatsAfterMe = SeatCount - 1 - trick.PlayedCards.Count;

            if (trick.GetCurrentWinningPlayerIndex() == partner)
            {
                bool partnerIsSafe = seatsAfterMe == 0 || view.Holds(view.Winning);
                if (partnerIsSafe) return ChooseGift(view);

                // A partner about to lose the trick can be covered by a card nobody can beat.
                Card cover = FindBest(
                    view,
                    (v, card) => v.BeatsWinning(card) && v.Holds(card) && v.ValueIfWon(card) > 0,
                    (v, a, b) => v.CompareCheapest(a, b));

                if (cover != null) return cover;

                // Third hand high: only the last opponent can still beat the partner, so the
                // strongest card of the led suit either takes the trick or costs that opponent
                // a high card. Shedding low would let a low card take it.
                if (seatsAfterMe == 1)
                {
                    Card push = FindBest(
                        view,
                        (v, card) => card.Suit == v.Context.Trick.LeadSuit && v.BeatsWinning(card) && v.ValueIfWon(card) > 0,
                        (v, a, b) => v.Strength(b) - v.Strength(a));

                    if (push != null) return push;
                }

                return ChooseShed(view, partnerMayWin: true);
            }

            Card cheapestWinner = FindBest(
                view,
                (v, card) => v.BeatsWinning(card) && v.ValueIfWon(card) > 0,
                (v, a, b) => v.CompareCheapest(a, b));

            if (cheapestWinner == null) return ChooseShed(view, partnerMayWin: false);
            if (seatsAfterMe == 0) return cheapestWinner;

            Card safeWinner = FindBest(
                view,
                (v, card) => v.BeatsWinning(card) && v.Holds(card) && v.ValueIfWon(card) > 0,
                (v, a, b) => v.CompareCheapest(a, b));

            if (safeWinner != null) return safeWinner;

            // Third seat has one opponent left, so it pushes with its strongest winner.
            if (seatsAfterMe == 1)
            {
                return FindBest(
                    view,
                    (v, card) => v.BeatsWinning(card) && v.ValueIfWon(card) > 0,
                    (v, a, b) => v.Strength(b) - v.Strength(a));
            }

            // Second seat keeps its strength, unless it is cutting: then the lowest cut takes the trick.
            return cheapestWinner.Suit == trick.TrumpSuit && trick.LeadSuit != trick.TrumpSuit
                ? cheapestWinner
                : ChooseShed(view, partnerMayWin: false);
        }

        /// <summary>The trick is ours: add as much value as possible, then the weakest card.</summary>
        private Card ChooseGift(View view)
        {
            return FindBest(view, (v, card) => true, (v, a, b) =>
            {
                int aValue = v.CardValue(a);
                int bValue = v.CardValue(b);
                if (aValue != bValue) return bValue - aValue;
                return v.CompareWeakest(a, b);
            });
        }

        /// <summary>
        /// This card will not win the trick. When an opponent is winning, a penalty goes first and points
        /// last. When the partner may still win, both are kept out, because the trick can go either way.
        /// </summary>
        private Card ChooseShed(View view, bool partnerMayWin)
        {
            if (partnerMayWin)
            {
                return FindBest(view, (v, card) => true, (v, a, b) =>
                {
                    int aValue = System.Math.Abs(v.CardValue(a));
                    int bValue = System.Math.Abs(v.CardValue(b));
                    if (aValue != bValue) return aValue - bValue;
                    return v.CompareWeakest(a, b);
                });
            }

            return FindBest(view, (v, card) => true, (v, a, b) =>
            {
                int aValue = v.CardValue(a);
                int bValue = v.CardValue(b);
                if (aValue != bValue) return aValue - bValue;
                return v.CompareWeakest(a, b);
            });
        }

        private static Card FindBest(View view, System.Func<View, Card, bool> filter, System.Func<View, Card, Card, int> compare)
        {
            List<Card> cards = view.Context.Playable;
            Card best = null;

            for (int i = 0; i < cards.Count; i++)
            {
                Card card = cards[i];
                if (!filter(view, card)) continue;
                if (best == null || compare(view, card, best) < 0) best = card;
            }

            return best;
        }

        private int CountStrongerInDeck(Card card, Suit trump)
        {
            int count = 0;
            int firstId = (int)card.Suit * RanksPerSuit;

            for (int id = firstId; id < firstId + RanksPerSuit; id++)
            {
                if (id != card.Id && inDeck[id] && rules.Beats(Card.FromId(id), card, card.Suit, trump)) count++;
            }

            return count;
        }

        /// <summary>
        /// What the bot can see for one decision. Unseen cards are never looked up in another hand.
        /// One instance is reset for every decision, because a search makes thousands of them.
        /// </summary>
        private sealed class View
        {
            private const int Unknown = int.MinValue;

            private readonly GenericBotPolicy owner;
            private readonly bool[] unseen = new bool[DeckSize];
            private readonly int[] pointsCache = new int[DeckSize];
            private readonly int[] strengthCache = new int[DeckSize];

            private int trickNumber;
            private int currentPoints;
            private int emptyTrickPoints;
            private TrickManager probe;

            public BotContext Context { get; private set; }
            public Suit Trump { get; private set; }

            /// <summary>The card currently winning the trick; null when this bot leads.</summary>
            public Card Winning { get; private set; }
            public readonly int[] UnseenInSuit = new int[SuitCount];
            public readonly int[] HandCountInSuit = new int[SuitCount];

            public View(GenericBotPolicy owner)
            {
                this.owner = owner;
            }

            public void Reset(BotContext context)
            {
                Context = context;
                Trump = context.Trick.TrumpSuit;
                Winning = context.Trick.GetCurrentWinningCard();

                System.Array.Clear(UnseenInSuit, 0, SuitCount);
                System.Array.Clear(HandCountInSuit, 0, SuitCount);
                System.Array.Copy(owner.inDeck, unseen, DeckSize);

                foreach (Card card in context.Hand)
                {
                    unseen[card.Id] = false;
                    HandCountInSuit[(int)card.Suit]++;
                }

                for (int i = 0; i < context.PlayedCards.Count; i++)
                {
                    unseen[context.PlayedCards[i].Id] = false;
                }

                for (int id = 0; id < DeckSize; id++)
                {
                    if (unseen[id]) UnseenInSuit[id / RanksPerSuit]++;
                }

                trickNumber = (context.PlayedCards.Count - context.Trick.PlayedCards.Count) / SeatCount + 1;
                currentPoints = owner.rules.GetTrickPoints(context.Trick, trickNumber);

                // TrickManager keeps its trump, so a new one is needed only after trump changes (Coup).
                if (probe == null || probe.TrumpSuit != Trump) probe = new TrickManager(owner.rules, Trump);
                else probe.Reset();

                emptyTrickPoints = owner.rules.GetTrickPoints(probe, trickNumber);

                for (int id = 0; id < DeckSize; id++)
                {
                    pointsCache[id] = Unknown;
                    strengthCache[id] = Unknown;
                }
            }

            /// <summary>Points this card adds to the current trick; negative for a penalty card.</summary>
            public int CardValue(Card card) => PointsWith(card) - currentPoints;

            /// <summary>What the trick is worth with this card in it. A mode that counts only tricks gets 1.</summary>
            public int ValueIfWon(Card card)
            {
                int points = PointsWith(card);
                return points == 0 && emptyTrickPoints == 0 && !HasPenalty(card) ? 1 : points;
            }

            /// <summary>Strength of a card inside its suit: how many cards of the suit it beats.</summary>
            public int Strength(Card card)
            {
                // Comparisons ask for the same cards again and again, so each answer is kept.
                if (strengthCache[card.Id] == Unknown)
                {
                    strengthCache[card.Id] = RanksPerSuit - owner.CountStrongerInDeck(card, Trump);
                }

                return strengthCache[card.Id];
            }

            public bool BeatsWinning(Card card) => owner.rules.Beats(card, Winning, Context.Trick.LeadSuit, Trump);

            /// <summary>See GetLowestTouchingCard.</summary>
            public Card LowestTouching(Card card)
            {
                Card result = card;
                int points = PointsWith(card);

                while (true)
                {
                    // The highest card of the hand below the current result.
                    Card next = null;
                    foreach (Card other in Context.Playable)
                    {
                        if (other.Suit != card.Suit || !Beats(result, other)) continue;
                        if (next == null || Beats(other, next)) next = other;
                    }

                    if (next == null || PointsWith(next) != points || HasUnseenBetween(result, next)) return result;

                    // A card of the current trick between them is seen but still matters:
                    // holding A and Q against a K on the table, only the A wins.
                    if (Winning != null && BeatsWinning(next) != BeatsWinning(result)) return result;

                    result = next;
                }
            }

            private bool HasUnseenBetween(Card higher, Card lower)
            {
                int firstId = (int)higher.Suit * RanksPerSuit;

                for (int id = firstId; id < firstId + RanksPerSuit; id++)
                {
                    if (!unseen[id]) continue;

                    Card between = Card.FromId(id);
                    if (Beats(higher, between) && Beats(between, lower)) return true;
                }

                return false;
            }

            /// <summary>Card order inside one suit, by the rules (reversed ranks and flame cards included).</summary>
            private bool Beats(Card a, Card b) => owner.rules.Beats(a, b, a.Suit, Trump);

            /// <summary>No unseen card of its suit beats it.</summary>
            public bool IsTop(Card card)
            {
                int firstId = (int)card.Suit * RanksPerSuit;

                for (int id = firstId; id < firstId + RanksPerSuit; id++)
                {
                    if (unseen[id] && owner.rules.Beats(Card.FromId(id), card, card.Suit, Trump)) return false;
                }

                return true;
            }

            /// <summary>The card should keep the trick: it is top, and the suit is unlikely to be cut.</summary>
            public bool Holds(Card card)
            {
                if (!IsTop(card)) return false;
                if (card.Suit == Trump) return true;
                return UnseenInSuit[(int)Trump] == 0 || UnseenInSuit[(int)card.Suit] >= SeatCount - 1;
            }

            /// <summary>Wins as cheaply as possible: side suit before trump, then the weakest card.</summary>
            public int CompareCheapest(Card a, Card b)
            {
                bool aTrump = a.Suit == Trump;
                bool bTrump = b.Suit == Trump;
                if (aTrump != bTrump) return aTrump ? 1 : -1;
                return Strength(a) - Strength(b);
            }

            /// <summary>Keeps trumps and strong cards: side suit first, weakest first, short suits first.</summary>
            public int CompareWeakest(Card a, Card b)
            {
                bool aTrump = a.Suit == Trump;
                bool bTrump = b.Suit == Trump;
                if (aTrump != bTrump) return aTrump ? 1 : -1;

                int strength = Strength(a) - Strength(b);
                if (strength != 0) return strength;

                int aLength = HandCountInSuit[(int)a.Suit];
                int bLength = HandCountInSuit[(int)b.Suit];
                if (aLength != bLength) return aLength - bLength;

                return a.Id - b.Id;
            }

            private bool HasPenalty(Card card) => CardValue(card) < 0;

            private int PointsWith(Card card)
            {
                if (pointsCache[card.Id] != Unknown) return pointsCache[card.Id];

                // One reusable trick: bot decisions run many times inside a search, so they must not allocate per card.
                probe.Reset();

                foreach (TrickManager.PlayedCard played in Context.Trick.PlayedCards)
                {
                    probe.AddCard(played.PlayerIndex, played.Card);
                }

                probe.AddCard(Context.BotIndex, card);
                pointsCache[card.Id] = owner.rules.GetTrickPoints(probe, trickNumber);
                return pointsCache[card.Id];
            }
        }
    }
}
