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
    [SerializeField] private float botMinDelay = 0.8f;
    [SerializeField] private float botMaxDelay = 2.0f;
    [SerializeField] private BotDifficulty defaultBotDifficulty = BotDifficulty.Medium;

    private bool[] isBot;
    private BotDifficulty[] botDifficulties;

    private void InitBots()
    {
        isBot = new bool[PLAYER_COUNT];
        botDifficulties = new BotDifficulty[PLAYER_COUNT];

        Debug.Log($"<color=yellow>[Bot Debug] Members.Count = {Members.Count}</color>");

        GameModeConfig currentMode = MatchmakingManager.CurrentMode;
        List<BotDifficulty> botPool = new List<BotDifficulty>();

        if (currentMode != null)
        {
            for (int i = 0; i < currentMode.easyBotCount; i++) botPool.Add(BotDifficulty.Easy);
            for (int i = 0; i < currentMode.mediumBotCount; i++) botPool.Add(BotDifficulty.Medium);
            for (int i = 0; i < currentMode.hardBotCount; i++) botPool.Add(BotDifficulty.Hard);
        }

        while (botPool.Count < 3)
        {
            botPool.Add(defaultBotDifficulty);
        }

        ShuffleList(botPool);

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
                if (botAssignIndex < botPool.Count)
                {
                    botDifficulties[i] = botPool[botAssignIndex];
                    botAssignIndex++;
                }
                else
                {
                    botDifficulties[i] = defaultBotDifficulty;
                }

                Debug.Log($"<color=orange>[Bot] Slot {i} assigned as a {botDifficulties[i]} bot</color>");
            }
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            T temp = list[i];
            int randomIndex = UnityEngine.Random.Range(i, list.Count);
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }

    public bool IsBot(int playerIndex)
    {
        return isBot != null && playerIndex >= 0 && playerIndex < isBot.Length && isBot[playerIndex];
    }

    public void TryBotAction()
    {
        if (IsCatchingUp) return;

        if (currentPhase == GamePhase.Playing && !IsBot(currentTurnIndex)) return;
        if (currentPhase == GamePhase.ChoosingTrump && !IsBot(hakemIndex)) return;

        // 🟢 جلوگیری از اجرای چند کوروتینِ همزمان برای بات (رفع باگ دو کارت انداختن)
        if (activeBotCoroutine != null)
        {
            StopCoroutine(activeBotCoroutine);
            activeBotCoroutine = null;
        }

        if (currentPhase == GamePhase.ChoosingTrump)
        {
            activeBotCoroutine = StartCoroutine(IE_BotChooseTrump());
        }
        else if (currentPhase == GamePhase.Playing)
        {
            activeBotCoroutine = StartCoroutine(IE_BotPlayCard());
        }
    }


    private IEnumerator IE_BotChooseTrump()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        if (!IsCatchingUp) yield return IEWait(delay);

        if (currentPhase != GamePhase.ChoosingTrump) yield break;

        var hand = players[hakemIndex].Hand;
        BotDifficulty difficulty = botDifficulties[hakemIndex];
        int bestSuitIndex = 0;

        switch (difficulty)
        {
            case BotDifficulty.Easy:
                bestSuitIndex = Random.Range(0, 4);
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

        Debug.Log($"<color=orange>[Bot] Hakem bot {hakemIndex} ({difficulty}) chose trump: {(Suit)bestSuitIndex}</color>");
        NetCall("Net_ChooseTrump", bestSuitIndex);
    }


    private IEnumerator IE_BotPlayCard()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        if (!IsCatchingUp) yield return IEWait(delay);

        if (currentPhase != GamePhase.Playing) yield break;
        if (currentTurnIndex < 0 || currentTurnIndex >= PLAYER_COUNT) yield break;
        if (!IsBot(currentTurnIndex)) yield break;

        var playable = GetPlayableCardsForPlayer(currentTurnIndex);
        if (playable.Count == 0) yield break;

        BotDifficulty difficulty = botDifficulties[currentTurnIndex];
        Card cardToPlay = playable[0];

        switch (difficulty)
        {
            case BotDifficulty.Easy:
                cardToPlay = playable[Random.Range(0, playable.Count)];
                break;

            case BotDifficulty.Medium:
                cardToPlay = playable.OrderByDescending(c => GetCardValue(c)).First();
                break;

            case BotDifficulty.Hard:
                cardToPlay = GetHardBotCard(playable, currentTurnIndex);
                break;
        }

        Debug.Log($"<color=orange>[Bot] Bot {currentTurnIndex} ({difficulty}) plays: {cardToPlay.ToEmojiString()}</color>");
        NetCall("Net_PlayCard", currentTurnIndex, cardToPlay.Id);
    }

    private Card GetHardBotCard(List<Card> playable, int botIndex)
    {
        if (CurrentTrick.PlayedCards.Count == 0)
        {
            return playable.OrderByDescending(c => (int)c.Rank).First();
        }

        int partnerIndex = (botIndex + 2) % 4;
        bool isPartnerWinning = CurrentTrick.GetCurrentWinningPlayerIndex() == partnerIndex;

        if (isPartnerWinning)
        {
            return playable.OrderBy(c => (int)c.Rank).First();
        }
        else
        {
            Card currentWinningCard = CurrentTrick.GetCurrentWinningCard();

            var winningCards = playable.Where(c => CanBeatCard(c, currentWinningCard, TrumpSuit)).ToList();

            if (winningCards.Count > 0)
            {
                return winningCards.OrderBy(c => (int)c.Rank).First();
            }
            else
            {
                return playable.OrderBy(c => (int)c.Rank).First();
            }
        }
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