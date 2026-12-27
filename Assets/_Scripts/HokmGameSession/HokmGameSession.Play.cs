using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    private int validCutsInCurrentTrick = 0;

    [Header("=== Play Card Echo (HOKM-006) ===")]
    [SerializeField, Min(0.5f)] private float playCardEchoRetrySeconds = 1.5f;
    [SerializeField, Min(1f)] private float playCardEchoTimeoutSeconds = 5f;

    private bool isActionPending = false;
    private int currentTurnToken = 0;
    private int localPlayActionSequence = 0;
    private int pendingPlayActionId = 0;
    private int pendingPlayCardId = -1;
    private int pendingPlayTurnToken = -1;
    private int pendingPlaySendAttempts = 0;
    private Coroutine pendingPlayEchoCoroutine;

    private CardDealAnimator cachedDealAnimator;

    /// <summary>Scene lookup done once; searches again only if the animator was destroyed.</summary>
    private CardDealAnimator DealAnimator
    {
        get
        {
            if (cachedDealAnimator == null) cachedDealAnimator = FindObjectOfType<CardDealAnimator>();
            return cachedDealAnimator;
        }
    }

    private bool CanUseLocalCardInteractions()
    {
        return (currentPhase == GamePhase.Playing ||
                (IsLiarsMode && currentPhase == GamePhase.LiarsPlaying)) &&
               !IsCatchingUp &&
               !isActionPending &&
               MyPlayerIndex >= 0 &&
               MyPlayerIndex < PLAYER_COUNT &&
               !IsBot(MyPlayerIndex) &&
               (hasGivenUp == null || !hasGivenUp[MyPlayerIndex]);
    }

    [Header("=== ReDeal Safety ===")]
    [SerializeField, Min(0f)] private float reDealMinimumRemainingSeconds = 5f;
    [SerializeField, Min(1f)] private float reDealPendingTimeoutSeconds = 10f;

    public event System.Action<string> OnReDealRequestFailed;

    private bool reDealPending;
    private float reDealPendingUntil;

    // The timeout keeps a lost Net_ReDeal echo from locking trump selection.
    private bool IsReDealPending =>
        reDealPending && UnityEngine.Time.realtimeSinceStartup < reDealPendingUntil;

    private void ClearReDealPending()
    {
        reDealPending = false;
    }

    private void FailReDealRequest(string message)
    {
        ClearReDealPending();
        InvokeGameEventSafely(OnReDealRequestFailed, nameof(OnReDealRequestFailed), message);
    }

    public void RequestChooseTrump(int suitIndex)
    {
        if (IsCatchingUp) return;
        if (IsReDealPending) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        if (suitIndex < (int)Suit.Clubs || suitIndex > (int)Suit.Spades) return;
        if (!TutorialAllowsTrump(suitIndex)) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    public void RequestPlayCard(int cardId)
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;
        if (currentTrick == null) return;
        if (isActionPending) return;

        var card = Card.FromId(cardId);
        if (card == null || !players[MyPlayerIndex].HasCard(card)) return;

        var playable = gameRules.GetPlayableCards(players[MyPlayerIndex], currentTrick);
        if (!playable.Contains(card))
        {
            if (!IsTutorial && !IsSessionPlayback) PlayerEngagementAnalytics.InvalidCard();
            return;
        }
        if (!TutorialAllowsCard(card)) return;

        BeginPendingLocalCardAction(cardId);

        // محاسبه اینکه آیا برش است یا نه
        bool isOverCutLocal = gameRules.IsOverCut(card, currentTrick);

        // Presentation prediction must never prevent the authoritative packet from being sent.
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
                card,
                false,
                localCutLevel,
                false);
        }, "LocalCardPrediction");

        // Keep the optimistic visual, but treat the deterministic Net_PlayCard
        // echo as the commit. The wire signature stays unchanged for backwards
        // compatibility with already released clients.
        try
        {
            NetCall("Net_PlayCard", MyPlayerIndex, cardId);
        }
        catch (System.Exception exception)
        {
            RollbackPendingLocalCardAction("initial send failed");
            Debug.LogError("[HOKM-006][PlayCard] Initial send failed; prediction rolled back.");
            Debug.LogException(exception);
        }
    }

    public void Net_ChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (suitIndex < (int)Suit.Clubs || suitIndex > (int)Suit.Spades) return;
        if (hakemIndex < 0 || hakemIndex >= PLAYER_COUNT) return;

        RecordAcceptedTurnAction(hakemIndex);
        StopGameplayTimer();
        trumpSuit = (Suit)suitIndex;
        roundTrumpSuit = trumpSuit;
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayTrumpSelected();
        }, "TrumpSelectedAudio");
        InvokeGameEventSafely(OnTrumpChosen, nameof(OnTrumpChosen), trumpSuit);
        IECall(IE_DealAndStartPlay());
        TryBotAction();
    }

    public void Net_PlayCard(int playerIndex, int cardId)
    {
        if (currentTrick == null || currentTrick.IsComplete) return;

        if (currentPhase != GamePhase.Playing) return;
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;
        if (playerIndex != currentTurnIndex) return;
        if (cardId < 0 || cardId >= 52) return;
        if (players == null || playerIndex >= players.Length || players[playerIndex] == null) return;

        var card = Card.FromId(cardId);
        var player = players[playerIndex];
        if (!player.HasCard(card))
        {
            return;
        }

        List<Card> playableCards = gameRules.GetPlayableCards(player, currentTrick);
        if (!playableCards.Contains(card)) return;

        RecordAcceptedTurnAction(playerIndex);

        if (playerIndex == MyPlayerIndex && isActionPending)
        {
            bool matchesPrediction =
                pendingPlayCardId == cardId &&
                pendingPlayTurnToken == currentTurnToken;

            if (matchesPrediction)
            {
                CompletePendingLocalCardAction("deterministic echo");
            }
            else
            {
                // The authoritative action differs from the local prediction.
                // Restore the predicted card before presenting the accepted one.
                RollbackPendingLocalCardAction("authoritative echo mismatch");
            }
        }

        bool isOverCut = gameRules.IsOverCut(card, currentTrick);

        int currentCutLevel = 0;
        if (isOverCut)
        {
            validCutsInCurrentTrick++;
            currentCutLevel = validCutsInCurrentTrick;
        }

        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);
        playedCardsThisRound.Add(card);
        playHistoryThisRound.Add(new TrickManager.PlayedCard(playerIndex, card));

        bool trickCompleted = currentTrick.IsComplete;
        int winner = -1;

        // Commit every gameplay field before notifying presentation code.
        if (trickCompleted)
        {
            StopGameplayTimer();
            winner = currentTrick.DetermineWinner();
            int winnerTeam = players[winner].TeamIndex;

            if (winnerTeam == 0) team0Tricks++; else team1Tricks++;
            AddTrickPoints(winnerTeam, currentTrick);
            trickNumber++;

            if (gameRules.TryGetTrumpAfterTrick(currentTrick, out Suit newTrump))
            {
                trumpSuit = newTrump;
                pendingTrumpCoup = true;
            }

            pendingBonusCards = gameRules.GrantBonusCards(
                players,
                team0Tricks,
                team1Tricks,
                unchecked(roundSeed * 31 + trickNumber));

            currentTurnIndex = -1;

            currentTrick = new TrickManager(gameRules, trumpSuit);
            validCutsInCurrentTrick = 0;
        }
        else
        {
            int nextPlayerIndex = (currentTurnIndex + 1) % PLAYER_COUNT;
            CommitNextTurnState(nextPlayerIndex);
        }

        RunPresentationSafely(() =>
        {
            if (IsCatchingUp || playerIndex == MyPlayerIndex) return;

            if (isOverCut)
            {
                HokmAudioManager.Instance?.PlayCardCut(currentCutLevel);
            }
            else
            {
                HokmAudioManager.Instance?.PlayCardPlay();
            }
        }, "RemoteCardAudioAndCutEffect");

        InvokeGameEventSafely(
            OnCardPlayed,
            nameof(OnCardPlayed),
            playerIndex,
            card,
            currentCutLevel);

        if (trickCompleted)
        {
            InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), -1);
            IECall(IE_CompleteTrickTransition(winner));
        }
        else
        {
            NotifyAndRunCommittedTurn();
        }
    }

    private IEnumerator IE_CompleteTrickTransition(int winner)
    {
        InvokeGameEventSafely(
            OnTrickWon,
            nameof(OnTrickWon),
            winner,
            team0Tricks,
            team1Tricks);

        if (pendingTrumpCoup)
        {
            pendingTrumpCoup = false;
            InvokeGameEventSafely(OnTrumpCoup, nameof(OnTrumpCoup), winner, trumpSuit);
        }

        if (pendingBonusCards != null && pendingBonusCards.Count > 0)
        {
            List<Card> granted = pendingBonusCards;
            pendingBonusCards = null;
            InvokeGameEventSafely(OnBonusCardsGranted, nameof(OnBonusCardsGranted), granted);
        }

        // HOKM-009: IEWait advances with GameSessionBase.DeltaTime. Keeping the
        // same simulated delay on every client makes the next-turn transition
        // deterministic; catch-up merely processes those ticks faster visually.
        yield return IEWait(1.5f);

        if (gameRules.TryGetRoundWinnerByPoints(
                team0Tricks,
                team1Tricks,
                team0RoundPoints,
                team1RoundPoints,
                players[hakemIndex].TeamIndex,
                out int winningTeam))
        {
            IECall(IE_EndRound(winningTeam));
            yield break;
        }

        SetNextTurn(winner);
    }

    private void ResetLocalPlayActionTracking()
    {
        if (pendingPlayEchoCoroutine != null)
        {
            StopCoroutine(pendingPlayEchoCoroutine);
            pendingPlayEchoCoroutine = null;
        }

        isActionPending = false;
        currentTurnToken = 0;
        localPlayActionSequence = 0;
        pendingPlayActionId = 0;
        pendingPlayCardId = -1;
        pendingPlayTurnToken = -1;
        pendingPlaySendAttempts = 0;
    }

    private void AdvanceTurnToken()
    {
        unchecked
        {
            currentTurnToken++;
            if (currentTurnToken <= 0) currentTurnToken = 1;
        }
    }

    private void BeginPendingLocalCardAction(int cardId)
    {
        if (pendingPlayEchoCoroutine != null)
        {
            StopCoroutine(pendingPlayEchoCoroutine);
        }

        isActionPending = true;
        pendingPlayActionId = ++localPlayActionSequence;
        pendingPlayCardId = cardId;
        pendingPlayTurnToken = currentTurnToken;
        pendingPlaySendAttempts = 1;
        if (!IsTutorial && !IsSessionPlayback) PlayerEngagementAnalytics.CardSent();

        pendingPlayEchoCoroutine = StartCoroutine(
            IE_WaitForLocalPlayCardEcho(
                pendingPlayActionId,
                pendingPlayTurnToken,
                pendingPlayCardId));
    }

    private IEnumerator IE_WaitForLocalPlayCardEcho(
        int actionId,
        int turnToken,
        int cardId)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        float retryDelay = Mathf.Max(0.5f, playCardEchoRetrySeconds);
        float timeoutDelay = Mathf.Max(retryDelay + 0.5f, playCardEchoTimeoutSeconds);
        float retryAt = now + retryDelay;
        float timeoutAt = now + timeoutDelay;
        bool retrySent = false;

        while (IsPendingLocalCardAction(actionId, turnToken, cardId))
        {
            now = UnityEngine.Time.realtimeSinceStartup;

            // Transport recovery owns this interval. Do not rollback a visual
            // while offline or while deterministic history is still replaying.
            if (!Tetra.TetraServer.IsOnline || IsCatchingUp)
            {
                retryAt = now + retryDelay;
                timeoutAt = now + timeoutDelay;
                yield return null;
                continue;
            }

            if (!CanPendingLocalCardStillBeAccepted(turnToken, cardId))
            {
                pendingPlayEchoCoroutine = null;
                ReconcilePendingLocalCardAction("state changed before echo");
                yield break;
            }

            if (!retrySent && now >= retryAt)
            {
                retrySent = true;
                RetryPendingLocalCardAction("echo retry");
            }

            if (now >= timeoutAt)
            {
                pendingPlayEchoCoroutine = null;
                RollbackPendingLocalCardAction("echo timeout");
                yield break;
            }

            yield return null;
        }

        pendingPlayEchoCoroutine = null;
    }

    private bool IsPendingLocalCardAction(int actionId, int turnToken, int cardId)
    {
        return isActionPending &&
               pendingPlayActionId == actionId &&
               pendingPlayTurnToken == turnToken &&
               pendingPlayCardId == cardId;
    }

    private bool CanPendingLocalCardStillBeAccepted(int turnToken, int cardId)
    {
        if (!isActionPending || pendingPlayTurnToken != turnToken) return false;
        if (currentPhase != GamePhase.Playing || currentTurnIndex != MyPlayerIndex) return false;
        if (currentTurnToken != turnToken || currentTrick == null) return false;
        if (players == null || MyPlayerIndex < 0 || MyPlayerIndex >= players.Length) return false;

        Card card = Card.FromId(cardId);
        if (card == null || !players[MyPlayerIndex].HasCard(card)) return false;

        List<Card> playable = gameRules.GetPlayableCards(players[MyPlayerIndex], currentTrick);
        return playable.Contains(card);
    }

    private bool RetryPendingLocalCardAction(string reason)
    {
        if (!isActionPending ||
            !CanPendingLocalCardStillBeAccepted(pendingPlayTurnToken, pendingPlayCardId))
        {
            return false;
        }

        if (!Tetra.TetraServer.IsOnline || IsCatchingUp) return true;

        pendingPlaySendAttempts++;

        try
        {
            // Retrying the exact same card is safe with the current receiver:
            // the first accepted echo advances the turn, so a late duplicate is
            // rejected by the existing currentTurnIndex/HasCard guards.
            NetCall("Net_PlayCard", MyPlayerIndex, pendingPlayCardId);
            GameLog.LogWarning(
                $"[HOKM-006][PlayCard] Retrying pending action. " +
                $"Action={pendingPlayActionId}, Turn={pendingPlayTurnToken}, " +
                $"Card={pendingPlayCardId}, Attempt={pendingPlaySendAttempts}, Reason={reason}.");
        }
        catch (System.Exception exception)
        {
            Debug.LogError(
                $"[HOKM-006][PlayCard] Retry send failed. " +
                $"Action={pendingPlayActionId}, Reason={reason}.");
            Debug.LogException(exception);
        }

        return true;
    }

    private void CompletePendingLocalCardAction(string reason)
    {
        if (!IsTutorial && !IsSessionPlayback && !IsCatchingUp) PlayerEngagementAnalytics.CardEcho(pendingPlaySendAttempts);
        ClearPendingLocalCardAction(false, reason);
    }

    private void RollbackPendingLocalCardAction(string reason)
    {
        ClearPendingLocalCardAction(true, reason);
    }

    private void ClearPendingLocalCardAction(bool requestVisualRollback, string reason)
    {
        if (!isActionPending) return;

        int actionId = pendingPlayActionId;
        int cardId = pendingPlayCardId;
        int turnToken = pendingPlayTurnToken;

        if (pendingPlayEchoCoroutine != null)
        {
            StopCoroutine(pendingPlayEchoCoroutine);
            pendingPlayEchoCoroutine = null;
        }

        isActionPending = false;
        pendingPlayActionId = 0;
        pendingPlayCardId = -1;
        pendingPlayTurnToken = -1;
        pendingPlaySendAttempts = 0;

        Card card = Card.FromId(cardId);
        bool cardStillAuthoritative =
            card != null &&
            players != null &&
            MyPlayerIndex >= 0 &&
            MyPlayerIndex < players.Length &&
            players[MyPlayerIndex].HasCard(card);

        if (requestVisualRollback && cardStillAuthoritative)
        {
            InvokeGameEventSafely(
                OnLocalCardPredictionRollback,
                nameof(OnLocalCardPredictionRollback),
                card);

            bool isStillMyTurn =
                currentPhase == GamePhase.Playing &&
                currentTurnIndex == MyPlayerIndex &&
                currentTurnToken == turnToken;

            List<Card> playable = isStillMyTurn
                ? GetPlayableCardsForPlayer(MyPlayerIndex)
                : new List<Card>();

            InvokeGameEventSafely(
                OnPlayableCardsUpdated,
                nameof(OnPlayableCardsUpdated),
                MyPlayerIndex,
                playable,
                isStillMyTurn);

            CardInteraction.CanAllCardsInteract = CanUseLocalCardInteractions();

            GameLog.LogWarning(
                $"[HOKM-006][PlayCard] Prediction rolled back. " +
                $"Action={actionId}, Turn={turnToken}, Card={cardId}, Reason={reason}.");
        }
    }

    private void ReconcilePendingLocalCardAction(string reason)
    {
        if (!isActionPending) return;

        Card card = Card.FromId(pendingPlayCardId);
        bool cardStillAuthoritative =
            card != null &&
            players != null &&
            MyPlayerIndex >= 0 &&
            MyPlayerIndex < players.Length &&
            players[MyPlayerIndex].HasCard(card);

        ClearPendingLocalCardAction(cardStillAuthoritative, reason);
    }

    private void ReconcilePendingLocalCardAfterCatchUp()
    {
        ReconcilePendingLocalCardAction("catch-up completed");
    }

    private void InvalidatePendingLocalCardForTurnAdvance()
    {
        if (isActionPending)
        {
            ClearPendingLocalCardAction(false, "turn advanced");
        }
    }

    private bool HandlePendingLocalCardAtTurnTimeout()
    {
        if (!isActionPending) return false;

        if (!CanPendingLocalCardStillBeAccepted(pendingPlayTurnToken, pendingPlayCardId))
        {
            ReconcilePendingLocalCardAction("turn timer expired after state change");
            return false;
        }

        // The player already acted. Never choose or animate a second card; only
        // retransmit the exact pending payload and wait for its deterministic echo.
        RetryPendingLocalCardAction("turn timer expired while echo pending");
        return true;
    }

    public void RequestReDeal()
    {
        if (IsTutorial) return;
        if (IsReDealPending) return;
        if (!gameRules.SupportsReDeal) return;

        if (IsCatchingUp)
        {
            FailReDealRequest(null);
            return;
        }

        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;

        // Payment is not refundable, so it must not race the trump deadline.
        TurnTimerManager timer = TurnTimerManager.I;
        if (timer != null && timer.IsRunning && timer.Remaining < reDealMinimumRemainingSeconds)
        {
            FailReDealRequest("زمان کافی برای بر زدن مجدد باقی نمانده است!");
            return;
        }

        // 🟢 ۱. محدودیت ۳ بار در کلاینت
        if (redealCountInCurrentHand >= 3)
        {
            GameLog.LogWarning("[REDEAL] You have reached the maximum of 3 redeals.");
            // به UI اخطار بده که دکمه رو غیرفعال کنه
            return;
        }

        string currentModeName = MatchmakingManager.UsesTeamLobby
            ? activeModeName : MatchmakingManager.CurrentMode?.modeName;
        if (string.IsNullOrEmpty(currentModeName))
            currentModeName = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey, "Table_1");

        reDealPending = true;
        reDealPendingUntil = UnityEngine.Time.realtimeSinceStartup + reDealPendingTimeoutSeconds;

        // 🟢 ۳. درخواست تراکنش به سرور
        MatchEconomyManager.BuyReDeal(currentModeName, redealCountInCurrentHand,
            onSuccess: () =>
            {
                if (this == null) return;

                GameLog.Log($"<color=green>[ECONOMY]</color> Paid for ReDeal on {currentModeName}!");
                // Stay pending until the new deal asks for trump again.
                reDealPendingUntil = UnityEngine.Time.realtimeSinceStartup + reDealPendingTimeoutSeconds;
                // پیام شبکه رو برای همه کلاینت‌ها (و خودش) بفرست تا کارت‌ها جمع و دوباره پخش بشن
                NetCall("Net_ReDeal");
            },
            onError: (errorMsg) =>
            {
                if (this == null) return;

                Debug.LogError($"[REDEAL ERROR] {errorMsg}");
                FailReDealRequest(errorMsg);
            });
    }

    // ══ Net Receivers ══
    public void Net_ReDeal()
    {
        if (!gameRules.SupportsReDeal) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (redealCountInCurrentHand >= 3) return;

        StopGameplayTimer();

        redealCountInCurrentHand++;

        roundSeed = GenerateDeterministicSeed();

        if (!IsCatchingUp)
        {
            // HokmAudioManager.Instance?.PlayRedealSound();
        }

        IECall(IE_StartRound());
    }
}
