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

        if (MyPlayerIndex == afkPlayer)
        {
            Debug.Log("[Timer] Local Hakem timed out. Suspending myself!");
            SendSuspendState(true);
            return;
        }

        if (AmIProxyForPlayer(afkPlayer))
        {
            Debug.Log($"[Timer] Hakem {afkPlayer} timed out. Proxying SUSPEND state!");
            NetCall("Net_PlayerSuspended", afkPlayer, true);
        }
    }

    private void HandlePlayCardTimeout()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;

        int afkPlayer = currentTurnIndex;

        if (MyPlayerIndex == afkPlayer)
        {
            CardInteraction.CanAllCardsInteract = false;

            Debug.Log("[Timer] Local Player timed out. Suspending myself and locking cards!");
            SendSuspendState(true);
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
