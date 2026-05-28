using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    // 👇 این متغیر رو اینجا تعریف می‌کنیم تا تعداد برش‌های موفق در یک تریک رو بشمره
    private int validCutsInCurrentTrick = 0;

    // ══ Player Requests ══

    public void RequestChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    public void RequestPlayCard(int cardId)
    {
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;
        if (currentTrick == null) return;

        var card = Card.FromId(cardId);
        if (card == null || !players[MyPlayerIndex].HasCard(card)) return;

        var playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
        if (!playable.Contains(card)) return;

        NetCall("Net_PlayCard", MyPlayerIndex, cardId);
    }

    // ══ Net Receivers ══

    public void Net_ChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;

        TurnTimerManager.I.Stop();
        trumpSuit = (Suit)suitIndex;
        HokmAudioManager.Instance?.PlayTrumpSelected();
        OnTrumpChosen?.Invoke(trumpSuit);
        IECall(IE_DealAndStartPlay());
        TryBotAction();
    }

    public void Net_PlayCard(int playerIndex, int cardId)
    {
        if (currentPhase != GamePhase.Playing) return;
        if (playerIndex != currentTurnIndex) return;

        var card = Card.FromId(cardId);
        var player = players[playerIndex];
        if (!player.HasCard(card)) return;

        // 🟢 بررسی منطق "رو دست بریدن" قبل از اضافه شدن کارت به میز 🟢
        bool isOverCut = false;

        // اگر خال زمینه مشخص شده (نفر اول نیستیم) و زمینه حکم نیست
        if (currentTrick.LeadSuit.HasValue && currentTrick.LeadSuit.Value != trumpSuit)
        {
            // اگر کارتی که بازیکن انداخته حکم است
            if (card.Suit == trumpSuit)
            {
                Card currentWinningCard = currentTrick.GetCurrentWinningCard();

                // حالت اول: هنوز هیچ‌کس نبریده (این اولین برش است)
                if (currentWinningCard.Suit != trumpSuit)
                {
                    isOverCut = true;
                }
                // حالت دوم: یک نفر قبلاً بریده، آیا کارت ما از کارت برش اون بالاتره؟
                else if (currentWinningCard.Suit == trumpSuit && card.Rank > currentWinningCard.Rank)
                {
                    isOverCut = true;
                }
                // اگر ارزش کارتمون کمتر باشه (isOverCut همون false میمونه و صدای عادی پخش میشه)
            }
        }

        int currentCutLevel = 0;

        if (!IsCatchingUp)
        {
            if (isOverCut)
            {
                validCutsInCurrentTrick++;
                currentCutLevel = validCutsInCurrentTrick;
                HokmAudioManager.Instance?.PlayCardCut(currentCutLevel);
            }
            else
            {
                HokmAudioManager.Instance?.PlayCardPlay();
            }
        }
        else
        {
            if (isOverCut) validCutsInCurrentTrick++;
            currentCutLevel = validCutsInCurrentTrick;
        }

        // حالا کارت رو به منطق بازی اضافه می‌کنیم
        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);
        TurnTimerManager.I.Stop();

        // الان عدد ۱ یا ۲ یا ۳ به درستی به UI ارسال میشه
        OnCardPlayed?.Invoke(playerIndex, card, currentCutLevel);

        if (currentTrick.IsComplete)
        {
            IECall(IE_CompleteTrick());
        }
        else
        {
            SetNextTurn((currentTurnIndex + 1) % PLAYER_COUNT);
        }
    }

    private IEnumerator IE_CompleteTrick()
    {
        int winner = currentTrick.DetermineWinner();
        int winnerTeam = players[winner].TeamIndex;

        if (winnerTeam == 0) team0Tricks++; else team1Tricks++;
        trickNumber++;

        OnTrickWon?.Invoke(winner, team0Tricks, team1Tricks);

        yield return SmartWait(1.5f);

        if (team0Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(0)); yield break; }
        if (team1Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(1)); yield break; }

        currentTrick = new TrickManager(trumpSuit);
        validCutsInCurrentTrick = 0;

        SetNextTurn(winner);
    }
}