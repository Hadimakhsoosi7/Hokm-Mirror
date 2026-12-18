using System.Collections;
using System.Collections.Generic;
using Hokm;
using Tetra;
using Tetra.Data;
using UnityEngine;

/// <summary>
/// Liars mode: bluff with 1 to 3 cards, the next player may call "Liar!", the loser
/// pulls the trigger of their own gun. Every state change goes through LiarsGame.
/// </summary>
public partial class HokmGameSession
{
    // Constants, not inspector fields: every client must wait exactly the same time.
    private const float LiarsMatchStartDelay = 0.6f;
    private const float LiarsRevealDelay = 1.8f;
    private const float LiarsShotDelay = 2.4f;
    private const float LiarsNextRoundDelay = 1.6f;
    private const float LiarsForcedCallDelay = 1.4f;
    private const float LiarsBotMaxDelay = 4f;

    // The first turn starts after the deal, at the same moment on every client.
    // Card and settle times match delayBetweenCards and dealDuration of CardDealAnimator.
    public const float LiarsDealGapSeconds = 0.5f;
    private const float LiarsDealCardSeconds = 0.1f;
    private const float LiarsDealSettleSeconds = 0.3f;
    private const float LiarsDealCollectSeconds = 0.6f;
    private const float LiarsDealMarginSeconds = 0.2f;

    private LiarsGame liarsGame;

    /// <summary>Counts accepted Liars actions, so a late or repeated packet can never be applied twice.</summary>
    private int liarsActionSeq;

    public LiarsGame Liars => liarsGame;
    public bool IsLiarsMode => liarsGame != null;
    public int LiarsActionSeq => liarsActionSeq;
    public int LiarsWinnerIndex => liarsGame != null ? liarsGame.Winner : -1;

    /// <summary>A shot player stays as a spectator: cannot act or chat, and other hands stay hidden.</summary>
    public bool IsLiarsGhost(int playerIndex)
    {
        return liarsGame != null &&
               liarsGame.Phase != LiarsPhase.NotStarted &&
               playerIndex >= 0 && playerIndex < PLAYER_COUNT &&
               !liarsGame.IsAlive(playerIndex);
    }

    public event System.Action OnLiarsRoundStarted;

    /// <summary>Player index and card count of a play.</summary>
    public event System.Action<int, int> OnLiarsCardsPlayed;
    public event System.Action<LiarsShowdown> OnLiarsShowdown;
    public event System.Action<LiarsShot> OnLiarsShot;

    // ══ Setup ══

    private static LiarsSettings ReadLiarsSettings(SessionMember authority)
    {
        FlexData input = authority != null ? authority.InputFlexData : null;

        return new LiarsSettings(
            ReadLiarsBool(input, HokmMatchConfig.LiarsDevilCardInputKey, false),
            ReadLiarsInt(input, HokmMatchConfig.LiarsJokerCountInputKey, 2),
            ReadLiarsInt(input, HokmMatchConfig.LiarsHandSizeInputKey, 5),
            ReadLiarsInt(input, HokmMatchConfig.LiarsChamberCountInputKey, 6),
            ReadLiarsInt(input, HokmMatchConfig.LiarsTurnSecondsInputKey, (int)LiarsSettings.DefaultTurnSeconds));
    }

    private static bool ReadLiarsBool(FlexData input, string key, bool defaultValue)
    {
        return input == null || !input.Exist(key) ? defaultValue : input[key].asBoolDef(defaultValue);
    }

    private static int ReadLiarsInt(FlexData input, string key, int defaultValue)
    {
        return input == null || !input.Exist(key) ? defaultValue : input[key].asIntDef(defaultValue);
    }

    private IEnumerator IE_LiarsStartMatch()
    {
        liarsActionSeq = 0;
        liarsGame.StartMatch(initialBaseSeed);

        GameLog.Log(
            $"<color=cyan>[Liars]</color> Devil={liarsGame.Settings.DevilCard}, " +
            $"Jokers={liarsGame.Settings.JokerCount}, Hand={liarsGame.Settings.HandSize}, " +
            $"Chambers={liarsGame.Settings.ChamberCount}, Turn={liarsGame.Settings.TurnSeconds}s");

        yield return IE_WaitForOpeningDeal(LiarsMatchStartDelay);
        StartLiarsRound(hakemIndex);
    }

