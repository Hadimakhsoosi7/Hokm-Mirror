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

        // اگر خودمون کند بودیم، کارت می‌ندازیم (هنوز ساسپند نمی‌شیم)
        if (MyPlayerIndex == afkPlayer)
        {
            NetCall("Net_ChooseTrump", 0);
            return;
        }

        // 🟢 اگر ما پراکسی هستیم، بازیکنی که خوابش برده رو رسماً ساسپند می‌کنیم
        if (AmIProxyForPlayer(afkPlayer))
        {
            Debug.Log($"[Timer] Hakem {afkPlayer} timed out. Proxying SUSPEND state!");
            // با این کار بقیه گوشی‌ها بات رو فعال می‌کنن و تایمر ۶۰ ثانیه رو روشن می‌کنن
            NetCall("Net_PlayerSuspended", afkPlayer, true);
        }
    }

    private void HandlePlayCardTimeout()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;

        int afkPlayer = currentTurnIndex;

        // اگر خودمون کند بودیم، فقط اولین کارت مجاز رو می‌ندازیم
        if (MyPlayerIndex == afkPlayer)
        {
            var playable = GetPlayableCardsForPlayer(afkPlayer);
            if (playable.Count > 0)
                NetCall("Net_PlayCard", afkPlayer, playable[0].Id);
            return;
        }

        // 🟢 اگر ما پراکسی هستیم، به بقیه اعلام می‌کنیم این بازیکن AFK شده
        if (AmIProxyForPlayer(afkPlayer))
        {
            Debug.Log($"[Timer] Player {afkPlayer} timed out. Proxying SUSPEND state!");
            // این پیام به همه (از جمله Net_PlayerSuspended) می‌رسد، بات کنترل را می‌گیرد و خودش کارت می‌اندازد
            NetCall("Net_PlayerSuspended", afkPlayer, true);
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
