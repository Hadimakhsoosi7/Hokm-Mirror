using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Hokm with three optional rules. Revolution reverses card order, so 2 is strongest
    /// and Ace is weakest, in trump too. Blind Hakem chooses trump without seeing the cards.
    /// Flame: a team 3 tricks behind gets, once per round, one card per player that becomes
    /// the strongest of its suit, in either card order.
    /// </summary>
    public sealed class UpsideRules : HokmRules
    {
        public const string ModeName = "Upside";
        public const int DefaultMatchWinsNeeded = 3;
        public const int FlameTrickDeficit = 3;

        private const int RevolutionPowerBase = 16;
        private const int FlamePowerBonus = 40;

        private readonly bool revolution;
        private readonly bool blindHakem;
        private readonly bool flame;
        private HashSet<int> flameCardIds = new HashSet<int>();
        private bool[] flameUsed = new bool[2];

        public UpsideRules(bool revolution = true, bool blindHakem = true, bool flame = true)
        {
            this.revolution = revolution;
            this.blindHakem = blindHakem;
            this.flame = flame;
        }

        public override IGameRules Clone()
        {
            var copy = (UpsideRules)base.Clone();
            copy.flameCardIds = new HashSet<int>(flameCardIds);
            copy.flameUsed = (bool[])flameUsed.Clone();
            return copy;
        }

        public override bool SupportsReDeal => false;
        public override bool HidesCardsUntilTrump => blindHakem;

        public override void BeginRound(int seed)
        {
            flameCardIds.Clear();
            flameUsed[0] = false;
            flameUsed[1] = false;
        }

        public override int GetCardPower(Card card)
        {
            int power = revolution ? RevolutionPowerBase - (int)card.Rank : (int)card.Rank;
            return IsBonusCard(card) ? power + FlamePowerBonus : power;
        }

        public override bool IsBonusCard(Card card) => flameCardIds.Contains(card.Id);

        /// <summary>Card ids the flame rule picks first when a player holds one. Set only by the offline mode tutorial.</summary>
        public readonly HashSet<int> PreferredFlameCards = new HashSet<int>();

        public override List<Card> GrantBonusCards(Player[] players, int team0Tricks, int team1Tricks, int seed)
        {
            var granted = new List<Card>();
            if (!flame) return granted;

            var random = new System.Random(seed);

            for (int team = 0; team < flameUsed.Length; team++)
            {
                int behind = team == 0 ? team1Tricks - team0Tricks : team0Tricks - team1Tricks;
                if (flameUsed[team] || behind < FlameTrickDeficit) continue;

                flameUsed[team] = true;

                foreach (Player player in players)
                {
                    if (player.TeamIndex != team) continue;

                    List<Card> candidates = player.Hand.FindAll(card => !IsBonusCard(card));
                    if (candidates.Count == 0) continue;

                    // Only the offline mode tutorial sets preferred cards; online play keeps the random pick.
                    Card chosen = candidates.Find(card => PreferredFlameCards.Contains(card.Id))
                                  ?? candidates[random.Next(candidates.Count)];
                    flameCardIds.Add(chosen.Id);
                    granted.Add(chosen);
                }
            }

            return granted;
        }

        public override int GetRoundStateHash()
        {
            int hash = 17;
            for (int cardId = 0; cardId < 52; cardId++)
            {
                if (flameCardIds.Contains(cardId)) hash = unchecked(hash * 31 + cardId + 1);
            }

            return hash;
        }
    }
}
