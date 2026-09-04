using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;
using Hokm;

public enum BotDifficulty
{
    Easy,
    Medium,
    Hard
}

public partial class HokmGameSession
{
    [Header("=== Bot Settings ===")]
    [SerializeField] private float botMinDelay = 1.0f;
    [SerializeField] private float botMaxDelay = 6.0f;
    [SerializeField] private BotDifficulty defaultBotDifficulty = BotDifficulty.Medium;

    private bool[] isBot;
    private BotDifficulty[] botDifficulties;
    private int currentBotActionToken = 0;

    private void InitBots()
    {
        isBot = new bool[PLAYER_COUNT];
        botDifficulties = new BotDifficulty[PLAYER_COUNT];

        GameModeConfig currentMode = MatchmakingManager.CurrentMode;
        List<BotDifficulty> botPool = new List<BotDifficulty>();

        if (currentMode != null)
        {
            for (int i = 0; i < currentMode.easyBotCount; i++) botPool.Add(BotDifficulty.Easy);
            for (int i = 0; i < currentMode.mediumBotCount; i++) botPool.Add(BotDifficulty.Medium);
            for (int i = 0; i < currentMode.hardBotCount; i++) botPool.Add(BotDifficulty.Hard);
        }

        while (botPool.Count < 3) botPool.Add(defaultBotDifficulty);

        ShuffleListDeterministic(botPool, GetBotAssignmentSeed());

        int botAssignIndex = 0;

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i < Members.Count)
            {
                var member = Members[i];
                isBot[i] = member == null || member.Type == MemberType.Bot;
            }
            else
            {
                isBot[i] = true;
            }

