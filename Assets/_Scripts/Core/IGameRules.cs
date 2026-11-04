using System.Collections.Generic;

namespace Hokm
{
    /// <summary>One batch of cards dealt to the seat at this offset from the Hakem.</summary>
    public readonly struct DealStep
    {
        public readonly int SeatOffsetFromHakem;
        public readonly int CardCount;

        public DealStep(int seatOffsetFromHakem, int cardCount)
        {
            SeatOffsetFromHakem = seatOffsetFromHakem;
            CardCount = cardCount;
        }
    }

    /// <summary>
    /// Everything that differs between card game modes. Implementations must stay
    /// pure and deterministic, because every client of a table must get the same result.
    /// </summary>
    public interface IGameRules
    {
        int InitialDealCount { get; }
        IReadOnlyList<DealStep> RemainingDealSteps { get; }

        Deck CreateDeck(int seed);
        List<Card> GetPlayableCards(Player player, TrickManager trick);
        bool Beats(Card challenger, Card current, Suit? leadSuit, Suit trumpSuit);

        /// <summary>Call before the card is added to the trick.</summary>
        bool IsOverCut(Card card, TrickManager trick);

        bool TryGetRoundWinner(int team0Tricks, int team1Tricks, out int winningTeam);
        int GetRoundPoints(int winningTeam, int team0Tricks, int team1Tricks, int hakemTeam);
        int GetNextHakem(int hakemIndex, int hakemTeam, int winningTeam, int playerCount);
        int GetFallbackTrump(IReadOnlyList<Card> hand);
    }
}
