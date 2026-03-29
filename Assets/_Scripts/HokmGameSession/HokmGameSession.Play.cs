using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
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

        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);
        TurnTimerManager.I.Stop();
        HokmAudioManager.Instance?.PlayCardPlay();
        OnCardPlayed?.Invoke(playerIndex, card);

        if (currentTrick.IsComplete)
        {
            IECall(IE_CompleteTrick());
        }
        else
        {
            currentTurnIndex = (currentTurnIndex + 1) % PLAYER_COUNT;
            OnTurnChanged?.Invoke(currentTurnIndex);
            TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
            TryBotAction();
        }
    }

    private IEnumerator IE_CompleteTrick()
    {
        int winner = currentTrick.DetermineWinner();
        int winnerTeam = players[winner].TeamIndex;

        var winningCard = currentTrick.GetWinningCard();
        if (winningCard.Suit == trumpSuit && currentTrick.LeadSuit != trumpSuit)
        {
            HokmAudioManager.Instance?.PlayCardCut();
        }

        if (winnerTeam == 0) team0Tricks++; else team1Tricks++;
        trickNumber++;

        OnTrickWon?.Invoke(winner, team0Tricks, team1Tricks);
        yield return IEWait(1.5f);

        if (team0Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(0)); yield break; }
        if (team1Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(1)); yield break; }

        currentTrick = new TrickManager(trumpSuit);
        currentTurnIndex = winner;
        OnTurnChanged?.Invoke(currentTurnIndex);
        TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
        TryBotAction();
    }

}
