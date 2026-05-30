using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    private int validCutsInCurrentTrick = 0;

    // ══ Player Requests ══
    public void RequestChooseTrump(int suitIndex)
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    public void RequestPlayCard(int cardId)
    {
        if (IsCatchingUp) return;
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
        if (!IsCatchingUp) HokmAudioManager.Instance?.PlayTrumpSelected();
        OnTrumpChosen?.Invoke(trumpSuit);
        IECall(IE_DealAndStartPlay());
        TryBotAction();
    }

    public void Net_PlayCard(int playerIndex, int cardId)
    {
        if (currentTrick == null || currentTrick.IsComplete) return;

        if (currentPhase != GamePhase.Playing) return;
        if (playerIndex != currentTurnIndex) return;

        var card = Card.FromId(cardId);
        var player = players[playerIndex];
        if (!player.HasCard(card)) return;

        bool isOverCut = false;

        if (currentTrick.LeadSuit.HasValue && currentTrick.LeadSuit.Value != trumpSuit)
        {
            if (card.Suit == trumpSuit)
            {
                Card currentWinningCard = currentTrick.GetCurrentWinningCard();

                if (currentWinningCard.Suit != trumpSuit)
                {
                    isOverCut = true;
                }
                else if (currentWinningCard.Suit == trumpSuit && card.Rank > currentWinningCard.Rank)
                {
                    isOverCut = true;
                }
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

        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);
        TurnTimerManager.I.Stop();

        OnCardPlayed?.Invoke(playerIndex, card, currentCutLevel);

        if (currentTrick.IsComplete)
        {
            // 🟢 جادوی سینک: محاسبات تترا سرور باید دقیقاً همینجا (بدون کوروتین) انجام بشه
            int winner = currentTrick.DetermineWinner();
            int winnerTeam = players[winner].TeamIndex;

            if (winnerTeam == 0) team0Tricks++; else team1Tricks++;
            trickNumber++;

            // 🟢 تریک رو درجا ریست کن تا اگر سرور در همین میلی‌ثانیه کارت بعدی رو فرستاد، تریک خالی باشه
            currentTrick = new TrickManager(trumpSuit);
            validCutsInCurrentTrick = 0;

            // حالا کارهای بصری و تاخیرها رو می‌سپاریم به کوروتین جدید
            IECall(IE_CompleteTrick_VisualsOnly(winner));
        }
        else
        {
            SetNextTurn((currentTurnIndex + 1) % PLAYER_COUNT);
        }
    }

    private IEnumerator IE_CompleteTrick_VisualsOnly(int winner)
    {
        // امتیازها و تریک‌ها در متد قبلی دقیقاً حساب شدن، اینجا فقط به UI خبر می‌دیم
        OnTrickWon?.Invoke(winner, team0Tricks, team1Tricks);

        if (!IsCatchingUp) yield return IEWait(1.5f);

        if (team0Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(0)); yield break; }
        if (team1Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(1)); yield break; }

        SetNextTurn(winner);
    }
}