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

        int afkPlayer = hakemIndex;
        int suit = 0; // همیشه پیک (یا اولین سویت) رو انتخاب کن

        // ۱. اگر ما خودمون حاکمیم و فقط خیلی کند بودیم (فریز نبودیم):
        if (MyPlayerIndex == afkPlayer)
        {
            Debug.Log($"[Timer] Trump timeout (Self) → auto: {(Suit)suit}");
            NetCall("Net_ChooseTrump", suit, true); // 🟢 اضافه شدن true
            return;
        }

        // ۲. اگر حاکم فریز شده و ما روی گوشی بقیه بازیکن‌ها هستیم:
        if (AmIProxyForPlayer(afkPlayer))
        {
            Debug.Log($"[Timer] Hakem {afkPlayer} is AFK/Frozen. Proxying auto-trump!");
            // ما از طرف حاکمِ غایب، پیام انتخاب حکم رو به سرور می‌فرستیم
            NetCall("Net_ChooseTrump", suit, true); // 🟢 اضافه شدن true
        }
    }

    private void HandlePlayCardTimeout()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;

        int afkPlayer = currentTurnIndex;
        var playable = GetPlayableCardsForPlayer(afkPlayer);
        if (playable.Count == 0) return;

        var card = playable[0]; // اولین کارت مجاز

        // ۱. اگر نوبت خودمون بوده و فقط کند بودیم (فریز نبودیم):
        if (MyPlayerIndex == afkPlayer)
        {
            Debug.Log($"[Timer] Play timeout (Self) → auto: {card.ToEmojiString()}");
            NetCall("Net_PlayCard", afkPlayer, card.Id, true); // 🟢 اضافه شدن true
            return;
        }

        // ۲. اگر بازیکن فریز شده و ما روی گوشی بقیه بازیکن‌ها هستیم:
        if (AmIProxyForPlayer(afkPlayer))
        {
            Debug.Log($"[Timer] Player {afkPlayer} is AFK/Frozen. Proxying auto-play!");
            // ما از طرف بازیکن غایب، پیام انداختن کارت رو به سرور می‌فرستیم
            NetCall("Net_PlayCard", afkPlayer, card.Id, true); // 🟢 اضافه شدن true
        }
    }

    // 🟢 متد جدید برای پیدا کردن نماینده بازیکنی که فریز/غایب است
    private bool AmIProxyForPlayer(int afkPlayerIndex)
    {
        // اگر ایندکس ما نامعتبر است کاری نمی‌کنیم
        if (MyPlayerIndex < 0 || MyPlayerIndex >= PLAYER_COUNT) return false;

        // خود بازیکن غایب (که فریز شده)، بات‌ها و انصراف‌داده‌ها نمی‌تونن نماینده باشن
        if (MyPlayerIndex == afkPlayerIndex || IsBot(MyPlayerIndex) || (hasGivenUp != null && hasGivenUp[MyPlayerIndex])) return false;

        // پیدا کردن اولین بازیکن واقعی و بیدار
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i == afkPlayerIndex) continue; // از بازیکنی که تایمرش تموم شده صرف‌نظر می‌کنیم

            if (!IsBot(i) && (hasGivenUp == null || !hasGivenUp[i]))
            {
                // اولین بازیکن بیداری که پیدا شد، اگر خودمون باشیم یعنی ما نماینده‌ایم
                return i == MyPlayerIndex;
            }
        }
        return false;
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
