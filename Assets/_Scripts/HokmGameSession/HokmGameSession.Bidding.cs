using System.Collections;
using System.Collections.Generic;
using Hokm;
using UnityEngine;

public partial class HokmGameSession
{
    private IAuction currentAuction;
    private int winningBid;
    private int roundDealerIndex;
    private bool bidRequestPending;

    /// <summary>Player index and bid, where bid 0 means pass.</summary>
    public event System.Action<int, int> OnBidPlaced;
    public event System.Action OnBiddingChanged;

    public IAuction CurrentAuction => currentAuction;
    public int WinningBid => winningBid;
    public bool SupportsReDeal => gameRules.SupportsReDeal;

    public bool IsLocalBidTurn =>
        currentPhase == GamePhase.Bidding &&
        currentAuction != null &&
        !currentAuction.IsComplete &&
        !IsCatchingUp &&
        !bidRequestPending &&
        MyPlayerIndex >= 0 &&
        currentTurnIndex == MyPlayerIndex &&
        !IsBot(MyPlayerIndex);

    private IEnumerator IE_DealAndStartBidding()
    {
        SetPhase(GamePhase.DealingRemaining);

        foreach (DealStep step in gameRules.RemainingDealSteps)
        {
            int pIdx = (hakemIndex + step.SeatOffsetFromHakem) % PLAYER_COUNT;
            var cards = deck.Deal(step.CardCount);
            players[pIdx].AddCards(cards);

            InvokeGameEventSafely(
                OnDealBatch,
                nameof(OnDealBatch),
                pIdx,
                new List<Card>(cards),
                pIdx == MyPlayerIndex);

            yield return IEWait(cards.Count * 0.15f + 0.2f);
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].SortHand();

        InvokeGameEventSafely(OnDealAllDone, nameof(OnDealAllDone));
        InvokeGameEventSafely(OnCardsDealt, nameof(OnCardsDealt));

        SetPhase(GamePhase.Bidding);
        BeginBiddingTurn();
    }

    private void BeginBiddingTurn()
    {
        bidRequestPending = false;
        CommitNextTurnState(currentAuction.CurrentBidder);
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);
        StartGameplayTimer(
            TimerType.Bidding,
            TurnTimerConfig.I.chooseTrumpDuration,
            currentTurnIndex);
        InvokeGameEventSafely(OnBiddingChanged, nameof(OnBiddingChanged));
        TryBotAction();
    }

    public void RequestPlaceBid(int bid)
    {
        if (!IsLocalBidTurn) return;

        if (!currentAuction.IsLegalBid(bid)) return;
        if (!TutorialAllowsBid(bid)) return;

        // A lost packet is resolved by the bidding timer.
        bidRequestPending = true;
        InvokeGameEventSafely(OnBiddingChanged, nameof(OnBiddingChanged));
        NetCall("Net_PlaceBid", MyPlayerIndex, bid);
    }

    public void Net_PlaceBid(int playerIndex, int bid)
    {
        if (currentPhase != GamePhase.Bidding || currentAuction == null) return;
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;
        if (playerIndex != currentTurnIndex) return;
        if (!currentAuction.TryApply(playerIndex, bid)) return;

        RecordAcceptedTurnAction(playerIndex);
        if (playerIndex == MyPlayerIndex && !IsTutorial && !IsSessionPlayback && !IsCatchingUp && !IsBot(playerIndex))
            PlayerEngagementAnalytics.Bid(bid, bid == Auction.PassBid);
        InvokeGameEventSafely(OnBidPlaced, nameof(OnBidPlaced), playerIndex, bid);

        if (!currentAuction.IsComplete)
        {
            BeginBiddingTurn();
            return;
        }

        bidRequestPending = false;
        winningBid = currentAuction.WinningBid;
        hakemIndex = currentAuction.WinnerIndex;
        CommitNextTurnState(-1);
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), -1);

        if (gameRules.KittySize > 0)
        {
            IECall(IE_BeginKittyExchange());
            return;
        }

        BeginTrumpSelection(players[hakemIndex].Hand);
    }

    private int GetFallbackBid()
    {
        if (currentAuction == null || currentAuction.CanPass) return Auction.PassBid;
        return currentAuction.MinimumBid;
    }

    private void HandleBidTimeout(int afkPlayer, int timeoutContextId, int timeoutTurnToken)
    {
        if (IsCatchingUp) return;
        if (!IsTimedOutStateCurrent(TimerType.Bidding, afkPlayer, timeoutTurnToken)) return;

        int missedTurnCount = RegisterTimedOutAction(afkPlayer);

        if (MyPlayerIndex == afkPlayer)
        {
            if (missedTurnCount >= Mathf.Max(1, maxMissedTurnsBeforeAfk))
            {
                GameLog.Log($"[Bidding] Local player timed out {missedTurnCount} consecutive times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                NetCall("Net_PlaceBid", afkPlayer, GetFallbackBid());
            }

            return;
        }

        ScheduleRemoteTimeoutTakeover(
            TimerType.Bidding,
            afkPlayer,
            timeoutContextId,
            timeoutTurnToken,
            missedTurnCount);
    }

    private IEnumerator IE_BotPlaceBid(int actionToken, int botIndex)
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        SearchJob search = currentAuction != null ? TryStartSearch(botIndex, SearchDecision.Bid, null, delay) : null;

        yield return IEWait(delay);
        yield return IE_WaitForSearch(search);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.Bidding || currentAuction == null) yield break;
        if (currentTurnIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        int bid = TakeSearchBid(search) ?? botPolicy.ChooseBid(CreateBotContext(botIndex, null), currentAuction);
        bid = TutorialBotBid(botIndex, bid);

        NetCall("Net_PlaceBid", botIndex, bid);
    }
}
