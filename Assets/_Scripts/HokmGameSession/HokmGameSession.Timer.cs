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
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;

        // 🟢 انتخاب استاتیک و بدون رندوم برای جلوگیری از تداخل RNG
        int suit = 0; // همیشه پیک (یا اولین سویت) رو انتخاب کن به عنوان جریمه
        Debug.Log($"[Timer] Trump timeout → auto: {(Suit)suit}");
        NetCall("Net_ChooseTrump", suit);
    }

    private void HandlePlayCardTimeout()
    {
        if (IsCatchingUp) return;

        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;

        var playable = GetPlayableCardsForPlayer(MyPlayerIndex);
        if (playable.Count == 0) return;

        // 🟢 انتخاب استاتیک (اولین کارت مجاز در دست) به جای استفاده از رندوم
        var card = playable[0];
        Debug.Log($"[Timer] Play timeout → auto: {card.ToEmojiString()}");

        NetCall("Net_PlayCard", MyPlayerIndex, card.Id);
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