            if (isBot[i])
            {
                botDifficulties[i] = botAssignIndex < botPool.Count ? botPool[botAssignIndex++] : defaultBotDifficulty;
            }
        }
    }

    private int GetBotAssignmentSeed()
    {
        unchecked
        {
            int seed = 17;
            foreach (SessionMember member in Members
                         .Where(member => member != null)
                         .OrderBy(member => member.PlayerId))
            {
                seed = (seed * 31) + member.PlayerId;
                seed = (seed * 31) + (int)member.Type;
            }

            return seed;
        }
    }

    private void ShuffleListDeterministic<T>(List<T> list, int seed)
    {
        System.Random random = new System.Random(seed);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex = random.Next(i + 1);
            (list[i], list[randomIndex]) = (list[randomIndex], list[i]);
        }
    }

    public bool IsBot(int playerIndex)
    {
        return isBot != null && playerIndex >= 0 && playerIndex < isBot.Length && isBot[playerIndex];
    }

    private void EnableHardBotTakeover(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (isBot != null && playerIndex < isBot.Length)
        {
            isBot[playerIndex] = true;
        }

        if (botDifficulties != null && playerIndex < botDifficulties.Length)
        {
            botDifficulties[playerIndex] = BotDifficulty.Hard;
        }
    }

    private void DisableBotTakeover(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (isBot != null && playerIndex < isBot.Length)
        {
            isBot[playerIndex] = false;
        }
    }

    public void TryBotAction()
    {
        currentBotActionToken++;
        int myToken = currentBotActionToken;

        if (IsCatchingUp) return;

        int botIndex;
        if (currentPhase == GamePhase.ChoosingTrump)
            botIndex = hakemIndex;
        else if (currentPhase == GamePhase.Playing)
            botIndex = currentTurnIndex;
        else
            return;

        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) return;

        if (currentPhase == GamePhase.ChoosingTrump)
        {
            IECall(IE_BotChooseTrump(myToken, botIndex));
        }
        else if (currentPhase == GamePhase.Playing)
        {
            IECall(IE_BotPlayCard(myToken, botIndex));
        }
    }

    private IEnumerator IE_BotChooseTrump(int actionToken, int botIndex)
    {
        float delay = UnityEngine.Random.Range(botMinDelay, botMaxDelay);

        yield return IEWait(delay);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.ChoosingTrump) yield break;
        if (hakemIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        var hand = players[botIndex].Hand;
        BotDifficulty difficulty = botDifficulties[botIndex];
        int bestSuitIndex = 0;

        switch (difficulty)
        {
            case BotDifficulty.Easy:
                bestSuitIndex = UnityEngine.Random.Range(0, 4);
                break;

            case BotDifficulty.Medium:
                int[] countScores = new int[4];
                foreach (var card in hand) countScores[(int)card.Suit]++;
                bestSuitIndex = GetMaxIndex(countScores);
                break;

            case BotDifficulty.Hard:
                float[] weightedScores = new float[4];
                foreach (var card in hand)
                {
                    int suitIdx = (int)card.Suit;
                    weightedScores[suitIdx] += 1f;

                    int val = GetCardValue(card);
                    if (val == 14) weightedScores[suitIdx] += 2.0f;
                    if (val == 13) weightedScores[suitIdx] += 1.5f;
                    if (val == 12) weightedScores[suitIdx] += 1.0f;
                }
                bestSuitIndex = GetMaxIndex(weightedScores);
                break;
        }

        NetCall("Net_ChooseTrump", bestSuitIndex);
    }

    private IEnumerator IE_BotPlayCard(int actionToken, int botIndex)
    {
        float delay = UnityEngine.Random.Range(botMinDelay, botMaxDelay);

        yield return IEWait(delay);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.Playing) yield break;
        if (currentTurnIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        var playable = GetPlayableCardsForPlayer(botIndex);
        if (playable.Count == 0) yield break;

        BotDifficulty difficulty = botDifficulties[botIndex];
        Card cardToPlay = playable[0];

        switch (difficulty)
        {
            case BotDifficulty.Easy:
                cardToPlay = playable[UnityEngine.Random.Range(0, playable.Count)]; 
                break;

            case BotDifficulty.Medium:
                cardToPlay = playable.OrderByDescending(c => GetCardValue(c)).First();
                break;

            case BotDifficulty.Hard:
                cardToPlay = GetHardBotCard(playable, botIndex);
                break;
        }

        NetCall("Net_PlayCard", botIndex, cardToPlay.Id);
    }

    private Card GetHardBotCard(List<Card> playable, int botIndex)
    {
        int cardsPlayedSoFar = CurrentTrick.PlayedCards.Count;
        var botHand = players[botIndex].Hand;
        int partnerIndex = (botIndex + 2) % 4;

        // ==========================================
        // ۱. نفر اول هستیم (شروع کننده دست)
        // ==========================================
        if (cardsPlayedSoFar == 0)
        {
            // الف) آیا یار ما حاکم است؟ اگر بله، حکم‌کشی می‌کنیم!
            if (hakemIndex == partnerIndex)
            {
                var trumps = playable.Where(c => c.Suit == TrumpSuit).ToList();
                if (trumps.Count > 0)
                {
                    // بزرگترین حکم را می‌زنیم تا حکم‌های حریف را بیرون بکشیم
                    return trumps.OrderByDescending(c => (int)c.Rank).First();
                }
            }

            // ب) پیدا کردن کارت‌های «سر» (Boss Cards)
            var bossNonTrumps = playable.Where(c => c.Suit != TrumpSuit && IsCardBoss(c, botHand)).ToList();
            if (bossNonTrumps.Count > 0)
                return bossNonTrumps.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();

            var bossTrumps = playable.Where(c => c.Suit == TrumpSuit && IsCardBoss(c, botHand)).ToList();
            if (bossTrumps.Count > 0)
                return bossTrumps.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();

            // ج) اگر هیچ کارت سری نداریم، محتاطانه یک کارت بی‌ارزش می‌زنیم
            return GetBestDiscardCard(playable);
        }

        // ==========================================
        // بازی در وسط دست (Turn 2, 3, 4)
        // ==========================================
        bool isPartnerWinning = CurrentTrick.GetCurrentWinningPlayerIndex() == partnerIndex;

        // ۲. یار ما در حال حاضر سر است
        if (isPartnerWinning)
        {
            return GetBestDiscardCard(playable);
        }
        else
        {
            // ۳ و ۴. حریف سر است
            Card currentWinningCard = CurrentTrick.GetCurrentWinningCard();
            var winningCards = playable.Where(c => CanBeatCard(c, currentWinningCard, TrumpSuit)).ToList();

            if (winningCards.Count > 0)
            {
                if (cardsPlayedSoFar == 3)
                {
                    // نفر چهارم (آخرین نفر): اقتصادی‌ترین برد ممکن
                    return winningCards.OrderBy(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
                }
                else
                {
                    // نفر دوم یا سوم: بزرگترین کارتی که حریف را می‌برد
                    return winningCards.OrderByDescending(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
                }
            }
            else
            {
                // ۵. توان بردن نداریم (رد دادن)
                return GetBestDiscardCard(playable);
            }
        }
    }

    // ========================================================
    // متدهای کمکی برای هوش مصنوعی (کاملاً دترمینستیک و ریاضی)
    // ========================================================

    private bool IsCardBoss(Card card, List<Card> botHand)
    {
        int expectedHigherCards = 14 - (int)card.Rank;
        if (expectedHigherCards == 0) return true;

        int higherPlayed = playedCardsThisRound.Count(c => c.Suit == card.Suit && (int)c.Rank > (int)card.Rank);
        int higherInHand = botHand.Count(c => c.Suit == card.Suit && (int)c.Rank > (int)card.Rank);

        return (higherPlayed + higherInHand) == expectedHigherCards;
    }

    private Card GetBestDiscardCard(List<Card> playable)
    {
        var nonTrumpCards = playable.Where(c => c.Suit != TrumpSuit).ToList();

        if (nonTrumpCards.Count > 0)
        {
            var suitGroups = nonTrumpCards.GroupBy(c => c.Suit)
                                          .OrderBy(g => g.Count())
                                          .ThenBy(g => (int)g.Key);

            var targetSuit = suitGroups.First().Key;

            return nonTrumpCards.Where(c => c.Suit == targetSuit)
                                .OrderBy(c => (int)c.Rank)
                                .First();
        }

        return playable.OrderBy(c => (int)c.Rank).ThenBy(c => (int)c.Suit).First();
    }

    private int GetMaxIndex(int[] array)
    {
        int maxIdx = 0;
        for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
        return maxIdx;
    }

    private int GetMaxIndex(float[] array)
    {
        int maxIdx = 0;
        for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
        return maxIdx;
    }

    private int GetCardValue(Card card)
    {
        return (int)card.Rank;
    }

    private bool CanBeatCard(Card a, Card b, Suit trump)
    {
        if (a.Suit == b.Suit) return GetCardValue(a) > GetCardValue(b);
        if (a.Suit == trump) return true;
        return false;
    }
}
