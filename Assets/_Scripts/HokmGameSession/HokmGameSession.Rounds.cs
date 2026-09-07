using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;
using Tetra;
using Tetra.Data;

public partial class HokmGameSession
{
    private const int CATCHUP_THRESHOLD = 25;
    private int currentHandInRound = 0;
    private int initialBaseSeed = -1;

    public override void NetStart()
    {
        team0MatchScore = 0;
        team1MatchScore = 0;
        currentHandInRound = 0;
        redealCountInCurrentHand = 0;
        initialBaseSeed = -1;
        ResetLocalPlayActionTracking();
        ResetGameplayTimerContext();

        // HOKM-009: timers use the deterministic session clock. Every client
        // therefore derives the same deadline while replaying the same state.
        TurnTimerManager.I.Initialize(this, () => Time);

        OnTurnChanged += (nextPlayerIndex) => {
            bool isMyTurn = (MyPlayerIndex == nextPlayerIndex);
            var playableCards = GetPlayableCardsForPlayer(MyPlayerIndex);

            InvokeGameEventSafely(
                OnPlayableCardsUpdated,
                nameof(OnPlayableCardsUpdated),
                MyPlayerIndex,
                playableCards,
                isMyTurn);
        };
    }

    public override void NetUpdate()
    {
        base.NetUpdate();

        // Advance gameplay timers on the same deterministic tick that advances
        // the session. Expiry is held while historical packets are replayed so
        // catch-up can never emit a new timeout action for an old state.
        if (hasSessionStarted)
        {
            TurnTimerManager.I.AdvanceGameTime(Time, IsCatchingUp);
        }

        netUpdatesThisFrame++;

        if (netUpdatesThisFrame > CATCHUP_THRESHOLD)
        {
            EnterCatchUpMode($"legacy net updates={netUpdatesThisFrame}");
        }
    }

    private void LateUpdate()
    {
        bool legacyCatchUpActive = netUpdatesThisFrame > CATCHUP_THRESHOLD;
        bool budgetStillActive = ShouldKeepBudgetCatchUpActive();

        if (!legacyCatchUpActive && budgetStillActive)
        {
            EnterCatchUpMode("budget still active");
        }

        if (IsCatchingUp && !legacyCatchUpActive && !budgetStillActive)
        {
            ExitCatchUpMode();
        }

        netUpdatesThisFrame = 0;
    }

    private void EnterCatchUpMode(string reason)
    {
        if (IsCatchingUp) return;

        IsCatchingUp = true;
        CardInteraction.CanAllCardsInteract = false;

        Debug.Log($"<color=magenta>[HOKM-002][CatchUp] Entered: {reason}</color>");
    }

    private void ExitCatchUpMode()
    {
        if (!IsCatchingUp) return;

        IsCatchingUp = false;
        OnCatchupFinished();
    }

    private void OnCatchupFinished()
    {
        TurnTimerManager timer = TurnTimerManager.I;

        // HOKM-006: the replayed state decides whether the optimistic card was
        // committed or must be restored. Never keep a pre-reconnect pending lock.
        ReconcilePendingLocalCardAfterCatchUp();

        Debug.Log(
            $"<color=magenta>[HOKM-009][CatchUp] Done. " +
            $"Phase={currentPhase}, Turn={currentTurnIndex}, " +
            $"TimerRunning={timer.IsRunning}, Remaining={timer.Remaining:F2}s. " +
            $"The deterministic deadline was preserved.</color>");

        InvokeGameEventSafely(OnPhaseChanged, nameof(OnPhaseChanged), currentPhase);
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);

        InvokeGameEventSafely(OnCatchupCompletedEvent, nameof(OnCatchupCompletedEvent));
        CardInteraction.CanAllCardsInteract = CanUseLocalCardInteractions();

