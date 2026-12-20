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
    private int[] consecutiveMissedTurnCounts;
    private bool[] timedOutActionPending;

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
        GameLog.LogWarning(
            $"[HOKM-003][Timer] Ignored unbound expiry callback. Type={timerType}.");
    }

    private void ResetGameplayTimerContext()
    {
        gameplayTimerContextSequence = 0;
        activeGameplayTimerContextId = 0;
        activeGameplayTimerPlayerIndex = -1;
        activeGameplayTimerType = default(TimerType);
        consecutiveMissedTurnCounts = new int[PLAYER_COUNT];
        timedOutActionPending = new bool[PLAYER_COUNT];
        localMissedTurnsCount = 0;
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
        // The tutorial never hurries or auto-plays for the player.
        if (TutorialSkipsTimer(expectedPlayerIndex)) return;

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

        bool stateMatches = IsTimedOutStateCurrent(timerType, expectedPlayerIndex, expectedTurnToken);

        if (!contextMatches || !stateMatches)
        {
            GameLog.LogWarning(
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
            case TimerType.Bidding:
                HandleBidTimeout(expectedPlayerIndex, contextId, expectedTurnToken);
                break;
            case TimerType.ExchangingKitty:
                HandleKittyTimeout(expectedPlayerIndex, contextId);
                break;
            case TimerType.LiarsTurn:
                HandleLiarsTurnTimeout(expectedPlayerIndex, contextId, expectedTurnToken);
                break;
        }
    }

    private bool IsTimedOutStateCurrent(TimerType timerType, int playerIndex, int turnToken)
    {
        switch (timerType)
        {
            case TimerType.PlayingCard:
                return currentPhase == GamePhase.Playing &&
                       currentTurnIndex == playerIndex &&
                       currentTurnToken == turnToken;
            case TimerType.ChoosingTrump:
                return currentPhase == GamePhase.ChoosingTrump &&
                       hakemIndex == playerIndex;
            case TimerType.Bidding:
                return currentPhase == GamePhase.Bidding &&
                       currentTurnIndex == playerIndex &&
                       currentTurnToken == turnToken;
            case TimerType.ExchangingKitty:
                return IsKittyExchangeOpen &&
                       hakemIndex == playerIndex;
            case TimerType.LiarsTurn:
                return currentPhase == GamePhase.LiarsPlaying &&
                       currentTurnIndex == playerIndex &&
                       currentTurnToken == turnToken;
            default:
                return false;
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

        int missedTurnCount = RegisterTimedOutAction(afkPlayer);

        // Expiry is one-shot. Even the owner may lose its final echo or suspend request.
        if (!IsTutorial)
            IECall(IE_RecoverExpiredCardTurn(afkPlayer, timeoutContextId, timeoutTurnToken, missedTurnCount));

        if (MyPlayerIndex == afkPlayer)
        {
            if (HandlePendingLocalCardAtTurnTimeout())
            {
                GameLog.LogWarning(
                    "[HOKM-006][Timer] Turn expired while the played card echo was pending; " +
                    $"the exact same card was retried. Missed={missedTurnCount}/" +
                    $"{Mathf.Max(1, maxMissedTurnsBeforeAfk)}.");
                return;
            }

            if (missedTurnCount >= Mathf.Max(1, maxMissedTurnsBeforeAfk))
            {
                CardInteraction.CanAllCardsInteract = false;
                GameLog.Log($"[Timer] Local Player timed out {missedTurnCount} consecutive times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                GameLog.Log($"[Timer] Local Player missed turn ({missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}). Auto-playing without AFK suspend.");

                var playable = gameRules.GetPlayableCards(players[MyPlayerIndex], currentTrick);
                if (playable.Count > 0)
                {
                    // Use the same deterministic fallback as the proxy client.
                    // If the owner's packet is delayed, both paths now propose
                    // the exact same action instead of racing different cards.
                    Card fallbackCard = playable[0];
                    // Auto-play is still a local predicted action. Track it through
                    // the same echo/retry/rollback path as a manually selected card
                    // so a lost deterministic echo cannot leave input locked.
                    BeginPendingLocalCardAction(fallbackCard.Id);

                    bool isOverCutLocal = gameRules.IsOverCut(fallbackCard, currentTrick);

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
                        }
                        else
                        {
                            HokmAudioManager.Instance?.PlayCardPlay();
                        }

                        DealAnimator?.PlayRemoteCard(
                            MyPlayerIndex,
                            fallbackCard,
                            false,
                            localCutLevel,
                            false);
                    }, "TimedOutCardPrediction");

                    NetCall("Net_PlayCard", MyPlayerIndex, fallbackCard.Id);
                }
            }
            return;
        }

        ScheduleRemoteTimeoutTakeover(
            TimerType.PlayingCard,
            afkPlayer,
            timeoutContextId,
            timeoutTurnToken,
            missedTurnCount);
    }

    private const float CardRecoveryInterval = 3f;

    private float CardTakeoverTime()
    {
        return TurnTimerManager.I.DeadlineGameTime + TurnTimerManager.ExpiryGraceSeconds
            + Mathf.Max(1f, remoteTimeoutTakeoverDelay);
    }

    private IEnumerator IE_RecoverExpiredCardTurn(int playerIndex, int contextId, int turnToken, int missedTurns)
    {
        // Expiry callbacks can run on different ticks after a reconnect. Anchor
        // every retry to the shared turn deadline, never to a local callback.
        float firstRetryAt = CardTakeoverTime() + CardRecoveryInterval;
        int nextSlot = Time < firstRetryAt ? 0 : (int)((Time - firstRetryAt) / CardRecoveryInterval) + 1;

        while (true)
        {
            yield return true;
            if (gameplayTimerContextSequence != contextId ||
                !IsTimedOutStateCurrent(TimerType.PlayingCard, playerIndex, turnToken)) yield break;
            if (Time < firstRetryAt + nextSlot * CardRecoveryInterval) continue;
            int slot = nextSlot++;
            if (IsCatchingUp || IsSessionPlayback || !Tetra.TetraServer.IsOnline) continue;
            int sender = GetCardRecoverySender(slot);
            if (sender < 0 || sender != MyPlayerIndex) continue;

            float queued = BufferedSessionDelay;
            if (queued >= CardRecoveryInterval) continue;
            if (queued > 0f)
            {
                yield return IEWaitUnScaled(queued);
                if (gameplayTimerContextSequence != contextId ||
                    !IsTimedOutStateCurrent(TimerType.PlayingCard, playerIndex, turnToken)) yield break;
                if (Time >= firstRetryAt + nextSlot * CardRecoveryInterval ||
                    IsCatchingUp || IsSessionPlayback || !Tetra.TetraServer.IsOnline) continue;
                if (GetCardRecoverySender(slot) != sender) continue;
            }

            GameLog.LogWarning(
                $"[TurnRecovery] P{MyPlayerIndex} retrying expired turn {turnToken} for P{playerIndex}, slot={slot}.");
            if (playerIndex == MyPlayerIndex && RetryPendingLocalCardAction("expired turn recovery")) continue;
            TryProxyResolveTimedOutAction(TimerType.PlayingCard, playerIndex, missedTurns);
        }
    }

    private int GetCardRecoverySender(int slot)
    {
        // A silent proxy may still appear connected. Rotate through live clients,
        // using a suspended client only if there are no active humans left.
        int suspended = -1;
        for (int step = 1; step <= PLAYER_COUNT; step++)
        {
            int seat = (slot + step) % PLAYER_COUNT;
            if (seat >= Members.Count) continue;
            var member = Members[seat];
            if (member == null || member.Type != Tetra.MemberType.Player || member.Left || member.Giveup ||
                (hasGivenUp != null && hasGivenUp[seat])) continue;
            if (!IsBot(seat)) return seat;
            if (suspended < 0) suspended = seat;
        }
        return suspended;
    }

    private void HandleTrumpTimeout(int afkPlayer, int timeoutContextId)
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (hakemIndex != afkPlayer) return;

        int missedTurnCount = RegisterTimedOutAction(afkPlayer);

        if (MyPlayerIndex == afkPlayer)
        {
            if (missedTurnCount >= Mathf.Max(1, maxMissedTurnsBeforeAfk))
            {
                GameLog.Log($"[Timer] Local Hakem timed out {missedTurnCount} consecutive times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                GameLog.Log($"[Timer] Local Hakem missed turn ({missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}). Auto-choosing without AFK suspend.");
                int fallbackSuit = GetDeterministicFallbackTrump(afkPlayer);
                NetCall("Net_ChooseTrump", fallbackSuit);
            }
            return;
        }

        ScheduleRemoteTimeoutTakeover(
            TimerType.ChoosingTrump,
            afkPlayer,
            timeoutContextId,
            currentTurnToken,
            missedTurnCount);
    }

    private void ScheduleRemoteTimeoutTakeover(
        TimerType timerType,
        int afkPlayerIndex,
        int timeoutContextId,
        int timeoutTurnToken,
        int missedTurnCount)
    {
        // From 1.83 all observers wait, since the proxy may change during the grace period.
        if (!MatchmakingManager.UsesTeamLobby && !AmIProxyForPlayer(afkPlayerIndex)) return;
        IECall(IE_TryRemoteTimeoutTakeover(
            timerType,
            afkPlayerIndex,
            timeoutContextId,
            timeoutTurnToken,
            missedTurnCount));
    }

    private IEnumerator IE_TryRemoteTimeoutTakeover(
        TimerType timerType,
        int afkPlayerIndex,
        int timeoutContextId,
        int timeoutTurnToken,
        int missedTurnCount)
    {
        // The owner and proxy receive expiry at nearly the same time. Give the
        // owner's auto-play/retry packet enough time to arrive before enabling
        // bot takeover. HOKM-006 rolls a lost prediction back after five seconds.
        if (timerType == TimerType.PlayingCard && !IsTutorial)
        {
            // A late first takeover must not race a later recovery or suspend
            // a player based on a deadline that elapsed during replay.
            float takeoverAt = CardTakeoverTime();
            if (Time >= takeoverAt) yield break;
            while (Time < takeoverAt) yield return true;
            if (IsCatchingUp || IsSessionPlayback) yield break;
            float queued = BufferedSessionDelay;
            if (queued >= CardRecoveryInterval) yield break;
            if (queued > 0f) yield return IEWaitUnScaled(queued);
            if (Time >= takeoverAt + CardRecoveryInterval) yield break;
            if (IsCatchingUp || IsSessionPlayback || !Tetra.TetraServer.IsOnline) yield break;
        }
        else
        {
            float remainingDelay = Mathf.Max(1f, remoteTimeoutTakeoverDelay);
            while (remainingDelay > 0f)
            {
                yield return true;
                if (!IsCatchingUp) remainingDelay -= DeltaTime;
            }
        }

        if (gameplayTimerContextSequence != timeoutContextId) yield break;
        if (!MatchmakingManager.UsesTeamLobby &&
            (IsBot(afkPlayerIndex) || (hasGivenUp != null && hasGivenUp[afkPlayerIndex]))) yield break;
        if (!IsSameMissedTurnCount(afkPlayerIndex, missedTurnCount)) yield break;

        bool sameTimedOutState = IsTimedOutStateCurrent(timerType, afkPlayerIndex, timeoutTurnToken);

        if (!sameTimedOutState || !AmIProxyForPlayer(afkPlayerIndex)) yield break;

        // A lost bot action has no human owner to retry it.
        if (IsBot(afkPlayerIndex))
        {
            TryProxyResolveTimedOutAction(timerType, afkPlayerIndex, missedTurnCount);
            yield break;
        }

        int afkThreshold = Mathf.Max(1, maxMissedTurnsBeforeAfk);
        if (missedTurnCount >= afkThreshold)
        {
            GameLog.LogWarning(
                $"[HOKM-003][AFK] Player {afkPlayerIndex} missed " +
                $"{missedTurnCount} consecutive turns; proxy bot takeover requested.");
            NetCall("Net_PlayerSuspended", afkPlayerIndex, true);
            yield break;
        }

        // On misses one and two, keep the match moving without marking the
        // human as suspended. The AFK overlay is therefore reserved for the
        // configured consecutive-miss threshold.
        TryProxyResolveTimedOutAction(timerType, afkPlayerIndex, missedTurnCount);
    }

    private int RegisterTimedOutAction(int playerIndex)
    {
        EnsureMissedTurnTracking();
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return 0;

        if (!timedOutActionPending[playerIndex])
        {
            if (playerIndex == MyPlayerIndex && !IsTutorial && !IsSessionPlayback && !IsCatchingUp)
                AnalyticsManager.Track("match_timeout", new { phase = currentPhase.ToString() });
            consecutiveMissedTurnCounts[playerIndex]++;
            timedOutActionPending[playerIndex] = true;
        }

        if (playerIndex == MyPlayerIndex)
        {
            localMissedTurnsCount = consecutiveMissedTurnCounts[playerIndex];
        }

        return consecutiveMissedTurnCounts[playerIndex];
    }

    private void RecordAcceptedTurnAction(int playerIndex)
    {
        EnsureMissedTurnTracking();
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (timedOutActionPending[playerIndex])
        {
            // This action resolves a turn whose deadline already expired. Keep
            // the miss count, but allow the next timely turn to reset it.
            timedOutActionPending[playerIndex] = false;
        }
        else if (!IsBot(playerIndex))
        {
            consecutiveMissedTurnCounts[playerIndex] = 0;
        }

        if (playerIndex == MyPlayerIndex)
        {
            localMissedTurnsCount = consecutiveMissedTurnCounts[playerIndex];
        }
    }

    private void ResetConsecutiveMissedTurnsForPlayer(int playerIndex)
    {
        EnsureMissedTurnTracking();
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        consecutiveMissedTurnCounts[playerIndex] = 0;
        timedOutActionPending[playerIndex] = false;

        if (playerIndex == MyPlayerIndex)
        {
            localMissedTurnsCount = 0;
        }
    }

    private bool IsSameMissedTurnCount(int playerIndex, int expectedCount)
    {
        EnsureMissedTurnTracking();
        return playerIndex >= 0 &&
               playerIndex < PLAYER_COUNT &&
               consecutiveMissedTurnCounts[playerIndex] == expectedCount &&
               timedOutActionPending[playerIndex];
    }

    private void EnsureMissedTurnTracking()
    {
        if (consecutiveMissedTurnCounts == null ||
            consecutiveMissedTurnCounts.Length != PLAYER_COUNT)
        {
            consecutiveMissedTurnCounts = new int[PLAYER_COUNT];
        }

        if (timedOutActionPending == null ||
            timedOutActionPending.Length != PLAYER_COUNT)
        {
            timedOutActionPending = new bool[PLAYER_COUNT];
        }
    }

    private void TryProxyResolveTimedOutAction(
        TimerType timerType,
        int playerIndex,
        int missedTurnCount)
    {
        try
        {
            if (timerType == TimerType.PlayingCard)
            {
                List<Card> playable = GetPlayableCardsForPlayer(playerIndex);
                if (playable.Count == 0) return;

                Card fallbackCard = playable[0];
                GameLog.LogWarning(
                    $"[HOKM-003][AFK] Proxy auto-playing for P{playerIndex} " +
                    $"without suspend. Missed={missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}, " +
                    $"Card={fallbackCard.Id}.");
                NetCall("Net_PlayCard", playerIndex, fallbackCard.Id);
                return;
            }

            if (timerType == TimerType.ChoosingTrump)
            {
                int fallbackSuit = GetDeterministicFallbackTrump(playerIndex);
                GameLog.LogWarning(
                    $"[HOKM-003][AFK] Proxy choosing trump for P{playerIndex} " +
                    $"without suspend. Missed={missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}, " +
                    $"Suit={fallbackSuit}.");
                NetCall("Net_ChooseTrump", fallbackSuit);
                return;
            }

            if (timerType == TimerType.Bidding)
            {
                int fallbackBid = GetFallbackBid();
                GameLog.LogWarning(
                    $"[Bidding] Proxy bidding for P{playerIndex} without suspend. " +
                    $"Missed={missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}, Bid={fallbackBid}.");
                NetCall("Net_PlaceBid", playerIndex, fallbackBid);
                return;
            }

            if (timerType == TimerType.LiarsTurn)
            {
                GameLog.LogWarning(
                    $"[Liars] Proxy playing for P{playerIndex} without suspend. " +
                    $"Missed={missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}.");
                SendLiarsFallback(playerIndex);
                return;
            }

            if (timerType == TimerType.ExchangingKitty)
            {
                GameLog.LogWarning(
                    $"[Kitty] Proxy setting cards aside for P{playerIndex} without suspend. " +
                    $"Missed={missedTurnCount}/{Mathf.Max(1, maxMissedTurnsBeforeAfk)}.");
                NetCall("Net_DiscardKitty", playerIndex, GetFallbackDiscards(playerIndex));
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogError(
                $"[HOKM-003][AFK] Proxy fallback failed for P{playerIndex}.");
            Debug.LogException(exception);
        }
    }

    private int GetDeterministicFallbackTrump(int playerIndex)
    {
        if (players == null || playerIndex < 0 || playerIndex >= players.Length)
        {
            return 0;
        }

        return gameRules.GetFallbackTrump(players[playerIndex].Hand);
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
        return TutorialFilterPlayable(idx, gameRules.GetPlayableCards(players[idx], currentTrick));
    }

    public void RequestNextRound() { /* auto-managed */ }
}
