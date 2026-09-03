using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    [Header("=== AFK Timer Safety (HOKM-003) ===")]
    [SerializeField, Min(1f)] private float remoteTimeoutTakeoverDelay = 6f;

    private int gameplayTimerContextSequence;
    private int activeGameplayTimerContextId;
    private int activeGameplayTimerPlayerIndex = -1;
    private TimerType activeGameplayTimerType;

    private sealed class BoundTurnTimerCallback : ITimerCallback
    {
        private readonly HokmGameSession session;
        private readonly TimerType expectedType;
        private readonly int expectedPlayerIndex;
        private readonly int contextId;
        private readonly int turnToken;

        public BoundTurnTimerCallback(
            HokmGameSession session,
            TimerType expectedType,
            int expectedPlayerIndex,
            int contextId,
            int turnToken)
        {
            this.session = session;
            this.expectedType = expectedType;
            this.expectedPlayerIndex = expectedPlayerIndex;
            this.contextId = contextId;
            this.turnToken = turnToken;
        }

        public void OnTimerExpired(TimerType timerType)
        {
            if (session == null) return;

            session.HandleBoundTimerExpired(
                timerType,
                expectedType,
                expectedPlayerIndex,
                contextId,
                turnToken);
        }
    }

    // ══ ITimerCallback ══

    public void OnTimerExpired(TimerType timerType)
    {
        // Every gameplay timer is started with BoundTurnTimerCallback. Ignoring
        // an unbound callback is safer than applying it to a mutable
        // currentTurnIndex and accidentally suspending the next player.
        Debug.LogWarning(
            $"[HOKM-003][Timer] Ignored unbound expiry callback. Type={timerType}.");
    }

    private void ResetGameplayTimerContext()
    {
        gameplayTimerContextSequence = 0;
        activeGameplayTimerContextId = 0;
        activeGameplayTimerPlayerIndex = -1;
        activeGameplayTimerType = default(TimerType);
    }

    private int NextGameplayTimerContextId()
    {
        unchecked
        {
            gameplayTimerContextSequence++;
            if (gameplayTimerContextSequence <= 0)
            {
                gameplayTimerContextSequence = 1;
            }
        }

        return gameplayTimerContextSequence;
    }

    private void StartGameplayTimer(
        TimerType timerType,
        float duration,
        int expectedPlayerIndex)
    {
        int contextId = NextGameplayTimerContextId();

        activeGameplayTimerContextId = contextId;
        activeGameplayTimerPlayerIndex = expectedPlayerIndex;
        activeGameplayTimerType = timerType;

        TurnTimerManager.I.StartTimer(
            timerType,
            duration,
            new BoundTurnTimerCallback(
                this,
                timerType,
                expectedPlayerIndex,
                contextId,
                currentTurnToken));
    }

    private void StopGameplayTimer()
    {
        // Invalidating our context as well as TurnTimerManager's generation
        // gives the game-state layer an independent stale-callback guard.
        NextGameplayTimerContextId();
        activeGameplayTimerContextId = 0;
        activeGameplayTimerPlayerIndex = -1;
        TurnTimerManager.I.Stop();
    }

    private void HandleBoundTimerExpired(
        TimerType timerType,
        TimerType expectedType,
        int expectedPlayerIndex,
        int contextId,
        int expectedTurnToken)
    {
        bool contextMatches =
            contextId == gameplayTimerContextSequence &&
            contextId == activeGameplayTimerContextId &&
            timerType == expectedType &&
            timerType == activeGameplayTimerType &&
            expectedPlayerIndex == activeGameplayTimerPlayerIndex;

        bool stateMatches = timerType == TimerType.PlayingCard
            ? currentPhase == GamePhase.Playing &&
              currentTurnIndex == expectedPlayerIndex &&
              currentTurnToken == expectedTurnToken
            : timerType == TimerType.ChoosingTrump &&
              currentPhase == GamePhase.ChoosingTrump &&
              hakemIndex == expectedPlayerIndex;

        if (!contextMatches || !stateMatches)
        {
            Debug.LogWarning(
                $"[HOKM-003][Timer] Ignored stale expiry. " +
                $"Type={timerType}, ExpectedPlayer={expectedPlayerIndex}, " +
                $"CurrentPlayer={currentTurnIndex}, Context={contextId}, " +
                $"ActiveContext={activeGameplayTimerContextId}, " +
                $"ExpectedTurn={expectedTurnToken}, CurrentTurn={currentTurnToken}.");
            return;
        }

        // The callback is one-shot. Keep gameplayTimerContextSequence unchanged
        // so a delayed proxy fallback can prove that no newer timer was started.
        activeGameplayTimerContextId = 0;
        activeGameplayTimerPlayerIndex = -1;

        switch (timerType)
        {
            case TimerType.ChoosingTrump:
                HandleTrumpTimeout(expectedPlayerIndex, contextId);
                break;
            case TimerType.PlayingCard:
                HandlePlayCardTimeout(
                    expectedPlayerIndex,
                    contextId,
                    expectedTurnToken);
                break;
        }
    }

    private void HandlePlayCardTimeout(
        int afkPlayer,
        int timeoutContextId,
        int timeoutTurnToken)
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;
        if (currentTurnIndex != afkPlayer || currentTurnToken != timeoutTurnToken) return;

        if (MyPlayerIndex == afkPlayer)
        {
            if (HandlePendingLocalCardAtTurnTimeout())
            {
                Debug.LogWarning(
                    "[HOKM-006][Timer] Turn expired while the played card echo was pending; " +
                    "the exact same card was retried and no second card was selected.");
                return;
            }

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
                    // Auto-play is still a local predicted action. Track it through
                    // the same echo/retry/rollback path as a manually selected card
                    // so a lost deterministic echo cannot leave input locked.
                    BeginPendingLocalCardAction(randomCard.Id);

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

        ScheduleRemoteTimeoutTakeover(
            TimerType.PlayingCard,
            afkPlayer,
            timeoutContextId,
            timeoutTurnToken);
    }

    private void HandleTrumpTimeout(int afkPlayer, int timeoutContextId)
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (hakemIndex != afkPlayer) return;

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

        ScheduleRemoteTimeoutTakeover(
            TimerType.ChoosingTrump,
            afkPlayer,
            timeoutContextId,
            currentTurnToken);
    }

    private void ScheduleRemoteTimeoutTakeover(
        TimerType timerType,
        int afkPlayerIndex,
        int timeoutContextId,
        int timeoutTurnToken)
    {
        if (!AmIProxyForPlayer(afkPlayerIndex)) return;

        IECall(IE_TryRemoteTimeoutTakeover(
            timerType,
            afkPlayerIndex,
            timeoutContextId,
            timeoutTurnToken));
    }

    private IEnumerator IE_TryRemoteTimeoutTakeover(
        TimerType timerType,
        int afkPlayerIndex,
        int timeoutContextId,
        int timeoutTurnToken)
    {
        // The owner and proxy receive expiry at nearly the same time. Give the
        // owner's auto-play/retry packet enough time to arrive before enabling
        // bot takeover. HOKM-006 rolls a lost prediction back after five seconds.
        // Do not consume this grace window while historical ticks are replayed.
        float remainingDelay = Mathf.Max(1f, remoteTimeoutTakeoverDelay);
        while (remainingDelay > 0f)
        {
            yield return true;
            if (!IsCatchingUp)
            {
                remainingDelay -= DeltaTime;
            }
        }

        if (gameplayTimerContextSequence != timeoutContextId) yield break;
        if (IsBot(afkPlayerIndex)) yield break;
        if (hasGivenUp != null && hasGivenUp[afkPlayerIndex]) yield break;

        bool sameTimedOutState = timerType == TimerType.PlayingCard
            ? currentPhase == GamePhase.Playing &&
              currentTurnIndex == afkPlayerIndex &&
              currentTurnToken == timeoutTurnToken
            : timerType == TimerType.ChoosingTrump &&
              currentPhase == GamePhase.ChoosingTrump &&
              hakemIndex == afkPlayerIndex;

        if (!sameTimedOutState || !AmIProxyForPlayer(afkPlayerIndex)) yield break;

        Debug.LogWarning(
            $"[HOKM-003][AFK] Player {afkPlayerIndex} did not recover after " +
            $"{remoteTimeoutTakeoverDelay:F1}s; proxy bot takeover requested.");
        NetCall("Net_PlayerSuspended", afkPlayerIndex, true);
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