        TryBotAction();
    }

    private bool hasSessionStarted = false;

    public override void OnSessionStart()
    {
        if (hasSessionStarted)
        {
            Debug.Log("<color=red>Prevented double Session Start!</color>");
            return;
        }

        RestoreMatchRulesFromSession();
        hasSessionStarted = true;

        base.OnSessionStart();

        hasGivenUp = new bool[PLAYER_COUNT];
        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = i < Members.Count ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        // Finalize bot seats from the complete member list. OnEnter callbacks may
        // arrive incrementally and are not a safe sole initialization point.
        InitBots();

        roundSeed = RandomRange(100000, 999999);
        initialBaseSeed = roundSeed;

        hakemIndex = RandomRange(0, PLAYER_COUNT);
        currentHandInRound = 1;

        IECall(IE_StartRound());
    }

    private void RestoreMatchRulesFromSession()
    {
        try
        {
            SessionMember authority = null;
            int firstDeclaredWins = 0;
            string firstDeclaredMode = string.Empty;
            bool rulesMismatch = false;

            for (int i = 0; i < Members.Count; i++)
            {
                SessionMember member = Members[i];
                // Server-added bots can carry match-template defaults in their
                // FlexData. Those defaults must never override the mode chosen
                // by a real player (for example Table_1_v2: one win).
                if (member == null ||
                    member.Type != MemberType.Player ||
                    member.InputFlexData == null)
                {
                    continue;
                }

                FlexData input = member.InputFlexData;
                string candidateMode = input.Exist("ModeName")
                    ? input["ModeName"].asStringDef(string.Empty)
                    : string.Empty;

                int candidateWins = 0;
                if (input.Exist("WinsNeeded"))
                {
                    candidateWins = input["WinsNeeded"].asIntDef(0);
                }
                else if (input.Exist("HandsCount"))
                {
                    // Compatibility with friendly sessions created by older builds.
                    candidateWins = input["HandsCount"].asIntDef(0);
                }

                bool hasRuleData = !string.IsNullOrEmpty(candidateMode) || candidateWins > 0;
                if (hasRuleData && (authority == null || member.PlayerId < authority.PlayerId))
                {
                    authority = member;
                }

                if (!string.IsNullOrEmpty(candidateMode))
                {
                    if (string.IsNullOrEmpty(firstDeclaredMode)) firstDeclaredMode = candidateMode;
                    else if (firstDeclaredMode != candidateMode) rulesMismatch = true;
                }

                if (candidateWins > 0)
                {
                    if (firstDeclaredWins == 0) firstDeclaredWins = candidateWins;
                    else if (firstDeclaredWins != candidateWins) rulesMismatch = true;
                }
            }

            string modeName = string.Empty;
            int winsNeeded = 0;
            int authorityPlayerId = -1;

            if (authority != null && authority.InputFlexData != null)
            {
                authorityPlayerId = authority.PlayerId;
                FlexData authorityInput = authority.InputFlexData;

                if (authorityInput.Exist("ModeName"))
                {
                    modeName = authorityInput["ModeName"].asStringDef(string.Empty);
                }

                if (authorityInput.Exist("WinsNeeded"))
                {
                    winsNeeded = authorityInput["WinsNeeded"].asIntDef(0);
                }
                else if (authorityInput.Exist("HandsCount"))
                {
                    winsNeeded = authorityInput["HandsCount"].asIntDef(0);
                }
            }

            string source = "SessionInput";

            // Normal table rules are canonical. The numeric payload is retained
            // for Friendly mode because its hand count is selected by the host.
            if (HokmMatchConfig.TryGetWinsNeededForMode(modeName, out int mappedWins))
            {
                if (winsNeeded > 0 && winsNeeded != mappedWins)
                {
                    Debug.LogWarning(
                        $"[HOKM-004][Rules] Ignored WinsNeeded={winsNeeded} for " +
                        $"{modeName}; expected {mappedWins}.");
                }

                winsNeeded = mappedWins;
                source = "CanonicalModeMap";
            }

            if (winsNeeded <= 0)
            {
                string persistedMode = PlayerPrefs.GetString(
                    HokmMatchConfig.ActiveModePrefKey,
                    string.Empty);
                int persistedWins = PlayerPrefs.GetInt(
                    HokmMatchConfig.ActiveWinsNeededPrefKey,
                    0);

                bool persistedModeMatches = string.IsNullOrEmpty(modeName) || modeName == persistedMode;
                if (persistedModeMatches && persistedWins > 0)
                {
                    if (string.IsNullOrEmpty(modeName)) modeName = persistedMode;
                    winsNeeded = persistedWins;
                    source = "PersistedFallback";
                }
            }

            if (winsNeeded <= 0)
            {
                winsNeeded = HokmMatchConfig.I.WinsNeeded;
                source = "DefaultFallback";
            }

            HokmMatchConfig.I.ApplyRules(modeName, winsNeeded, true);

            if (rulesMismatch)
            {
                Debug.LogError(
                    $"[HOKM-004][Rules] Session members declared different rules. " +
                    $"Using deterministic authority PlayerId={authorityPlayerId}.");
            }

            Debug.Log(
                $"<color=cyan>[HOKM-004][Rules]</color> " +
                $"Mode={modeName}, WinsNeeded={winsNeeded}, " +
                $"Source={source}, AuthorityPlayerId={authorityPlayerId}");
        }
        catch (System.Exception exception)
        {
            // Rule restoration must never prevent deterministic session startup.
            Debug.LogError("[HOKM-004][Rules] Failed to restore match rules; keeping current defaults.");
            Debug.LogException(exception);
        }
    }

    private IEnumerator IE_StartRound()
    {
        team0Tricks = team1Tricks = trickNumber = 0;
        playedCardsThisRound.Clear();
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        if (initialBaseSeed == -1) initialBaseSeed = roundSeed;

        deck = new Deck(roundSeed);

        InvokeGameEventSafely(
            OnPlayableCardsUpdated,
            nameof(OnPlayableCardsUpdated),
            MyPlayerIndex,
            new List<Card>(),
            false);
        InvokeGameEventSafely(OnDealClearAll, nameof(OnDealClearAll));
        CardInteraction.CanAllCardsInteract = false;
        yield return IEWait(0.3f);

        SetPhase(GamePhase.DealingFirstFive);

        var firstFive = deck.Deal(5);
        players[hakemIndex].AddCards(firstFive);
        players[hakemIndex].SortHand();

        bool hakemIsLocal = (hakemIndex == MyPlayerIndex);
        InvokeGameEventSafely(
            OnDealBatch,
            nameof(OnDealBatch),
            hakemIndex,
            new List<Card>(firstFive),
            hakemIsLocal);

        yield return IEWait(firstFive.Count * 0.15f + 0.5f);

        SetPhase(GamePhase.ChoosingTrump);
        InvokeGameEventSafely(
            OnHakemMustChooseTrump,
            nameof(OnHakemMustChooseTrump),
            hakemIndex,
            new List<Card>(firstFive));
        StartGameplayTimer(
            TimerType.ChoosingTrump,
            TurnTimerConfig.I.chooseTrumpDuration,
            hakemIndex);
        TryBotAction();
    }


    private IEnumerator IE_DealAndStartPlay()
    {
        SetPhase(GamePhase.DealingRemaining);

        for (int i = 1; i < PLAYER_COUNT; i++)
        {
            int pIdx = (hakemIndex + i) % PLAYER_COUNT;
            var cards = deck.Deal(5);
            players[pIdx].AddCards(cards);

            bool isLocal = (pIdx == MyPlayerIndex);
            InvokeGameEventSafely(
                OnDealBatch,
                nameof(OnDealBatch),
                pIdx,
                new List<Card>(cards),
                isLocal);
            yield return IEWait(cards.Count * 0.15f + 0.2f);
        }

        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < PLAYER_COUNT; i++)
            {
                int pIdx = (hakemIndex + i) % PLAYER_COUNT;
                var cards = deck.Deal(4);
                players[pIdx].AddCards(cards);

                bool isLocal = (pIdx == MyPlayerIndex);
                InvokeGameEventSafely(
                    OnDealBatch,
                    nameof(OnDealBatch),
                    pIdx,
                    new List<Card>(cards),
                    isLocal);

                yield return IEWait(cards.Count * 0.15f + 0.2f);
            }
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].SortHand();

        InvokeGameEventSafely(OnDealAllDone, nameof(OnDealAllDone));
        InvokeGameEventSafely(OnCardsDealt, nameof(OnCardsDealt));
        CardInteraction.CanAllCardsInteract = true;
        SetPhase(GamePhase.Playing);
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundStart();
        }, "RoundStartAudio");

        currentTrick = new TrickManager(trumpSuit);
        SetNextTurn(hakemIndex);
    }


    private IEnumerator IE_EndRound(int winningTeam)
    {
        StopGameplayTimer();

        int loserTricks = (winningTeam == 0) ? team1Tricks : team0Tricks;
        int losingTeam = (winningTeam == 0) ? 1 : 0;

        int currentHakemTeam = players[hakemIndex].TeamIndex;

        int points = 1;

        if (loserTricks == 0)
        {
            if (losingTeam == currentHakemTeam)
            {
                points = HokmMatchConfig.I.HakemKoutBonusPoints;
            }
            else
            {
                points = HokmMatchConfig.I.KoutBonusPoints;
            }
        }

        if (winningTeam == 0) team0MatchScore += points;
        else team1MatchScore += points;

        if (winningTeam != currentHakemTeam)
        {
            hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;
        }

        lastRoundWinnerTeam = winningTeam;

        Debug.Log($"[ROUND] Score: T0={team0MatchScore} T1={team1MatchScore}, Need={HokmMatchConfig.I.WinsNeeded} wins");

        SetPhase(GamePhase.RoundOver);
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundEnd();
        }, "RoundEndAudio");

        InvokeGameEventSafely(OnRoundOver, nameof(OnRoundOver), winningTeam);
        InvokeGameEventSafely(
            OnRoundScored,
            nameof(OnRoundScored),
            winningTeam,
            points,
            winningTeam == 0 ? team0MatchScore : team1MatchScore);

        yield return IEWait(HokmMatchConfig.I.RoundEndDelay);

        if (team0MatchScore >= HokmMatchConfig.I.WinsNeeded || team1MatchScore >= HokmMatchConfig.I.WinsNeeded)
        {
            int winner = team0MatchScore >= HokmMatchConfig.I.WinsNeeded ? 0 : 1;
            EndMatch(winner);
            yield break;
        }

        currentHandInRound++;
        redealCountInCurrentHand = 0;

        roundSeed = GenerateDeterministicSeed();

        IECall(IE_StartRound());
    }

    private int GetPlayerIndexBySessionId(int playerId)
    {
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i < Members.Count && Members[i].PlayerId == playerId)
                return i;
        }
        return -1;
    }

    public override void OnEnterMember(SessionMember sp)
    {
        base.OnEnterMember(sp);

        if (!hasSessionStarted)
        {
            InitBots();
        }

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);
        if (pIdx != -1)
        {
            if (sp.Type != MemberType.Bot)
            {
                if (hasGivenUp != null && !hasGivenUp[pIdx])
                {
                    DisableBotTakeover(pIdx);

                    if (hasSessionStarted)
                    {
                        Debug.Log($"<color=green>[Network] Player {pIdx} reconnected! Bot disabled.</color>");
                    }
                }
            }
        }

        if (hasSessionStarted) TryBotAction();
    }

    public override void OnExitMember(SessionMember sp)
    {
        base.OnExitMember(sp);

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);
        if (pIdx != -1 && hasGivenUp != null && !hasGivenUp[pIdx])
        {
            EnableHardBotTakeover(pIdx);
            Debug.Log($"<color=red>[Network] Player {pIdx} disconnected. Bot taking over.</color>");
            TryBotAction();
        }
    }

    public override void OnGiveUpMember(SessionMember sp)
    {
        base.OnGiveUpMember(sp);

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);
        if (pIdx != -1)
        {
            EnableHardBotTakeover(pIdx);
            if (hasGivenUp != null) hasGivenUp[pIdx] = true;
            Debug.Log($"<color=red>[Network] Player {pIdx} GAVE UP. Bot permanently takes over.</color>");
            TryBotAction();
        }
    }

    private void EndMatch(int winnerTeam)
    {
        Debug.Log($"[MATCH] 🏆 Team {winnerTeam} wins! Final: T0={team0MatchScore} T1={team1MatchScore}");
        SetPhase(GamePhase.MatchOver);

        int myTeam = players[MyPlayerIndex].TeamIndex;
        bool isWinner = (myTeam == winnerTeam);

        int myPoints = (myTeam == 0) ? team0MatchScore : team1MatchScore;

        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp)
            {
                if (isWinner) HokmAudioManager.Instance?.PlayWin();
                else HokmAudioManager.Instance?.PlayLose();
            }
        }, "MatchResultAudio");

        string activeModeName = MatchmakingManager.CurrentMode != null
            ? MatchmakingManager.CurrentMode.modeName
            : PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty);

        bool isFriendlyMatch = MatchmakingManager.IsFriendlyMatch || activeModeName == "Friendly";

        if (!isFriendlyMatch &&
            HokmMatchConfig.TryGetWinsNeededForMode(activeModeName, out _))
        {
            CurrencyType rewardType = MatchmakingManager.CurrentMode != null
                ? MatchmakingManager.CurrentMode.rewardType
                : CurrencyType.Coin;

            RequestMatchReward(activeModeName, rewardType, isWinner, myPoints);
        }
        else if (isFriendlyMatch)
        {
            Debug.Log("[MATCH] بازی دوستانه به پایان رسید. بدون تخصیص پاداش یا کسر سکه/کاپ.");
        }
        else
        {
            Debug.LogError("[Reward] Could not resolve the active table mode after reconnect; reward request was not sent.");
        }

        InvokeGameEventSafely(OnMatchOver, nameof(OnMatchOver), winnerTeam);

        RunPresentationSafely(() =>
        {
            string chatRoomId = ClientFlexData["MatchInfo"]["ChatRoomId"].asString;

            if (!string.IsNullOrEmpty(chatRoomId))
            {
                int realPlayerCount = 0;
                for (int i = 0; i < PLAYER_COUNT; i++)
                {
                    if (!IsBot(i)) realPlayerCount++;
                }

                if (realPlayerCount > 1)
                {
                    ChatRoomUI.Instance.OpenMatchChat($"match_{chatRoomId}");
                    StartCoroutine(IE_BotGoodbyeChatSequence(chatRoomId));
                }
                else
                {
                    Debug.Log("[Chat] Not enough real players to open match chat.");
                }
            }
        }, "MatchEndChat");

        FinishInfo finishInfo = new FinishInfo();

        foreach (var team in Teams)
        {
            int teamScore;
            if (team.TeamId == 0)
                teamScore = team0MatchScore;
            else
                teamScore = team1MatchScore;

            finishInfo.SetTeamScore(team.TeamId, teamScore);
        }

        if (PlayerPrefs.GetInt("IsFirstMatchEverPlayed", 0) == 0)
        {
            PlayerPrefs.SetInt("IsFirstMatchEverPlayed", 1);
            PlayerPrefs.SetInt("HasCompletedFirstGame", 1);
            PlayerPrefs.Save();
        }

        FinishGame(finishInfo);
    }

    private IEnumerator IE_BotGoodbyeChatSequence(string chatRoomId)
    {
        const float connectionTimeoutSeconds = 10f;
        float remainingTime = connectionTimeoutSeconds;

        while (ChatRoomManager.Instance == null || !ChatRoomManager.Instance.IsConnected)
        {
            remainingTime -= UnityEngine.Time.unscaledDeltaTime;
            if (remainingTime <= 0f)
            {
                Debug.LogWarning("[Chat] Timed out waiting for the match chat connection.");
                yield break;
            }

            yield return null;
        }

        yield return new WaitForSeconds(0.5f);

        if (MatchVoiceController.Instance != null)
        {
            MatchVoiceController.Instance.ActivateVoiceChatInScene(chatRoomId);
        }

        yield return new WaitForSeconds(0.5f);

    }

    public void RequestMatchReward(GameModeConfig modeConfig, bool isWinner, int myPoints)
    {
        if (modeConfig == null) return;

        RequestMatchReward(modeConfig.modeName, modeConfig.rewardType, isWinner, myPoints, modeConfig);
    }

    private void RequestMatchReward(
        string modeName,
        CurrencyType rewardType,
        bool isWinner,
        int myPoints,
        GameModeConfig modeConfig = null)
    {
        Entity economyEntity = TetraServer.EntityManager.GetEntity("Economy", "Manager");

        if (economyEntity != null)
        {
            FlexData requestData = new FlexData();
            requestData["ModeName"].asString = modeName;
            requestData["IsWinner"].asBool = isWinner;

            requestData["MyPoints"].asInt = myPoints;

            requestData["RewardType"].asInt = (int)rewardType;

            // Preserve the existing payload for the normal matchmaking path.
            // The current server does not use these values, and reconnect can
            // safely omit them when the runtime-only CurrentMode was lost.
            if (modeConfig != null)
            {
                requestData["RewardAmount"].asInt = modeConfig.rewardAmount;
                requestData["XpReward"].asInt = modeConfig.xpReward;
                requestData["WinTrophy"].asInt = modeConfig.winTrophy;
                requestData["LoseTrophyPenalty"].asInt = modeConfig.loseTrophyPenalty;
            }

            economyEntity.RPC("ClaimMatchReward", (RPCCallBack cb) =>
            {
                if (cb.Success)
                {
                    Debug.Log("[Reward] Match reward processed successfully.");
                    CurrencyManager.Refresh();
                }
                else
                {
                    Debug.LogError("[Reward] Failed to claim match reward.");
                }
            }, requestData);
        }
    }

    private void CommitNextTurnState(int nextPlayerIndex)
    {
        StopGameplayTimer();
        InvalidatePendingLocalCardForTurnAdvance();
        AdvanceTurnToken();
        currentTurnIndex = nextPlayerIndex;

        // On the opponent's turn local cards remain inspectable, while
        // CardInteraction still blocks every gameplay action independently.
        CardInteraction.CanAllCardsInteract = CanUseLocalCardInteractions();
    }

    private void NotifyAndRunCommittedTurn()
    {
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);
        StartGameplayTimer(
            TimerType.PlayingCard,
            TurnTimerConfig.I.playCardDuration,
            currentTurnIndex);
        TryBotAction();
    }

    private void SetNextTurn(int nextPlayerIndex)
    {
        CommitNextTurnState(nextPlayerIndex);
        NotifyAndRunCommittedTurn();
    }

    private int GenerateDeterministicSeed()
    {
        if (initialBaseSeed == -1) initialBaseSeed = 123456;

        long calculatedSeed = (long)initialBaseSeed +
                              (currentHandInRound * 789101L) +
                              (redealCountInCurrentHand * 456787L);

        return (int)(Mathf.Abs((int)(calculatedSeed % 1000000)));
    }
}
