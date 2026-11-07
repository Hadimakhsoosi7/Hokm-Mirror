using System;
using System.Collections.Generic;

namespace Hokm
{
    /// <summary>One bot turn in the Liars mode: call "Liar!" or play these cards.</summary>
    public readonly struct LiarsBotDecision
    {
        public readonly bool CallLiar;
        public readonly List<int> Cards;

        public LiarsBotDecision(bool callLiar, List<int> cards)
        {
            CallLiar = callLiar;
            Cards = cards;
        }
    }

    /// <summary>
    /// Bot of the Liars mode. It only reads its own hand and public information.
    /// Only one client decides and sends the action, so the random source may be local.
    /// </summary>
    public static class LiarsBotPolicy
    {
        /// <param name="randomRange">Returns an int in [min, max).</param>
        public static LiarsBotDecision Decide(LiarsGame game, int bot, BotDifficulty difficulty, Func<int, int, int> randomRange)
        {
            if (game.IsForcedCall) return new LiarsBotDecision(true, null);

            if (game.CanCallLiar(bot) && ShouldCall(game, bot, difficulty, randomRange))
            {
                return new LiarsBotDecision(true, null);
            }

            return new LiarsBotDecision(false, ChoosePlay(game, bot, randomRange));
        }

        private static bool ShouldCall(LiarsGame game, int bot, BotDifficulty difficulty, Func<int, int, int> randomRange)
        {
            int claimed = game.LastPlay.Count;
            int truthfulInDeck = LiarsSettings.CopiesPerRank + game.Settings.JokerCount;
            if (game.Settings.DevilCard && claimed == 1) truthfulInDeck++;

            int mine = 0;
            foreach (int card in game.GetHand(bot))
            {
                if (game.IsTruthfulCard(card)) mine++;
            }

            // The claim is impossible with the cards the bot can see.
            if (claimed > truthfulInDeck - mine) return true;

            float suspicion = 0.12f + 0.18f * (claimed - 1);
            if (game.GetHand(game.LastPlayer).Count == 0) suspicion += 0.2f;
            if (mine == 0) suspicion += 0.3f;
            suspicion += 0.25f * mine / (float)Math.Max(1, truthfulInDeck);

            // A gun close to firing makes a wrong call more expensive.
            if (game.ChambersLeft(bot) <= 2) suspicion -= 0.1f;

            if (difficulty == BotDifficulty.Easy) suspicion = 0.25f;
            if (suspicion < 0.05f) suspicion = 0.05f;
            if (suspicion > 0.9f) suspicion = 0.9f;

            return randomRange(0, 100) < (int)(suspicion * 100f);
        }

        private static List<int> ChoosePlay(LiarsGame game, int bot, Func<int, int, int> randomRange)
        {
            IReadOnlyList<int> hand = game.GetHand(bot);
            var truthful = new List<int>();
            var lies = new List<int>();
            int devil = -1;

            foreach (int card in hand)
            {
                LiarsCardType type = game.GetCardType(card);
                if (type == LiarsCardType.Devil) devil = card;
                else if (type == game.Target || type == LiarsCardType.Joker) truthful.Add(card);
                else lies.Add(card);
            }

            if (devil >= 0 && (truthful.Count == 0 || randomRange(0, 100) < 35))
            {
                return new List<int> { devil };
            }

            var result = new List<int>();
            if (truthful.Count > 0)
            {
                int count = 1 + randomRange(0, Math.Min(LiarsSettings.MaxCardsPerPlay, truthful.Count));
                for (int i = 0; i < count; i++) result.Add(truthful[i]);

                // Sometimes hide a lie among the true cards.
                if (lies.Count > 0 && result.Count < LiarsSettings.MaxCardsPerPlay && randomRange(0, 100) < 15)
                {
                    result.Add(lies[randomRange(0, lies.Count)]);
                }

                return result;
            }

            if (lies.Count == 0) return game.GetFallbackPlay(bot);

            int lieCount = lies.Count > 1 && randomRange(0, 100) < 30 ? 2 : 1;
            for (int i = 0; i < lieCount; i++)
            {
                int pick = randomRange(0, lies.Count);
                result.Add(lies[pick]);
                lies.RemoveAt(pick);
            }

            return result;
        }
    }
}