    private void StartLiarsRound(int starter)
    {
        int seed;
        unchecked { seed = initialBaseSeed * 31 + (liarsGame.RoundNumber + 1) * 7919; }

        liarsGame.StartRound(seed, starter);
        currentHandInRound = liarsGame.RoundNumber;

        InvokeGameEventSafely(OnLiarsRoundStarted, nameof(OnLiarsRoundStarted));
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundStart();
        }, "LiarsRoundStartAudio");

        IECall(IE_LiarsBeginRoundAfterDeal());
    }

    private IEnumerator IE_LiarsBeginRoundAfterDeal()
    {
        // The phase is not LiarsPlaying yet, so nobody can act or time out during the deal.
        yield return IEWait(GetLiarsDealSeconds());

        SetPhase(GamePhase.LiarsPlaying);
        BeginLiarsTurn();
    }

    private float GetLiarsDealSeconds()
    {
        int players = liarsGame.AliveCount;
        float perPlayer = liarsGame.Settings.HandSize * LiarsDealCardSeconds + LiarsDealSettleSeconds;
        float collect = liarsGame.RoundNumber > 1 ? LiarsDealCollectSeconds : 0f;
        return collect + players * perPlayer + (players - 1) * LiarsDealGapSeconds + LiarsDealMarginSeconds;
    }

    private void BeginLiarsTurn()
    {
        CommitNextTurnState(liarsGame.CurrentTurn);
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);

        if (liarsGame.IsForcedCall)
        {
            // Duel: the only player with cards has no choice, so nobody waits for input.
            IECall(IE_LiarsForcedCall(currentTurnToken));
            return;
        }

        StartGameplayTimer(TimerType.LiarsTurn, liarsGame.Settings.TurnSeconds, currentTurnIndex);
        TryBotAction();
    }

    private IEnumerator IE_LiarsForcedCall(int turnToken)
    {
        yield return IEWait(LiarsForcedCallDelay);

        if (turnToken != currentTurnToken) yield break;
        if (currentPhase != GamePhase.LiarsPlaying || !liarsGame.IsForcedCall) yield break;

        ResolveLiarsCall(currentTurnIndex);
    }

    // ══ Player Requests ══

    public bool CanLocalLiarsPlay =>
        IsLiarsMode && !IsCatchingUp && currentPhase == GamePhase.LiarsPlaying && liarsGame.CanPlay(MyPlayerIndex);

    public bool CanLocalLiarsCall =>
        IsLiarsMode && !IsCatchingUp && currentPhase == GamePhase.LiarsPlaying &&
        liarsGame.CanCallLiar(MyPlayerIndex) && !liarsGame.IsForcedCall;

    public void RequestLiarsPlay(IReadOnlyList<int> cards)
    {
        if (!CanLocalLiarsPlay || !liarsGame.IsLegalPlay(MyPlayerIndex, cards)) return;
        SendLiarsPlay(MyPlayerIndex, cards);
    }

    public void RequestLiarsCall()
    {
        if (!CanLocalLiarsCall) return;
        NetCall("Net_LiarsCallLiar", MyPlayerIndex, liarsActionSeq);
    }

    private void SendLiarsPlay(int playerIndex, IReadOnlyList<int> cards)
    {
        NetCall(
            "Net_LiarsPlay",
            playerIndex,
            liarsActionSeq,
            cards.Count > 0 ? cards[0] : -1,
            cards.Count > 1 ? cards[1] : -1,
            cards.Count > 2 ? cards[2] : -1);
    }

    // ══ Net Receivers ══

    public void Net_LiarsPlay(int playerIndex, int actionSeq, int card0, int card1, int card2)
    {
        if (!IsLiarsMode || currentPhase != GamePhase.LiarsPlaying) return;
        if (actionSeq != liarsActionSeq || playerIndex != currentTurnIndex) return;

        var cards = new List<int>(3);
        if (card0 >= 0) cards.Add(card0);
        if (card1 >= 0) cards.Add(card1);
        if (card2 >= 0) cards.Add(card2);

        if (!liarsGame.TryPlay(playerIndex, cards)) return;

        liarsActionSeq++;
        RecordAcceptedTurnAction(playerIndex);
        StopGameplayTimer();

        InvokeGameEventSafely(OnLiarsCardsPlayed, nameof(OnLiarsCardsPlayed), playerIndex, cards.Count);
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayCardPlay();
        }, "LiarsPlayAudio");

        BeginLiarsTurn();
    }

    public void Net_LiarsCallLiar(int playerIndex, int actionSeq)
    {
        if (!IsLiarsMode || currentPhase != GamePhase.LiarsPlaying) return;
        if (actionSeq != liarsActionSeq || playerIndex != currentTurnIndex) return;
        if (!liarsGame.CanCallLiar(playerIndex)) return;

        RecordAcceptedTurnAction(playerIndex);
        ResolveLiarsCall(playerIndex);
    }

    private void ResolveLiarsCall(int challenger)
    {
        LiarsShowdown result = liarsGame.CallLiar(challenger);
        if (result == null) return;

        liarsActionSeq++;
        StopGameplayTimer();
        AdvanceTurnToken();
        SetPhase(GamePhase.LiarsShowdown);

        GameLog.Log(
            $"[Liars] P{challenger} called P{result.AccusedIndex}: " +
            $"{(result.DevilTriggered ? "DEVIL" : result.WasLie ? "lie" : "truth")}, " +
            $"shots={result.Shots.Count}, forced={result.Forced}");

        InvokeGameEventSafely(OnLiarsShowdown, nameof(OnLiarsShowdown), result);
        IECall(IE_LiarsShowdown(result));
    }

    private IEnumerator IE_LiarsShowdown(LiarsShowdown result)
    {
        yield return IEWait(LiarsRevealDelay);

        // The state already holds the result; these events only pace the presentation.
        foreach (LiarsShot shot in result.Shots)
        {
            InvokeGameEventSafely(OnLiarsShot, nameof(OnLiarsShot), shot);
            yield return IEWait(LiarsShotDelay);
        }

        ReportRoundHashForDesyncCheck();

        if (liarsGame.Phase == LiarsPhase.MatchOver)
        {
            EndMatch(liarsGame.Winner % 2);
            yield break;
        }

        yield return IEWait(LiarsNextRoundDelay);
        StartLiarsRound(result.NextStarter);
    }

    // ══ Timer and Bots ══

    private void HandleLiarsTurnTimeout(int afkPlayer, int timeoutContextId, int timeoutTurnToken)
    {
        if (IsCatchingUp) return;
        if (!IsTimedOutStateCurrent(TimerType.LiarsTurn, afkPlayer, timeoutTurnToken)) return;

        int missedTurnCount = RegisterTimedOutAction(afkPlayer);

        if (MyPlayerIndex == afkPlayer)
        {
            if (missedTurnCount >= Mathf.Max(1, maxMissedTurnsBeforeAfk))
            {
                GameLog.Log($"[Liars] Local player timed out {missedTurnCount} times. Suspending!");
                SendSuspendState(true);
            }
            else
            {
                SendLiarsFallback(afkPlayer);
            }

            return;
        }

        ScheduleRemoteTimeoutTakeover(
            TimerType.LiarsTurn,
            afkPlayer,
            timeoutContextId,
            timeoutTurnToken,
            missedTurnCount);
    }

    /// <summary>Owner and proxy send the same deterministic action, so a race is harmless.</summary>
    private void SendLiarsFallback(int playerIndex)
    {
        List<int> cards = liarsGame.GetFallbackPlay(playerIndex);
        if (cards.Count > 0)
        {
            SendLiarsPlay(playerIndex, cards);
        }
        else if (liarsGame.CanCallLiar(playerIndex))
        {
            NetCall("Net_LiarsCallLiar", playerIndex, liarsActionSeq);
        }
    }

    private IEnumerator IE_BotLiarsTurn(int actionToken, int botIndex)
    {
        float delay = UnityEngine.Random.Range(botMinDelay, Mathf.Min(botMaxDelay, LiarsBotMaxDelay));
        yield return IEWait(delay);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.LiarsPlaying || currentTurnIndex != botIndex) yield break;
        if (liarsGame.IsForcedCall) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        LiarsBotDecision decision = LiarsBotPolicy.Decide(liarsGame, botIndex, botDifficulties[botIndex], (min, max) => UnityEngine.Random.Range(min, max));

        if (decision.CallLiar && liarsGame.CanCallLiar(botIndex))
        {
            NetCall("Net_LiarsCallLiar", botIndex, liarsActionSeq);
        }
        else if (decision.Cards != null && liarsGame.IsLegalPlay(botIndex, decision.Cards))
        {
            SendLiarsPlay(botIndex, decision.Cards);
        }
        else
        {
            SendLiarsFallback(botIndex);
        }
    }
}
