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
            localMissedTurnsCount++;

            if (localMissedTurnsCount >= maxMissedTurnsBeforeAfk)
            {
                CardInteraction.CanAllCardsInteract = false;
                Debug.Log($"[Timer] Local Player timed out {localMissedTurnsCount} times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                Debug.Log($"[Timer] Local Player missed turn ({localMissedTurnsCount}/{maxMissedTurnsBeforeAfk}). Auto-playing.");

                var playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
                if (playable.Count > 0)
                {
                    Card randomCard = playable[Random.Range(0, playable.Count)];
                    isActionPending = true;

                    bool isOverCutLocal = false;
                    if (currentTrick.LeadSuit.HasValue && currentTrick.LeadSuit.Value != trumpSuit)
                    {
                        if (randomCard.Suit == trumpSuit)
                        {
                            Card currentWinningCard = currentTrick.GetCurrentWinningCard();
                            if (currentWinningCard != null && currentWinningCard.Suit != trumpSuit)
                                isOverCutLocal = true;
                            else if (currentWinningCard != null && currentWinningCard.Suit == trumpSuit && randomCard.Rank > currentWinningCard.Rank)
                                isOverCutLocal = true;
                        }
                    }

                    int localCutLevel = 0;
                    if (isOverCutLocal)
                    {
                        localCutLevel = validCutsInCurrentTrick + 1;
                    }

                    RunPresentationSafely(() =>
                    {
                        if (isOverCutLocal)
                        {
                            HokmAudioManager.Instance?.PlayCardCut(localCutLevel);
                            FindObjectOfType<HokmUIManager>()?.PlayCutEffectForPlayer(MyPlayerIndex);
                        }
                        else
                        {
                            HokmAudioManager.Instance?.PlayCardPlay();
                        }

                        FindObjectOfType<CardDealAnimator>()?.PlayRemoteCard(
                            MyPlayerIndex,
                            randomCard,
                            false,
                            localCutLevel,
                            false);
                    }, "TimedOutCardPrediction");

                    NetCall("Net_PlayCard", MyPlayerIndex, randomCard.Id);
                }
            }
            return;
        }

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
