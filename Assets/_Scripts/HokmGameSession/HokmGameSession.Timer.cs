using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    // ══ ITimerCallback ══

    public void OnTimerExpired(TimerType timerType)
    {
        switch (timerType)
        {
            case TimerType.ChoosingTrump: HandleTrumpTimeout(); break;
            case TimerType.PlayingCard: HandlePlayCardTimeout(); break;
        }
    }

    private void HandleTrumpTimeout()
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;

        int suit = UnityEngine.Random.Range(0, 4);
        Debug.Log($"[Timer] Trump timeout → auto: {(Suit)suit}");
        NetCall("Net_ChooseTrump", suit);
    }

    private void HandlePlayCardTimeout()
    {
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;

        var playable = GetPlayableCardsForPlayer(MyPlayerIndex);
        if (playable.Count == 0) return;

        var card = playable[UnityEngine.Random.Range(0, playable.Count)];
        Debug.Log($"[Timer] Play timeout → auto: {card.ToEmojiString()}");

        // ۱. ارسال برای بقیه
        NetCall("Net_PlayCard", MyPlayerIndex, card.Id);

        // ۲. اجرای محلی برای خودمون (چون Tetra خودکار برای خودت نمیفرسته)
        Net_PlayCard(MyPlayerIndex, card.Id);
    }

    // ══ Helpers ══

    public List<Card> GetPlayableCardsForPlayer(int idx)
    {
        if (currentPhase != GamePhase.Playing) return new List<Card>();
        if (players == null || idx < 0 || idx >= players.Length) return new List<Card>();
        if (idx != currentTurnIndex) return new List<Card>();
        return players[idx].GetPlayableCards(currentTrick?.LeadSuit);
    }

    public void RequestNextRound() { /* auto-managed */ }
}
