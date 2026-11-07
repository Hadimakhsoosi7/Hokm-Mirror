using System.Collections.Generic;

namespace Hokm
{
    public enum LiarsCardType
    {
        King = 0,
        Queen = 1,
        Ace = 2,
        Joker = 3,
        Devil = 4
    }

    public enum LiarsPhase
    {
        NotStarted,
        Playing,
        Showdown,
        MatchOver
    }

    /// <summary>Table switches of the Liars mode. Every value comes from TablesData through the session input.</summary>
    public sealed class LiarsSettings
    {
        public const int CopiesPerRank = 6;
        public const int MaxCardsPerPlay = 3;
        public const int MaxJokers = 4;
        public const int MinChambers = 2;
        public const int MaxChambers = 12;
        public const float DefaultTurnSeconds = 20f;

        public bool DevilCard { get; }
        public int JokerCount { get; }
        public int HandSize { get; }
        public int ChamberCount { get; }
        public float TurnSeconds { get; }

        public LiarsSettings(
            bool devilCard = false,
            int jokerCount = 2,
            int handSize = 5,
            int chamberCount = 6,
            float turnSeconds = DefaultTurnSeconds)
        {
            DevilCard = devilCard;
            JokerCount = Clamp(jokerCount, 0, MaxJokers);
            ChamberCount = Clamp(chamberCount, MinChambers, MaxChambers);
            HandSize = Clamp(handSize, 1, DeckSize / LiarsGame.PlayerCount);
            TurnSeconds = turnSeconds >= 5f && turnSeconds <= 120f ? turnSeconds : DefaultTurnSeconds;
        }

        public int DeckSize => 3 * CopiesPerRank + JokerCount + (DevilCard ? 1 : 0);

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }

    public readonly struct LiarsShot
    {
        public readonly int PlayerIndex;

        /// <summary>Pulls this player had survived before this one.</summary>
        public readonly int ShotsBefore;
        public readonly bool Died;

        public LiarsShot(int playerIndex, int shotsBefore, bool died)
        {
            PlayerIndex = playerIndex;
            ShotsBefore = shotsBefore;
            Died = died;
        }
    }

    /// <summary>The result of one "Liar!" call.</summary>
    public sealed class LiarsShowdown
    {
        public int ChallengerIndex;
        public int AccusedIndex;
        public bool Forced;
        public List<int> RevealedCards = new List<int>();
        public bool WasLie;
        public bool DevilTriggered;
        public List<LiarsShot> Shots = new List<LiarsShot>();

        /// <summary>The starter of the next round; -1 when the match is over.</summary>
        public int NextStarter = -1;
    }

    /// <summary>
    /// Complete deterministic state of a Liars match. It has no Unity code, so every client
    /// gets the same result from the same seeds and the same accepted actions.
    /// </summary>
    public sealed class LiarsGame
    {
        public const string ModeName = "Liars";
        public const int PlayerCount = 4;

        public LiarsSettings Settings { get; }
        public LiarsPhase Phase { get; private set; } = LiarsPhase.NotStarted;
        public LiarsCardType Target { get; private set; }
        public int CurrentTurn { get; private set; } = -1;
        public int LastPlayer { get; private set; } = -1;
        public int PileCount { get; private set; }
        public int RoundNumber { get; private set; }
        public int Winner { get; private set; } = -1;
        public LiarsShowdown LastShowdown { get; private set; }

        private readonly bool[] alive = new bool[PlayerCount];
        private readonly int[] bulletChamber = new int[PlayerCount];
        private readonly int[] shotsTaken = new int[PlayerCount];
        private readonly List<int>[] hands = new List<int>[PlayerCount];
        private readonly List<int> lastPlay = new List<int>();

        public LiarsGame(LiarsSettings settings)
        {
            Settings = settings ?? new LiarsSettings();
            for (int i = 0; i < PlayerCount; i++) hands[i] = new List<int>();
        }

        // ══ Queries ══

        public IReadOnlyList<int> GetHand(int playerIndex) => hands[playerIndex];
        public IReadOnlyList<int> LastPlay => lastPlay;
        public bool IsAlive(int playerIndex) => IsSeat(playerIndex) && alive[playerIndex];
        public int ShotsTaken(int playerIndex) => shotsTaken[playerIndex];

        /// <summary>Chambers left in this player's gun, so the next pull kills with a chance of 1 in this.</summary>
        public int ChambersLeft(int playerIndex) => Settings.ChamberCount - shotsTaken[playerIndex];

