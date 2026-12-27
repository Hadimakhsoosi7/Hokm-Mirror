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
            // Liars hands are not in Players, so this would mark every card as illegal.
            if (IsLiarsMode) return;

            // Cards stay inspectable while the local player is bidding.
            bool isMyTurn = MyPlayerIndex == nextPlayerIndex && currentPhase != GamePhase.Bidding;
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
            TurnTimerManager.I.AdvanceGameTime(Time, IsCatchingUp || IsSessionPlayback);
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
        TrySendMatchIntroReady();
    }

    private void EnterCatchUpMode(string reason)
    {
        if (IsCatchingUp) return;

        IsCatchingUp = true;
        if (!IsTutorial) AnalyticsManager.Track("catchup_started", new { schema_v = 2, mode = activeModeName });
        // Invalidate decisions started before replay. OnCatchupFinished elects
        // the current proxy again after all historical turns have been applied.
        currentBotActionToken++;
        CardInteraction.CanAllCardsInteract = false;

        GameLog.Log($"<color=magenta>[HOKM-002][CatchUp] Entered: {reason}</color>");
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

        GameLog.Log(
            $"<color=magenta>[HOKM-009][CatchUp] Done. " +
            $"Phase={currentPhase}, Turn={currentTurnIndex}, " +
            $"TimerRunning={timer.IsRunning}, Remaining={timer.Remaining:F2}s. " +
            $"The deterministic deadline was preserved.</color>");

        InvokeGameEventSafely(OnPhaseChanged, nameof(OnPhaseChanged), currentPhase);
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);

        InvokeGameEventSafely(OnCatchupCompletedEvent, nameof(OnCatchupCompletedEvent));
        if (!IsTutorial) AnalyticsManager.Track("catchup_completed", new { mode = activeModeName });
        CardInteraction.CanAllCardsInteract = CanUseLocalCardInteractions();

        TryBotAction();
    }

    private bool hasSessionStarted = false;

    public override void OnSessionStart()
    {
        if (hasSessionStarted)
        {
            GameLog.Log("<color=red>Prevented double Session Start!</color>");
            return;
        }

        if (MatchmakingManager.UsesTeamLobby) RestoreFriendlySeats();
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
        if (MatchmakingManager.UsesTeamLobby && !IsTutorial)
        {
            for (int i = 0; i < Members.Count && i < PLAYER_COUNT; i++)
            {
                hasGivenUp[i] = Members[i].Giveup;
                if (Members[i].Left || hasGivenUp[i]) EnableHardBotTakeover(i);
            }
        }

        roundSeed = RandomRange(100000, 999999);
        initialBaseSeed = roundSeed;

        hakemIndex = RandomRange(0, PLAYER_COUNT);
        TutorialOnSessionStart();
        if (!IsTutorial && !IsSessionPlayback)
        {
            int bots = 0;
            for (int i = 0; i < PLAYER_COUNT; i++) if (IsBot(i)) bots++;
            string policy = "none", gap = null;
            try
            {
                for (int i = 0; i < PLAYER_COUNT; i++)
                {
                    if (!IsBot(i)) continue;
                    if (botDifficulties == null || i >= botDifficulties.Length) { policy = "unknown"; break; }
                    string difficulty = botDifficulties[i].ToString().ToLowerInvariant();
                    policy = policy == "none" || policy == difficulty ? difficulty : "mixed";
                }
            }
            catch (System.Exception) { policy = "unknown"; }
            try
            {
                int maxGap = -1;
                for (int i = 0; i < PLAYER_COUNT; i++)
                {
                    if (!IsBot(i) && i != MyPlayerIndex && (i % 2 != MyPlayerIndex % 2 || IsLiarsMode) && i < Members.Count && Members[i] != null)
                    {
                        int? remote = ProfileManager.GetRemoteLevel(Members[i].Avatar);
                        if (remote.HasValue && remote.Value > 0 && ProgressManager.CurrentLevel > 0)
                            maxGap = Mathf.Max(maxGap, Mathf.Abs(remote.Value - ProgressManager.CurrentLevel));
                    }
                }
                gap = maxGap switch { < 0 => null, 0 => "equal", <= 2 => "l1_2", <= 5 => "l3_5", <= 10 => "l6_10", _ => "l11_plus" };
            }
            catch (System.Exception) { gap = null; }
            AnalyticsManager.ReportMatch(IdHash, activeModeName, bots: bots, seats: PLAYER_COUNT, botPolicy: policy, opponentGap: gap);
        }
        currentHandInRound = 1;

        PrepareMatchIntro();
        IECall(IsLiarsMode ? IE_LiarsStartMatch() : IE_StartRound());
    }

    // Tetra resolves packets by PlayerId. Only the gameplay order changes here, once,
    // before teams, local input, bot ownership, UI and dealing use the member list.
    private void RestoreFriendlySeats()
    {
        if (Members == null || Members.Count != PLAYER_COUNT) return;
        var ordered = new SessionMember[PLAYER_COUNT];
        var bots = new List<SessionMember>();
        foreach (var member in Members)
        {
            if (member == null) return;
            if (member.Type == MemberType.Bot) { bots.Add(member); continue; }
            var input = member.InputFlexData;
            if (input == null || !input.Exist("FriendlyV2") || !input["FriendlyV2"].asBoolDef(false) ||
                input["ModeName"].asStringDef("") != "Friendly") return;
            int seat = input["Seat"].asIntDef(-1);
            if (seat < 0 || seat >= PLAYER_COUNT || ordered[seat] != null)
            {
                Debug.LogError("[Friendly] Invalid seat assignment. Keeping session order.");
                return;
            }
            ordered[seat] = member;
        }
        if (bots.Count == PLAYER_COUNT) return;
        bots.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
        int nextBot = 0;
        for (int i = 0; i < PLAYER_COUNT; i++)
            Members[i] = ordered[i] ?? bots[nextBot++];
        _myPlayerIndex = -1;
    }

    private static IGameRules CreateSessionRules(string modeName, SessionMember authority)
    {
        FlexData input = authority != null ? authority.InputFlexData : null;

        switch (modeName)
        {
            case CoupRules.ModeName:
                return new CoupRules(
                    ReadRuleSwitch(input, HokmMatchConfig.CoupOnCutInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.CoupOnJackInputKey));

            case UpsideRules.ModeName:
                return new UpsideRules(
                    ReadRuleSwitch(input, HokmMatchConfig.UpsideRevolutionInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.UpsideBlindHakemInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.UpsideFlameInputKey));

            case TreasureRules.ModeName:
                return new TreasureRules(
                    ReadRuleSwitch(input, HokmMatchConfig.TreasureStarsInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.TreasureBombInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.TreasureGoldenInputKey));

            case ThunderRules.ModeName:
                return new ThunderRules(
                    ReadRuleSwitch(input, HokmMatchConfig.ThunderTenCardInputKey),
                    ReadRuleSwitch(input, HokmMatchConfig.ThunderSpeedRumbleInputKey));

            default:
                return GameModes.CreateRules(modeName);
        }
    }

    private static bool ReadRuleSwitch(FlexData input, string key)
    {
        return input == null || !input.Exist(key) || input[key].asBoolDef(true);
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
                int resolvedWins = GameModes.ResolveWinsNeeded(modeName, winsNeeded, mappedWins);

                if (winsNeeded > 0 && winsNeeded != resolvedWins)
                {
                    GameLog.LogWarning(
                        $"[HOKM-004][Rules] Ignored WinsNeeded={winsNeeded} for " +
                        $"{modeName}; expected {resolvedWins}.");
                }

                if (winsNeeded != resolvedWins || resolvedWins == mappedWins)
                {
                    source = "CanonicalModeMap";
                }

                winsNeeded = resolvedWins;
            }

            if (MatchmakingManager.UsesTeamLobby && modeName == "Friendly" &&
                winsNeeded != 1 && winsNeeded != 3 && winsNeeded != 5 && winsNeeded != 7)
                winsNeeded = 1;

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

            // Every client and every reconnect reads the same session ModeName.
            gameRules = CreateSessionRules(modeName, authority);
            botPolicy = GameModes.CreateBotPolicy(modeName, gameRules);
            activeModeName = modeName;
            Tetra.Voice.VoiceChatManager.Instance?.SetFriendlyMode(!IsTutorial && modeName == "Friendly");
            if (!IsTutorial && modeName == "Friendly" && authority != null)
            {
                // Voice is granted per player: the rules authority may be an older build without it.
                FlexData input = null;
                foreach (var member in Members)
                    if (member != null && OwnerPlayer != null && member.PlayerId == OwnerPlayer.PlayerId)
                        input = member.InputFlexData;
                string voiceRoom = input != null && input.Exist("FriendlyVoiceRoom")
                    ? input["FriendlyVoiceRoom"].asStringDef("") : "";
                var voice = Tetra.Voice.VoiceChatManager.Instance;
                if (voice == null && !string.IsNullOrEmpty(voiceRoom))
                    voice = new GameObject("VoiceChatManager").AddComponent<Tetra.Voice.VoiceChatManager>();
                voice?.SetFriendlyMode(true);
                voice?.SetFriendlyRoom(voiceRoom);
            }
            if (!IsTutorial && MatchmakingManager.UsesTeamLobby) MatchmakingManager.RestoreSessionMode(modeName);
            liarsGame = modeName == LiarsGame.ModeName ? new LiarsGame(ReadLiarsSettings(authority)) : null;

            if (rulesMismatch)
            {
                Debug.LogError(
                    $"[HOKM-004][Rules] Session members declared different rules. " +
                    $"Using deterministic authority PlayerId={authorityPlayerId}.");
            }

            GameLog.Log(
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
        ResetRoundPoints();
        gameRules.BeginRound(roundSeed);
        if (!IsTutorial && !IsCatchingUp && !IsSessionPlayback)
            PlayerEngagementAnalytics.Hand(IdHash, currentHandInRound, activeModeName, false);
        playedCardsThisRound.Clear();
        ResetSearchRoundState();
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        if (initialBaseSeed == -1) initialBaseSeed = roundSeed;

        deck = gameRules.CreateDeck(roundSeed);
        TutorialPrepareRound();

        InvokeGameEventSafely(
            OnPlayableCardsUpdated,
            nameof(OnPlayableCardsUpdated),
            MyPlayerIndex,
            new List<Card>(),
            false);
        InvokeGameEventSafely(OnDealClearAll, nameof(OnDealClearAll));
        CardInteraction.CanAllCardsInteract = false;
        yield return IE_WaitForOpeningDeal(0.3f);

        roundDealerIndex = hakemIndex;
        winningBid = 0;
        currentAuction = gameRules.CreateAuction(hakemIndex, PLAYER_COUNT);
        if (currentAuction != null)
        {
            IECall(IE_DealAndStartBidding());
            yield break;
        }

        SetPhase(GamePhase.DealingFirstFive);

        var firstFive = deck.Deal(gameRules.InitialDealCount);
        players[hakemIndex].AddCards(firstFive);
        players[hakemIndex].SortHand();

        bool hakemIsLocal = (hakemIndex == MyPlayerIndex);
        InvokeGameEventSafely(
            OnDealBatch,
            nameof(OnDealBatch),
            hakemIndex,
            new List<Card>(firstFive),
            hakemIsLocal && !gameRules.HidesCardsUntilTrump);

        yield return IEWait(firstFive.Count * 0.15f + 0.5f);

        BeginTrumpSelection(firstFive);
    }

    private void BeginTrumpSelection(List<Card> hakemCards)
    {
        ClearReDealPending();
        SetPhase(GamePhase.ChoosingTrump);
        InvokeGameEventSafely(
            OnHakemMustChooseTrump,
            nameof(OnHakemMustChooseTrump),
            hakemIndex,
            new List<Card>(hakemCards));
        StartGameplayTimer(
            TimerType.ChoosingTrump,
            TurnTimerConfig.I.chooseTrumpDuration,
            hakemIndex);
        TryBotAction();
    }


    private IEnumerator IE_DealAndStartPlay()
    {
        SetPhase(GamePhase.DealingRemaining);

        // A bidding mode has already dealt every card before the auction.
        if (currentAuction == null)
        {
            foreach (DealStep step in gameRules.RemainingDealSteps)
            {
                int pIdx = (hakemIndex + step.SeatOffsetFromHakem) % PLAYER_COUNT;
                var cards = deck.Deal(step.CardCount);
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

            for (int i = 0; i < PLAYER_COUNT; i++)
                players[i].SortHand();

            InvokeGameEventSafely(OnDealAllDone, nameof(OnDealAllDone));
            InvokeGameEventSafely(OnCardsDealt, nameof(OnCardsDealt));
        }

        CardInteraction.CanAllCardsInteract = true;
        SetPhase(GamePhase.Playing);
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundStart();
        }, "RoundStartAudio");

        currentTrick = new TrickManager(gameRules, trumpSuit);
        SetNextTurn(hakemIndex);
    }


    private IEnumerator IE_EndRound(int winningTeam)
    {
        StopGameplayTimer();
        if (TutorialHandlesRoundEnd(winningTeam)) yield break;

        int currentHakemTeam = players[hakemIndex].TeamIndex;

        RoundScore roundScore = gameRules.ScoreRound(
            new RoundContext(
                winningTeam,
                team0Tricks,
                team1Tricks,
                currentHakemTeam,
                winningBid,
                GetFinalRoundPoints(0, currentHakemTeam),
                GetFinalRoundPoints(1, currentHakemTeam)));

        winningTeam = roundScore.WinningTeam;
        int points = winningTeam == 0 ? roundScore.Team0Delta : roundScore.Team1Delta;

        team0MatchScore += roundScore.Team0Delta;
        team1MatchScore += roundScore.Team1Delta;
        if (!IsTutorial && !IsCatchingUp && !IsSessionPlayback)
        {
            if (MyPlayerIndex >= 0 && MyPlayerIndex < players.Length && players[MyPlayerIndex] != null)
            {
                int team = players[MyPlayerIndex].TeamIndex;
                PlayerEngagementAnalytics.Round(team == winningTeam, hakemIndex == MyPlayerIndex,
                    currentAuction != null && currentHakemTeam == team, (int)trumpSuit,
                    team == 0 ? team1MatchScore - team0MatchScore : team0MatchScore - team1MatchScore);
            }
            PlayerEngagementAnalytics.Hand(IdHash, currentHandInRound, activeModeName, true);
        }

        ReportGuinnessHand();
        hakemIndex = gameRules.GetNextHakem(roundDealerIndex, currentHakemTeam, winningTeam, PLAYER_COUNT);

        lastRoundWinnerTeam = winningTeam;

        ReportRoundHashForDesyncCheck();

        GameLog.Log($"[ROUND] Score: T0={team0MatchScore} T1={team1MatchScore}, Need={HokmMatchConfig.I.WinsNeeded} wins");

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

        if (gameRules.TryGetMatchWinner(
                team0MatchScore,
                team1MatchScore,
                HokmMatchConfig.I.WinsNeeded,
                out int matchWinner))
        {
            EndMatch(matchWinner);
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
                        GameLog.Log($"<color=green>[Network] Player {pIdx} reconnected! Bot disabled.</color>");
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
            GameLog.Log($"<color=red>[Network] Player {pIdx} disconnected. Bot taking over.</color>");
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
            GameLog.Log($"<color=red>[Network] Player {pIdx} GAVE UP. Bot permanently takes over.</color>");
            TryBotAction();
        }
    }

    public bool IsFriendlySession => MatchmakingManager.IsFriendlyMatch || activeModeName == "Friendly";

    /// <summary>Friendly players talk during the match; other tables chat after it when another human is left.</summary>
    public bool IsMatchChatAvailable
    {
        get
        {
            if (IsTutorial || IsFriendlySession || ChatRoomUI.Instance == null || string.IsNullOrEmpty(PeekSessionId))
                return false;
            int realPlayerCount = 0;
            for (int i = 0; i < PLAYER_COUNT; i++)
                if (!IsBot(i)) realPlayerCount++;
            return realPlayerCount > 1;
        }
    }

    private void EndMatch(int winnerTeam)
    {
        GameLog.Log($"[MATCH] 🏆 Team {winnerTeam} wins! Final: T0={team0MatchScore} T1={team1MatchScore}");
        Tetra.Voice.VoiceChatManager.Instance?.SetFriendlyRoom(null);
        SetPhase(GamePhase.MatchOver);
        StopAllSuspendTimers();

        int myTeam = players[MyPlayerIndex].TeamIndex;
        bool isWinner = (myTeam == winnerTeam);


        if (IsLiarsMode)
        {
            // Last player standing: one winner, three losers.
            isWinner = MyPlayerIndex == liarsGame.Winner;
        }

        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp)
            {
                if (isWinner) HokmAudioManager.Instance?.PlayWin();
                else HokmAudioManager.Instance?.PlayLose();
            }
        }, "MatchResultAudio");

        string activeModeName = PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty);
        bool isFriendlyMatch = MatchmakingManager.IsFriendlyMatch || activeModeName == "Friendly";

        if (!IsTutorial && !IsSessionPlayback)
            AnalyticsManager.ReportMatch(IdHash, this.activeModeName, isWinner,
                margin: IsLiarsMode ? (int?)null : Mathf.Abs(team0MatchScore - team1MatchScore));
        InvokeGameEventSafely(OnMatchOver, nameof(OnMatchOver), winnerTeam);

        RunPresentationSafely(() =>
        {
            if (IsMatchChatAvailable) ChatRoomUI.Instance.PrepareMatchChat($"match_{PeekSessionId}");
        }, "MatchEndChat");

        FinishInfo finishInfo = new FinishInfo();

        foreach (var team in Teams)
        {
            // Tetra has four one-member teams. Hokm partnerships follow seat
            // order (0+2 versus 1+3), not Tetra's team identifiers.
            int seat = Members.FindIndex(member => member.TeamId == team.TeamId);
            if (seat < 0)
                throw new System.InvalidOperationException("Missing member for finished team " + team.TeamId);
            // Tarneeb scores can be negative; finish scores stay non-negative.
            int finishScore = IsLiarsMode
                ? (seat == liarsGame.Winner ? 1 : 0)
                : (seat % 2 == 0 ? team0MatchScore : team1MatchScore);
            finishInfo.SetTeamScore(team.TeamId, Mathf.Max(0, finishScore));
        }

        if (PlayerPrefs.GetInt(PrefsKeys.IsFirstMatchEverPlayed, 0) == 0)
        {
            PlayerPrefs.SetInt(PrefsKeys.IsFirstMatchEverPlayed, 1);
            PlayerPrefs.SetInt(PrefsKeys.HasCompletedFirstGame, 1);
            PlayerPrefs.Save();
        }

        if (!isFriendlyMatch)
            DailyWinStreakSync.RefreshAfterMatch();
        FinishGame(finishInfo);
    }

    // Existing exit UI calls this immediately before Giveup(). The server settles that event.
    public void RequestMatchReward(GameModeConfig modeConfig, bool isWinner, int myPoints) { }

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
        if (!IsTutorial && !IsSessionPlayback && !IsCatchingUp)
            PlayerEngagementAnalytics.TurnChanged(currentTurnIndex == MyPlayerIndex && CanUseLocalCardInteractions());
        InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), currentTurnIndex);
        StartGameplayTimer(
            TimerType.PlayingCard,
            gameRules.PlayCardSeconds > 0f ? gameRules.PlayCardSeconds : TurnTimerConfig.I.playCardDuration,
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
