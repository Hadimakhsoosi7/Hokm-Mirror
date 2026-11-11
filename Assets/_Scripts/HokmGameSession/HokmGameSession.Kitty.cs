using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hokm;
using UnityEngine;

/// <summary>
/// The phase between the auction and trump selection of a mode with middle cards,
/// plus the card points of a round. Modes without them never enter this code path.
/// </summary>
public partial class HokmGameSession
{
    private const float KittyExchangeDuration = 30f;

    private bool isKittyExchangeOpen;
    private bool kittyRequestPending;
    private int team0RoundPoints;
    private int team1RoundPoints;
    private int discardedPoints;

    /// <summary>Raised when the Hakem can set cards aside, and when a local request is sent.</summary>
    public event System.Action OnKittyChanged;

    /// <summary>The Hakem's index, after the set-aside cards left the hand.</summary>
    public event System.Action<int> OnKittyDiscarded;

    public int KittySize => gameRules.KittySize;
    public bool IsKittyExchangeOpen => currentPhase == GamePhase.ExchangingKitty && isKittyExchangeOpen;

    // The set-aside cards stay hidden until the round ends, so they are not included here.
    public int Team0RoundPoints => team0RoundPoints;
    public int Team1RoundPoints => team1RoundPoints;

    public bool IsLocalKittyTurn =>
        IsKittyExchangeOpen &&
        !IsCatchingUp &&
        !kittyRequestPending &&
        MyPlayerIndex >= 0 &&
        hakemIndex == MyPlayerIndex &&
        !IsBot(MyPlayerIndex);

    private void ResetRoundPoints()
    {
        team0RoundPoints = 0;
        team1RoundPoints = 0;
        discardedPoints = 0;
        isKittyExchangeOpen = false;
        kittyRequestPending = false;
    }

    private void AddTrickPoints(int winnerTeam, TrickManager completedTrick)
    {
        // Called before trickNumber advances past this trick.
        int points = gameRules.GetTrickPoints(completedTrick, trickNumber + 1);
        if (winnerTeam == 0) team0RoundPoints += points;
        else team1RoundPoints += points;
    }

    private int GetFinalRoundPoints(int team, int hakemTeam)
    {
        int points = team == 0 ? team0RoundPoints : team1RoundPoints;
        return team == hakemTeam ? points + discardedPoints : points;
    }

    private IEnumerator IE_BeginKittyExchange()
    {
        SetPhase(GamePhase.ExchangingKitty);

        List<Card> kitty = deck.Deal(gameRules.KittySize);
        players[hakemIndex].AddCards(kitty);
        players[hakemIndex].SortHand();

        InvokeGameEventSafely(
            OnDealBatch,
            nameof(OnDealBatch),
            hakemIndex,
            new List<Card>(kitty),
            hakemIndex == MyPlayerIndex);

        yield return IEWait(kitty.Count * 0.15f + 0.5f);

        if (currentPhase != GamePhase.ExchangingKitty) yield break;

        isKittyExchangeOpen = true;
        StartGameplayTimer(TimerType.ExchangingKitty, KittyExchangeDuration, hakemIndex);
        InvokeGameEventSafely(OnKittyChanged, nameof(OnKittyChanged));
        TryBotAction();
    }

    public void RequestDiscardKitty(List<Card> cards)
    {
        if (!IsLocalKittyTurn || cards == null) return;
        if (!TutorialAllowsDiscard(cards)) return;

        string cardIds = FormatCardIds(cards);
        if (!TryParseDiscards(cardIds, players[MyPlayerIndex], out _)) return;

        // A lost packet is resolved by the exchange timer.
        kittyRequestPending = true;
        InvokeGameEventSafely(OnKittyChanged, nameof(OnKittyChanged));
        NetCall("Net_DiscardKitty", MyPlayerIndex, cardIds);
    }

    public void Net_DiscardKitty(int playerIndex, string cardIds)
    {
        if (!IsKittyExchangeOpen) return;
        if (playerIndex != hakemIndex) return;
        if (!TryParseDiscards(cardIds, players[playerIndex], out List<Card> discards)) return;

        RecordAcceptedTurnAction(playerIndex);
        StopGameplayTimer();
        isKittyExchangeOpen = false;
        kittyRequestPending = false;

        foreach (Card card in discards)
        {
            players[playerIndex].PlayCard(card);
        }

        discardsThisRound.Clear();
        discardsThisRound.AddRange(discards);

        players[playerIndex].SortHand();
        discardedPoints = gameRules.GetDiscardPoints(discards);

        InvokeGameEventSafely(OnKittyDiscarded, nameof(OnKittyDiscarded), playerIndex);
        BeginTrumpSelection(players[playerIndex].Hand);
    }

    private bool TryParseDiscards(string cardIds, Player player, out List<Card> discards)
    {
        discards = new List<Card>();
        if (string.IsNullOrEmpty(cardIds)) return false;

        string[] parts = cardIds.Split(',');
        if (parts.Length != gameRules.KittySize) return false;

        foreach (string part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int cardId)) return false;
            if (cardId < 0 || cardId >= 52) return false;

            Card card = Card.FromId(cardId);
            if (discards.Contains(card) || !player.HasCard(card)) return false;

            discards.Add(card);
        }

        return true;
    }

    private static string FormatCardIds(List<Card> cards)
    {
        var ids = new List<string>(cards.Count);
        foreach (Card card in cards)
        {
            ids.Add(card.Id.ToString(CultureInfo.InvariantCulture));
        }

        return string.Join(",", ids);
    }

    private string GetFallbackDiscards(int playerIndex)
    {
        return FormatCardIds(botPolicy.ChooseDiscards(CreateBotContext(playerIndex, null), gameRules.KittySize));
    }

    private void HandleKittyTimeout(int afkPlayer, int timeoutContextId)
    {
        if (IsCatchingUp) return;
        if (!IsTimedOutStateCurrent(TimerType.ExchangingKitty, afkPlayer, currentTurnToken)) return;

        int missedTurnCount = RegisterTimedOutAction(afkPlayer);

        if (MyPlayerIndex == afkPlayer)
        {
            if (missedTurnCount >= Mathf.Max(1, maxMissedTurnsBeforeAfk))
            {
                GameLog.Log($"[Kitty] Local player timed out {missedTurnCount} consecutive times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                NetCall("Net_DiscardKitty", afkPlayer, GetFallbackDiscards(afkPlayer));
            }

            return;
        }

        ScheduleRemoteTimeoutTakeover(
            TimerType.ExchangingKitty,
            afkPlayer,
            timeoutContextId,
            currentTurnToken,
            missedTurnCount);
    }

    private IEnumerator IE_BotDiscardKitty(int actionToken, int botIndex)
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        SearchJob search = TryStartSearch(botIndex, SearchDecision.Discards, null, delay);

        yield return IEWait(delay);
        yield return IE_WaitForSearch(search);

        if (actionToken != currentBotActionToken) yield break;
        if (!IsKittyExchangeOpen || hakemIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        NetCall("Net_DiscardKitty", botIndex, TakeSearchDiscards(search, botIndex) ?? GetFallbackDiscards(botIndex));
    }
}
