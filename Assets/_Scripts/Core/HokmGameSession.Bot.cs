using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Hokm;

public partial class HokmGameSession
{
    [SerializeField] private float botMinDelay = 0.8f;
    [SerializeField] private float botMaxDelay = 2.0f;

    private bool[] isBot;

    private void InitBots()
    {
        isBot = new bool[PLAYER_COUNT];

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i < Members.Count)
            {
                isBot[i] = Members[i].Type == MemberType.Bot;
            }
            else
            {
                // اگه Member نداره، یعنی جا خالی مونده — بات حساب کن
                isBot[i] = true;
            }

            if (isBot[i])
            {
                players[i] = new Player(i, $"Bot {i}");
                Debug.Log($"<color=orange>[Bot] Slot {i} is a bot (MemberType: {(i < Members.Count ? Members[i].Type.ToString() : "N/A")})</color>");
            }
        }
    }

    public bool IsBot(int playerIndex)
    {
        return isBot != null && playerIndex >= 0 && playerIndex < isBot.Length && isBot[playerIndex];
    }

    private void TryBotAction()
    {
        if (currentPhase == GamePhase.ChoosingTrump && IsBot(hakemIndex))
        {
            IECall(IE_BotChooseTrump());
        }
        else if (currentPhase == GamePhase.Playing && IsBot(currentTurnIndex))
        {
            IECall(IE_BotPlayCard());
        }
    }

    private IEnumerator IE_BotChooseTrump()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);
        yield return IEWait(delay);

        if (currentPhase != GamePhase.ChoosingTrump) yield break;

        var hand = players[hakemIndex].Hand;
        int[] suitCount = new int[4];
        foreach (var card in hand)
            suitCount[(int)card.Suit]++;

        int bestSuit = 0;
        for (int i = 1; i < 4; i++)
            if (suitCount[i] > suitCount[bestSuit])
                bestSuit = i;

        Debug.Log($"<color=orange>[Bot] Hakem bot {hakemIndex} chose trump: {(Suit)bestSuit}</color>");
        NetCall("Net_ChooseTrump", bestSuit);
    }

    private IEnumerator IE_BotPlayCard()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);
        yield return IEWait(delay);

        if (currentPhase != GamePhase.Playing) yield break;
        if (currentTurnIndex < 0 || currentTurnIndex >= PLAYER_COUNT) yield break;
        if (!IsBot(currentTurnIndex)) yield break;

        var playable = GetPlayableCardsForPlayer(currentTurnIndex);
        if (playable.Count == 0) yield break;

        var card = playable[Random.Range(0, playable.Count)];
        Debug.Log($"<color=orange>[Bot] Bot {currentTurnIndex} plays: {card.ToEmojiString()}</color>");
        NetCall("Net_PlayCard", currentTurnIndex, card.Id);
    }
}
