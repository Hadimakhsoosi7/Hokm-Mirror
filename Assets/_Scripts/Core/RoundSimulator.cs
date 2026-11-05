using System;
using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// The trick-play part of one round with no Unity, timers or network. The steps follow
    /// HokmGameSession.Net_PlayCard and IE_EndRound, and every mode difference comes from
    /// IGameRules, so a new mode needs no change here.
    /// </summary>
    public sealed class RoundSimulator
    {
        private const int PlayerCount = 4;

        private readonly IGameRules rules;
        private readonly Player[] players;
        private readonly List<Card> playedCards;
        private readonly List<TrickManager.PlayedCard> playHistory;
        private readonly List<Card> playableBuffer = new List<Card>(13);
        private readonly int roundSeed;
        private readonly int hakemIndex;
        private readonly int winningBid;
        private readonly int discardedPoints;

        private int team0Points;
        private int team1Points;
        private int winningTeam = -1;

        public Suit TrumpSuit { get; private set; }

        /// <summary>Trump at the start of the round's play.</summary>
        public Suit RoundTrump { get; }

        public TrickManager CurrentTrick { get; private set; }
        public int CurrentTurn { get; private set; }
        public int Team0Tricks { get; private set; }
        public int Team1Tricks { get; private set; }
        public int TrickNumber { get; private set; }
        public bool IsRoundOver => winningTeam >= 0;
        public IReadOnlyList<Card> PlayedCards => playedCards;
        public IReadOnlyList<TrickManager.PlayedCard> PlayHistory => playHistory;
        public int Team0Points => team0Points;
        public int Team1Points => team1Points;
        public int RulesStateHash => rules.GetRoundStateHash();

        /// <param name="rules">Used directly, so pass a Clone() when it must not touch live rules.</param>
        /// <param name="players">Used directly, and their hands change as cards are played.</param>
        public RoundSimulator(
            IGameRules rules,
            Player[] players,
            int hakemIndex,
            Suit trumpSuit,
            int winningBid,
            int discardedPoints,
            int roundSeed)
        {
            this.rules = rules;
            this.players = players;
            this.hakemIndex = hakemIndex;
            this.winningBid = winningBid;
            this.discardedPoints = discardedPoints;
            this.roundSeed = roundSeed;

            playedCards = new List<Card>(52);
            playHistory = new List<TrickManager.PlayedCard>(52);
            TrumpSuit = trumpSuit;
            RoundTrump = trumpSuit;
            CurrentTurn = hakemIndex;
            CurrentTrick = new TrickManager(rules, trumpSuit);
        }

        /// <summary>Continues a round from a bot's turn, with hands that a WorldSampler chose.</summary>
        /// <param name="rules">Used directly, so pass a Clone() of the live rules.</param>
        /// <param name="discardedPoints">Points of the set-aside cards in this world.</param>
        /// <param name="roundSeed">Decides the random parts of later tricks in this world.</param>
        public RoundSimulator(IGameRules rules, Player[] players, BotContext context, int discardedPoints, int roundSeed)
        {
            this.rules = rules;
            this.players = players;
            this.discardedPoints = discardedPoints;
            this.roundSeed = roundSeed;

            hakemIndex = context.HakemIndex;
            winningBid = context.WinningBid;
            team0Points = context.Team0RoundPoints;
            team1Points = context.Team1RoundPoints;

            playedCards = new List<Card>(52);
            playHistory = new List<TrickManager.PlayedCard>(52);

            for (int i = 0; i < context.PlayHistory.Count; i++)
            {
                playHistory.Add(context.PlayHistory[i]);
                playedCards.Add(context.PlayHistory[i].Card);
            }

            TrumpSuit = context.Trick.TrumpSuit;
            RoundTrump = context.RoundTrump;
            CurrentTurn = context.BotIndex;
            Team0Tricks = context.Team0Tricks;
            Team1Tricks = context.Team1Tricks;
            TrickNumber = context.TrickNumber;

            CurrentTrick = new TrickManager(rules, TrumpSuit);
            foreach (TrickManager.PlayedCard played in context.Trick.PlayedCards)
            {
                CurrentTrick.AddCard(played.PlayerIndex, played.Card);
            }
        }

        private RoundSimulator(RoundSimulator source)
        {
            rules = source.rules.Clone();
            hakemIndex = source.hakemIndex;
            winningBid = source.winningBid;
            discardedPoints = source.discardedPoints;
            roundSeed = source.roundSeed;
            team0Points = source.team0Points;
            team1Points = source.team1Points;
            winningTeam = source.winningTeam;

            TrumpSuit = source.TrumpSuit;
            RoundTrump = source.RoundTrump;
            CurrentTurn = source.CurrentTurn;
            Team0Tricks = source.Team0Tricks;
            Team1Tricks = source.Team1Tricks;
            TrickNumber = source.TrickNumber;

            playedCards = new List<Card>(source.playedCards);
            playHistory = new List<TrickManager.PlayedCard>(source.playHistory);

            players = new Player[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
            {
                players[i] = new Player(i, string.Empty);
                players[i].AddCards(source.players[i].Hand);
            }

            CurrentTrick = new TrickManager(rules, TrumpSuit);
            foreach (TrickManager.PlayedCard played in source.CurrentTrick.PlayedCards)
            {
                CurrentTrick.AddCard(played.PlayerIndex, played.Card);
            }
        }

        /// <summary>An independent copy that also has its own rules and hands.</summary>
        public RoundSimulator Clone() => new RoundSimulator(this);

        public List<Card> GetPlayableCards() => rules.GetPlayableCards(players[CurrentTurn], CurrentTrick);

        /// <summary>
        /// The playable cards in one list this simulator reuses: read it before the next call or card.
        /// For bot simulations, which ask for it at every card.
        /// </summary>
        public List<Card> GetPlayableCardsReused()
        {
            rules.GetPlayableCards(players[CurrentTurn], CurrentTrick, playableBuffer);
            return playableBuffer;
        }

        /// <summary>The hand of a seat; a rollout reads it for the seat whose turn it is.</summary>
        public List<Card> GetHand(int seat) => players[seat].Hand;

        public int GetTeam(int seat) => players[seat].TeamIndex;

        public void PlayCard(Card card)
        {
            if (IsRoundOver) throw new InvalidOperationException("The round is over.");

            if (card == null || !GetPlayableCards().Contains(card))
            {
                throw new InvalidOperationException("Illegal card " + card + " by seat " + CurrentTurn);
            }

            PlayLegalCard(card);
        }

        /// <summary>PlayCard without the legality check, for a card from GetPlayableCards.</summary>
        public void PlayLegalCard(Card card)
        {
            players[CurrentTurn].PlayCard(card);
            CurrentTrick.AddCard(CurrentTurn, card);
            playedCards.Add(card);
            playHistory.Add(new TrickManager.PlayedCard(CurrentTurn, card));

            if (CurrentTrick.IsComplete) CompleteTrick();
            else CurrentTurn = (CurrentTurn + 1) % PlayerCount;
        }

        private void CompleteTrick()
        {
            int winner = CurrentTrick.DetermineWinner();
            int points = rules.GetTrickPoints(CurrentTrick, TrickNumber + 1);

            if (players[winner].TeamIndex == 0)
            {
                Team0Tricks++;
                team0Points += points;
            }
            else
            {
                Team1Tricks++;
                team1Points += points;
            }

            TrickNumber++;

            if (rules.TryGetTrumpAfterTrick(CurrentTrick, out Suit newTrump))
            {
                TrumpSuit = newTrump;
            }

            rules.GrantBonusCards(players, Team0Tricks, Team1Tricks, unchecked(roundSeed * 31 + TrickNumber));
            CurrentTrick = new TrickManager(rules, TrumpSuit);
            CurrentTurn = winner;

            if (rules.TryGetRoundWinnerByPoints(
                    Team0Tricks,
                    Team1Tricks,
                    team0Points,
                    team1Points,
                    players[hakemIndex].TeamIndex,
                    out int roundWinner))
            {
                winningTeam = roundWinner;
            }
            else if (players[winner].Hand.Count == 0)
            {
                throw new InvalidOperationException("The hands ran out before the round ended.");
            }
        }

        /// <summary>The round result; call it only when IsRoundOver is true.</summary>
        public RoundScore GetRoundScore() => GetRoundScore(winningBid);

        /// <summary>The same round scored as if the Hakem had bid this much.</summary>
        public RoundScore GetRoundScore(int winningBid)
        {
            if (!IsRoundOver) throw new InvalidOperationException("The round is not over.");

            int hakemTeam = players[hakemIndex].TeamIndex;

            return rules.ScoreRound(new RoundContext(
                winningTeam,
                Team0Tricks,
                Team1Tricks,
                hakemTeam,
                winningBid,
                hakemTeam == 0 ? team0Points + discardedPoints : team0Points,
                hakemTeam == 1 ? team1Points + discardedPoints : team1Points));
        }

        /// <summary>Both teams' final round points, with the set-aside cards counted for the Hakem.</summary>
        public int GetFinalPointsTotal() => team0Points + team1Points + discardedPoints;
    }
}