        public int AliveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < PlayerCount; i++) if (alive[i]) count++;
                return count;
            }
        }

        public LiarsCardType GetCardType(int cardId) => GetCardType(cardId, Settings);

        /// <summary>Card ids are fixed per table: kings, queens, aces, jokers, then the devil card.</summary>
        public static LiarsCardType GetCardType(int cardId, LiarsSettings settings)
        {
            int perRank = LiarsSettings.CopiesPerRank;
            if (cardId < perRank) return LiarsCardType.King;
            if (cardId < 2 * perRank) return LiarsCardType.Queen;
            if (cardId < 3 * perRank) return LiarsCardType.Ace;
            if (cardId < 3 * perRank + settings.JokerCount) return LiarsCardType.Joker;
            return LiarsCardType.Devil;
        }

        public bool IsValidCardId(int cardId) => cardId >= 0 && cardId < Settings.DeckSize;

        /// <summary>Whether this card makes a claim of the target true. The devil card only counts alone.</summary>
        public bool IsTruthfulCard(int cardId)
        {
            LiarsCardType type = GetCardType(cardId);
            return type == Target || type == LiarsCardType.Joker || type == LiarsCardType.Devil;
        }

        /// <summary>The turn player has no choice: nobody else holds cards, or the player has none.</summary>
        public bool IsForcedCall
        {
            get
            {
                if (Phase != LiarsPhase.Playing || LastPlayer < 0 || !IsSeat(CurrentTurn)) return false;
                return hands[CurrentTurn].Count == 0 || !AnyOtherHasCards(CurrentTurn);
            }
        }

        public bool CanCallLiar(int playerIndex)
        {
            return Phase == LiarsPhase.Playing &&
                   playerIndex == CurrentTurn &&
                   LastPlayer >= 0 &&
                   LastPlayer != playerIndex;
        }

        public bool CanPlay(int playerIndex)
        {
            return Phase == LiarsPhase.Playing &&
                   playerIndex == CurrentTurn &&
                   hands[playerIndex].Count > 0 &&
                   !IsForcedCall;
        }

        public bool IsLegalPlay(int playerIndex, IReadOnlyList<int> cards)
        {
            if (!CanPlay(playerIndex) || cards == null) return false;
            if (cards.Count < 1 || cards.Count > LiarsSettings.MaxCardsPerPlay) return false;

            List<int> hand = hands[playerIndex];
            for (int i = 0; i < cards.Count; i++)
            {
                if (!hand.Contains(cards[i])) return false;
                for (int j = 0; j < i; j++) if (cards[j] == cards[i]) return false;

                // The devil card may only be played on its own.
                if (cards.Count > 1 && GetCardType(cards[i]) == LiarsCardType.Devil) return false;
            }

            return true;
        }

        // ══ Actions ══

        /// <summary>Loads every gun. Call once per match, before the first round.</summary>
        public void StartMatch(int seed)
        {
            var random = new LiarsRandom(seed);
            for (int i = 0; i < PlayerCount; i++)
            {
                alive[i] = true;
                shotsTaken[i] = 0;
                bulletChamber[i] = random.Next(Settings.ChamberCount);
                hands[i].Clear();
            }

            Phase = LiarsPhase.NotStarted;
            Winner = -1;
            RoundNumber = 0;
            LastShowdown = null;
        }

        /// <summary>Shuffles, picks the target and deals to every living player.</summary>
        public void StartRound(int seed, int starter)
        {
            if (Phase == LiarsPhase.MatchOver) return;

            var random = new LiarsRandom(seed);
            int deckSize = Settings.DeckSize;
            var order = new int[deckSize];
            for (int i = 0; i < deckSize; i++) order[i] = i;
            for (int i = deckSize - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            Target = (LiarsCardType)random.Next(3);
            for (int i = 0; i < PlayerCount; i++) hands[i].Clear();

            int first = FirstAliveFrom(starter);
            int dealt = 0;
            for (int offset = 0; offset < PlayerCount; offset++)
            {
                int seat = (first + offset) % PlayerCount;
                if (!alive[seat]) continue;
                for (int c = 0; c < Settings.HandSize; c++) hands[seat].Add(order[dealt++]);
                hands[seat].Sort();
            }

            lastPlay.Clear();
            LastPlayer = -1;
            PileCount = 0;
            LastShowdown = null;
            RoundNumber++;
            CurrentTurn = first;
            Phase = LiarsPhase.Playing;
        }

        public bool TryPlay(int playerIndex, IReadOnlyList<int> cards)
        {
            if (!IsLegalPlay(playerIndex, cards)) return false;

            lastPlay.Clear();
            for (int i = 0; i < cards.Count; i++)
            {
                hands[playerIndex].Remove(cards[i]);
                lastPlay.Add(cards[i]);
            }

            LastPlayer = playerIndex;
            PileCount += cards.Count;

            // Only the next player who still holds cards may answer this play.
            int next = NextAliveWithCards(playerIndex);

            // Nobody else holds cards: the next living player has to call.
            if (next < 0) next = NextAlive(playerIndex);

            CurrentTurn = next;
            return true;
        }

        /// <summary>Reveals the last play and pulls the triggers. Returns null when the call is not legal.</summary>
        public LiarsShowdown CallLiar(int challenger)
        {
            if (!CanCallLiar(challenger)) return null;

            var result = new LiarsShowdown
            {
                ChallengerIndex = challenger,
                AccusedIndex = LastPlayer,
                Forced = IsForcedCall
            };
            result.RevealedCards.AddRange(lastPlay);

            bool devilPlayed = lastPlay.Count == 1 && GetCardType(lastPlay[0]) == LiarsCardType.Devil;
            bool truthful = true;
            foreach (int card in lastPlay)
            {
                LiarsCardType type = GetCardType(card);
                if (type != Target && type != LiarsCardType.Joker && !(type == LiarsCardType.Devil && devilPlayed))
                {
                    truthful = false;
                }
            }

            result.WasLie = !truthful;
            result.DevilTriggered = devilPlayed;

            int loser;
            if (devilPlayed)
            {
                // Everyone but the devil's owner pulls, starting with the challenger.
                for (int offset = 0; offset < PlayerCount; offset++)
                {
                    int seat = (challenger + offset) % PlayerCount;
                    if (alive[seat] && seat != LastPlayer) result.Shots.Add(PullTrigger(seat));
                }

                loser = challenger;
            }
            else
            {
                loser = truthful ? challenger : LastPlayer;
                result.Shots.Add(PullTrigger(loser));
            }

            if (AliveCount <= 1)
            {
                Phase = LiarsPhase.MatchOver;
                Winner = FirstAliveFrom(0);
                if (Winner < 0) Winner = LastPlayer;
                result.NextStarter = -1;
            }
            else
            {
                Phase = LiarsPhase.Showdown;
                result.NextStarter = FirstAliveFrom(loser);
            }

            CurrentTurn = -1;
            LastShowdown = result;
            return result;
        }

        /// <summary>Ends the match for a seat nobody can play for any more, such as when every human has left.</summary>
        public void ForceWinner(int playerIndex)
        {
            Phase = LiarsPhase.MatchOver;
            Winner = playerIndex;
            CurrentTurn = -1;
        }

        /// <summary>The action a timed-out player makes. Every client picks the same one.</summary>
        public List<int> GetFallbackPlay(int playerIndex)
        {
            var result = new List<int>();
            if (!CanPlay(playerIndex)) return result;

            foreach (int card in hands[playerIndex])
            {
                LiarsCardType type = GetCardType(card);
                if (type == Target || type == LiarsCardType.Joker)
                {
                    result.Add(card);
                    return result;
                }
            }

            foreach (int card in hands[playerIndex])
            {
                if (GetCardType(card) != LiarsCardType.Devil)
                {
                    result.Add(card);
                    return result;
                }
            }

            result.Add(hands[playerIndex][0]);
            return result;
        }

        public int GetStateHash()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + (int)Phase;
                hash = hash * 31 + (int)Target;
                hash = hash * 31 + CurrentTurn;
                hash = hash * 31 + LastPlayer;
                hash = hash * 31 + PileCount;
                hash = hash * 31 + RoundNumber;
                hash = hash * 31 + Winner;
                for (int i = 0; i < PlayerCount; i++)
                {
                    hash = hash * 31 + (alive[i] ? 1 : 0);
                    hash = hash * 31 + shotsTaken[i];
                    hash = hash * 31 + bulletChamber[i];
                    foreach (int card in hands[i]) hash = hash * 31 + card;
                }

                foreach (int card in lastPlay) hash = hash * 31 + card;
                return hash;
            }
        }

        // ══ Helpers ══

        private LiarsShot PullTrigger(int seat)
        {
            int before = shotsTaken[seat];
            bool died = before >= bulletChamber[seat];
            if (died) alive[seat] = false;
            else shotsTaken[seat]++;
            return new LiarsShot(seat, before, died);
        }

        private bool AnyOtherHasCards(int seat)
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                if (i != seat && alive[i] && hands[i].Count > 0) return true;
            }

            return false;
        }

        private int NextAliveWithCards(int seat)
        {
            for (int offset = 1; offset < PlayerCount; offset++)
            {
                int next = (seat + offset) % PlayerCount;
                if (alive[next] && hands[next].Count > 0) return next;
            }

            return -1;
        }

        private int NextAlive(int seat)
        {
            for (int offset = 1; offset < PlayerCount; offset++)
            {
                int next = (seat + offset) % PlayerCount;
                if (alive[next]) return next;
            }

            return -1;
        }

        private int FirstAliveFrom(int seat)
        {
            if (!IsSeat(seat)) seat = 0;
            for (int offset = 0; offset < PlayerCount; offset++)
            {
                int next = (seat + offset) % PlayerCount;
                if (alive[next]) return next;
            }

            return -1;
        }

        private static bool IsSeat(int seat) => seat >= 0 && seat < PlayerCount;
    }

    /// <summary>Xorshift generator, so the result never depends on the runtime's System.Random.</summary>
    public sealed class LiarsRandom
    {
        private uint state;

        public LiarsRandom(int seed)
        {
            state = (uint)seed ^ 0x9E3779B9u;
            if (state == 0) state = 1;
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(NextUInt() % (uint)maxExclusive);
        }

        private uint NextUInt()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }
}
