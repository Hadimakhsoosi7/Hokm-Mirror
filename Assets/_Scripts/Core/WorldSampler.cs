using System;
using System.Collections.Generic;

namespace Hokm
{
    /// <summary>
    /// Builds one possible deal of the cards a bot cannot see. It reads only BotContext, so it cannot
    /// use the real hands of other players. A seat that failed to follow a suit never gets that suit.
    /// Assumes the follow-suit rule, which every mode currently has. With no current trick it deals
    /// for the start of the round: full hands, the rest of this bot's own hand, and the middle cards.
    /// </summary>
    public sealed class WorldSampler
    {
        private const int SeatCount = 4;
        private const int SuitCount = 4;
        private const int DeckSize = 52;
        private const int RanksPerSuit = 13;
        private const int KittySlot = SeatCount;
        private const int MaxAttempts = 30;

        private readonly IGameRules rules;
        private readonly bool[] inDeck = new bool[DeckSize];

        public WorldSampler(IGameRules rules)
        {
            this.rules = rules;

            Deck deck = rules.CreateDeck(0);
            for (Card card = deck.DealOne(); card != null; card = deck.DealOne())
            {
                inDeck[card.Id] = true;
            }
        }

        /// <summary>Fills each player's hand, and the set-aside cards this bot cannot see.</summary>
        /// <param name="players">Four players, whose hands are replaced.</param>
        /// <param name="hiddenDiscards">Cleared and refilled.</param>
        public void Sample(BotContext context, Player[] players, List<Card> hiddenDiscards)
        {
            List<Card> pool = GetUnseenCards(context);
            bool[,] isVoid = GetKnownVoids(context);
            int[] capacity = GetCapacities(context);

            int required = 0;
            foreach (int slot in capacity) required += slot;

            if (required != pool.Count)
            {
                throw new InvalidOperationException($"{pool.Count} unseen cards do not fit {required} open places.");
            }

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                if (TryDeal(context, pool, isVoid, capacity, players, hiddenDiscards)) return;
            }

            // The real deal always fits, so this needs a rare run of bad picks. Dropping
            // the void knowledge costs one less accurate world, not a wrong action.
            if (!TryDeal(context, pool, new bool[SeatCount, SuitCount], capacity, players, hiddenDiscards))
            {
                throw new InvalidOperationException("The unseen cards could not be dealt.");
            }
        }

        private List<Card> GetUnseenCards(BotContext context)
        {
            var seen = new bool[DeckSize];

            foreach (Card card in context.Hand) seen[card.Id] = true;
            for (int i = 0; i < context.PlayHistory.Count; i++) seen[context.PlayHistory[i].Card.Id] = true;

            if (context.OwnDiscards != null)
            {
                for (int i = 0; i < context.OwnDiscards.Count; i++) seen[context.OwnDiscards[i].Id] = true;
            }

            var pool = new List<Card>(DeckSize);
            for (int id = 0; id < DeckSize; id++)
            {
                if (inDeck[id] && !seen[id]) pool.Add(Card.FromId(id));
            }

            return pool;
        }

        private static bool[,] GetKnownVoids(BotContext context)
        {
            var isVoid = new bool[SeatCount, SuitCount];

            for (int i = 0; i < context.PlayHistory.Count; i++)
            {
                int positionInTrick = i % SeatCount;
                if (positionInTrick == 0) continue;

                Suit lead = context.PlayHistory[i - positionInTrick].Card.Suit;
                TrickManager.PlayedCard played = context.PlayHistory[i];

                if (played.Card.Suit != lead) isVoid[played.PlayerIndex, (int)lead] = true;
            }

            return isVoid;
        }

        /// <summary>Open places per seat, then the set-aside cards in the last slot.</summary>
        private int[] GetCapacities(BotContext context)
        {
            var capacity = new int[SeatCount + 1];
            bool knowsDiscards = context.OwnDiscards != null && context.OwnDiscards.Count > 0;

            if (context.Trick == null)
            {
                // Before play: every seat ends up with its full deal, and this bot may still get cards.
                int[] dealt = GetDealtCounts(context.HakemIndex);
                bool holdsKitty = context.Hand.Count > dealt[context.BotIndex];

                for (int seat = 0; seat < SeatCount; seat++)
                {
                    capacity[seat] = seat == context.BotIndex
                        ? System.Math.Max(0, dealt[seat] - context.Hand.Count)
                        : dealt[seat];
                }

                capacity[KittySlot] = knowsDiscards || holdsKitty ? 0 : rules.KittySize;
                return capacity;
            }

            for (int seat = 0; seat < SeatCount; seat++)
            {
                if (seat == context.BotIndex) continue;

                capacity[seat] = context.Hand.Count;

                foreach (TrickManager.PlayedCard played in context.Trick.PlayedCards)
                {
                    if (played.PlayerIndex == seat) capacity[seat]--;
                }
            }

            capacity[KittySlot] = knowsDiscards ? 0 : rules.KittySize;

            return capacity;
        }

        /// <summary>Cards each seat holds once the deal is done, before any set-aside cards are taken.</summary>
        private int[] GetDealtCounts(int dealerIndex)
        {
            var dealt = new int[SeatCount];
            dealt[dealerIndex] += rules.InitialDealCount;

            foreach (DealStep step in rules.RemainingDealSteps)
            {
                dealt[(dealerIndex + step.SeatOffsetFromHakem) % SeatCount] += step.CardCount;
            }

            return dealt;
        }

        private static bool TryDeal(
            BotContext context,
            List<Card> pool,
            bool[,] isVoid,
            int[] capacity,
            Player[] players,
            List<Card> hiddenDiscards)
        {
            var open = (int[])capacity.Clone();
            var cards = new List<Card>(pool);

            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = context.RandomRange(0, i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }

            // The most limited suits go first, so the open seats do not fill with other cards.
            var suitOrder = new int[SuitCount];
            var limits = new int[SuitCount];
            for (int suit = 0; suit < SuitCount; suit++)
            {
                suitOrder[suit] = suit;
                for (int seat = 0; seat < SeatCount; seat++)
                {
                    if (capacity[seat] > 0 && isVoid[seat, suit]) limits[suit]++;
                }
            }

            Array.Sort(limits, suitOrder);
            Array.Reverse(suitOrder);

            foreach (Player player in players) player.ClearHand();
            hiddenDiscards.Clear();

            players[context.BotIndex].AddCards(context.Hand);

            foreach (int suit in suitOrder)
            {
                foreach (Card card in cards)
                {
                    if ((int)card.Suit != suit) continue;

                    int slot = PickSlot(context, suit, isVoid, open);
                    if (slot < 0) return false;

                    open[slot]--;

                    if (slot == KittySlot) hiddenDiscards.Add(card);
                    else players[slot].AddCard(card);
                }
            }

            return true;
        }

        /// <summary>Picks an allowed slot in proportion to its open places, so hand sizes stay fair.</summary>
        private static int PickSlot(BotContext context, int suit, bool[,] isVoid, int[] open)
        {
            int total = 0;

            for (int slot = 0; slot < open.Length; slot++)
            {
                if (IsAllowed(slot, suit, isVoid)) total += open[slot];
            }

            if (total == 0) return -1;

            int pick = context.RandomRange(0, total);

            for (int slot = 0; slot < open.Length; slot++)
            {
                if (!IsAllowed(slot, suit, isVoid)) continue;

                pick -= open[slot];
                if (pick < 0) return slot;
            }

            return -1;
        }

        private static bool IsAllowed(int slot, int suit, bool[,] isVoid)
        {
            return slot == KittySlot || !isVoid[slot, suit];
        }
    }
}
