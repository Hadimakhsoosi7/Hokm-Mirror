using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Hokm where a round ends on points instead of tricks: the first team to 7 wins it.
    /// A trick is worth 1, plus 1 for each star card, minus 2 for the bomb card, plus 2 when it
    /// is the golden trick. All three are announced at the start of the round and can be switched off.
    /// </summary>
    public sealed class TreasureRules : HokmRules
    {
        public const string ModeName = "Treasure";
        public const int DefaultMatchWinsNeeded = 3;
        public const int RoundPointsTarget = 7;
        public const int StarCardCount = 2;
        public const int StarPoints = 1;
        public const int BombPoints = -2;
        public const int GoldenTrickPoints = 2;
        public const int FirstGoldenTrick = 3;
        public const int LastGoldenTrick = 7;

        private const int TricksPerRound = 13;
        private const int DeckSize = 52;

        private readonly bool stars;
        private readonly bool bomb;
        private readonly bool goldenTrick;
        private List<Card> starCards = new List<Card>();

        public IReadOnlyList<Card> StarCards => starCards;

        /// <summary>Null when the bomb rule is off.</summary>
        public Card BombCard { get; private set; }

        /// <summary>The 1-based golden trick; 0 when the rule is off.</summary>
        public int GoldenTrick { get; private set; }

        public TreasureRules(bool stars = true, bool bomb = true, bool goldenTrick = true)
        {
            this.stars = stars;
            this.bomb = bomb;
            this.goldenTrick = goldenTrick;
        }

        public override IGameRules Clone()
        {
            var copy = (TreasureRules)base.Clone();
            copy.starCards = new List<Card>(starCards);
            return copy;
        }

        public override bool SupportsReDeal => false;

        public bool IsStar(Card card) => starCards.Contains(card);
        public bool IsBomb(Card card) => BombCard != null && BombCard.Equals(card);

        public override void BeginRound(int seed)
        {
            starCards.Clear();
            BombCard = null;
            GoldenTrick = 0;

            var random = new System.Random(seed);

            if (stars)
            {
                while (starCards.Count < StarCardCount)
                {
                    Card card = Card.FromId(random.Next(DeckSize));
                    if (!starCards.Contains(card)) starCards.Add(card);
                }
            }

            if (bomb)
            {
                Card card;
                do
                {
                    card = Card.FromId(random.Next(DeckSize));
                }
                while (starCards.Contains(card));

                BombCard = card;
            }

            if (goldenTrick)
            {
                GoldenTrick = random.Next(FirstGoldenTrick, LastGoldenTrick + 1);
            }
        }

        /// <summary>Replaces the round state chosen by BeginRound. Only the offline mode tutorial uses this.</summary>
        public void OverrideRoundState(IList<Card> stars, Card bomb, int golden)
        {
            starCards.Clear();
            if (this.stars && stars != null) starCards.AddRange(stars);
            BombCard = this.bomb ? bomb : null;
            GoldenTrick = goldenTrick ? golden : 0;
        }

        public override int GetTrickPoints(TrickManager trick, int trickNumber)
        {
            int points = 1;

            foreach (TrickManager.PlayedCard played in trick.PlayedCards)
            {
                if (IsStar(played.Card)) points += StarPoints;
                if (IsBomb(played.Card)) points += BombPoints;
            }

            if (trickNumber == GoldenTrick) points += GoldenTrickPoints;
            return points;
        }

        public override bool TryGetRoundWinnerByPoints(
            int team0Tricks,
            int team1Tricks,
            int team0Points,
            int team1Points,
            int hakemTeam,
            out int winningTeam)
        {
            return TryGetPointsRoundWinner(
                RoundPointsTarget,
                TricksPerRound,
                team0Tricks,
                team1Tricks,
                team0Points,
                team1Points,
                hakemTeam,
                out winningTeam);
        }

        public override int GetRoundStateHash()
        {
            int hash = 19 + GoldenTrick;
            foreach (Card card in starCards) hash = unchecked(hash * 31 + card.Id + 1);
            if (BombCard != null) hash = unchecked(hash * 31 + BombCard.Id + 1);
            return hash;
        }
    }
}
