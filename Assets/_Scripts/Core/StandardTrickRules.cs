using System.Collections.Generic;

namespace Hokm
{
    /// <summary>Follow-suit, highest-trump-wins trick play shared by Hokm and Tarneeb.</summary>
    public abstract class StandardTrickRules : IGameRules
    {
        public abstract int InitialDealCount { get; }
        public abstract IReadOnlyList<DealStep> RemainingDealSteps { get; }
        public abstract bool SupportsReDeal { get; }
        public abstract IAuction CreateAuction(int dealerIndex, int playerCount);
        public abstract bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam);
        public abstract RoundScore ScoreRound(RoundContext context);
        public abstract bool TryGetMatchWinner(int team0Score, int team1Score, int winsNeeded, out int winningTeam);
        public abstract int GetNextHakem(int dealerIndex, int hakemTeam, int winningTeam, int playerCount);
        public abstract int GetRewardPoints(int teamScore);

        /// <summary>A mode with per-round collections must override this and copy them.</summary>
        public virtual IGameRules Clone() => (IGameRules)MemberwiseClone();

        public virtual int KittySize => 0;
        public virtual int GetTrickPoints(TrickManager trick, int trickNumber) => 0;
        public virtual int GetDiscardPoints(IReadOnlyList<Card> discards) => 0;

        public virtual bool TryGetTrumpAfterTrick(TrickManager completedTrick, out Suit newTrump)
        {
            newTrump = completedTrick.TrumpSuit;
            return false;
        }

        public virtual bool HidesCardsUntilTrump => false;
        public virtual void BeginRound(int seed) { }

        public virtual bool TryGetRoundWinnerByPoints(
            int team0Tricks,
            int team1Tricks,
            int team0Points,
            int team1Points,
            int hakemTeam,
            out int winningTeam)
        {
            return TryGetRoundWinner(team0Tricks, team1Tricks, out winningTeam);
        }

        public virtual bool IsBonusCard(Card card) => false;
        public virtual int GetRoundStateHash() => 0;

        public virtual List<Card> GrantBonusCards(Player[] players, int team0Tricks, int team1Tricks, int seed)
        {
            return new List<Card>();
        }

        /// <summary>Strength of a card against others of its suit.</summary>
        public virtual int GetCardPower(Card card) => (int)card.Rank;

        public virtual float PlayCardSeconds => 0f;

        public virtual Deck CreateDeck(int seed) => new Deck(seed);

        /// <summary>Round end of a mode played on points: a team reaches the target, or all tricks are played.</summary>
        protected static bool TryGetPointsRoundWinner(
            int pointsTarget,
            int tricksPerRound,
            int team0Tricks,
            int team1Tricks,
            int team0Points,
            int team1Points,
            int hakemTeam,
            out int winningTeam)
        {
            winningTeam = -1;

            if (team0Points >= pointsTarget)
            {
                winningTeam = 0;
                return true;
            }

            if (team1Points >= pointsTarget)
            {
                winningTeam = 1;
                return true;
            }

            if (team0Tricks + team1Tricks < tricksPerRound) return false;

            // All tricks are played: the higher score wins and a tie goes against the Hakem.
            if (team0Points == team1Points) winningTeam = 1 - hakemTeam;
            else winningTeam = team0Points > team1Points ? 0 : 1;

            return true;
        }

        public List<Card> GetPlayableCards(Player player, TrickManager trick)
        {
            return player.GetPlayableCards(trick?.LeadSuit);
        }

        public void GetPlayableCards(Player player, TrickManager trick, List<Card> result)
        {
            player.GetPlayableCards(trick?.LeadSuit, result);
        }

        public bool Beats(Card challenger, Card current, Suit? leadSuit, Suit trumpSuit)
        {
            if (current.Suit == trumpSuit && challenger.Suit != trumpSuit)
                return false;
            if (challenger.Suit == trumpSuit && current.Suit != trumpSuit)
                return true;
            if (challenger.Suit == trumpSuit && current.Suit == trumpSuit)
                return GetCardPower(challenger) > GetCardPower(current);
            if (challenger.Suit != leadSuit)
                return false;
            if (current.Suit != leadSuit)
                return true;
            return GetCardPower(challenger) > GetCardPower(current);
        }

        public bool IsOverCut(Card card, TrickManager trick)
        {
            Suit? leadSuit = trick.LeadSuit;
            Suit trumpSuit = trick.TrumpSuit;

            if (!leadSuit.HasValue || leadSuit.Value == trumpSuit) return false;
            if (card.Suit != trumpSuit) return false;

            Card winningCard = trick.GetCurrentWinningCard();
            if (winningCard == null) return false;

            return winningCard.Suit != trumpSuit || GetCardPower(card) > GetCardPower(winningCard);
        }

        public int GetFallbackTrump(IReadOnlyList<Card> hand)
        {
            int[] suitCounts = new int[4];
            foreach (Card card in hand)
            {
                int suitIndex = (int)card.Suit;
                if (suitIndex >= 0 && suitIndex < suitCounts.Length)
                {
                    suitCounts[suitIndex]++;
                }
            }

            int bestSuit = 0;
            for (int i = 1; i < suitCounts.Length; i++)
            {
                if (suitCounts[i] > suitCounts[bestSuit])
                {
                    bestSuit = i;
                }
            }

            return bestSuit;
        }
    }
}
