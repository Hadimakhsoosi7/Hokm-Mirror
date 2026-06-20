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

    private void HandlePlayCardTimeout()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;

        int afkPlayer = currentTurnIndex;

        if (MyPlayerIndex == afkPlayer)
        {
            // کاربر یک تریک رو از دست داد
            localMissedTurnsCount++;

            if (localMissedTurnsCount >= maxMissedTurnsBeforeAfk)
            {
                CardInteraction.CanAllCardsInteract = false;
                Debug.Log($"[Timer] Local Player timed out {localMissedTurnsCount} times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                // هنوز به ۳ نرسیده، پس به صورت خودکار یک کارت براش میندازیم
                Debug.Log($"[Timer] Local Player missed turn ({localMissedTurnsCount}/{maxMissedTurnsBeforeAfk}). Auto-playing.");

                var playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
                if (playable.Count > 0)
                {
                    int randomCardId = playable[Random.Range(0, playable.Count)].Id;
                    isActionPending = true;
                    // مستقیم به سرور می‌فرستیم تا کانتر ما اینجا ریست نشه
                    NetCall("Net_PlayCard", MyPlayerIndex, randomCardId);
                }
            }
            return;
        }

        // برای پلیرهای ریموت که قطع شدن، همون لحظه اول ساسپند رو رد می‌کنیم
        if (AmIProxyForPlayer(afkPlayer))
        {
            NetCall("Net_PlayerSuspended", afkPlayer, true);
        }
    }

    private void HandleTrumpTimeout()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;

        int afkPlayer = hakemIndex;

        if (MyPlayerIndex == afkPlayer)
        {
            localMissedTurnsCount++;

            if (localMissedTurnsCount >= maxMissedTurnsBeforeAfk)
            {
                Debug.Log($"[Timer] Local Hakem timed out {localMissedTurnsCount} times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                Debug.Log($"[Timer] Local Hakem missed turn ({localMissedTurnsCount}/{maxMissedTurnsBeforeAfk}). Auto-choosing.");
                int randomSuit = Random.Range(0, 4);
                NetCall("Net_ChooseTrump", randomSuit);
            }
            return;
        }

        if (AmIProxyForPlayer(afkPlayer))
        {
            NetCall("Net_PlayerSuspended", afkPlayer, true);
        }
    }

    private bool AmIProxyForPlayer(int afkPlayerIndex)
    {
        if (MyPlayerIndex < 0 || MyPlayerIndex >= PLAYER_COUNT) return false;

        if (MyPlayerIndex == afkPlayerIndex || IsBot(MyPlayerIndex) || (hasGivenUp != null && hasGivenUp[MyPlayerIndex])) return false;

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i == afkPlayerIndex) continue;

            if (!IsBot(i) && (hasGivenUp == null || !hasGivenUp[i]))
            {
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
