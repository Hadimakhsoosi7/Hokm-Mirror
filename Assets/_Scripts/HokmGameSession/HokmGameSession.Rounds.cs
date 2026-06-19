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

        TurnTimerManager.I.Initialize(this);

        OnTurnChanged += (nextPlayerIndex) => {
            bool isMyTurn = (MyPlayerIndex == nextPlayerIndex);
            var playableCards = GetPlayableCardsForPlayer(MyPlayerIndex);

            OnPlayableCardsUpdated?.Invoke(MyPlayerIndex, playableCards, isMyTurn);
        };
    }

    public override void NetUpdate()
    {
        base.NetUpdate();

        netUpdatesThisFrame++;

        if (netUpdatesThisFrame > CATCHUP_THRESHOLD && !IsCatchingUp)
        {
            IsCatchingUp = true;
        }
    }

    private void LateUpdate()
    {
        if (IsCatchingUp && netUpdatesThisFrame <= CATCHUP_THRESHOLD)
        {
            IsCatchingUp = false;
            OnCatchupFinished();
        }

        netUpdatesThisFrame = 0;
    }

    private void OnCatchupFinished()
    {
        Debug.Log("<color=magenta>[Client] Catch-Up Done! Resuming Game...</color>");

        OnPhaseChanged?.Invoke(currentPhase);
        OnTurnChanged?.Invoke(currentTurnIndex);

        if (currentPhase == GamePhase.ChoosingTrump)
        {
            TurnTimerManager.I.StartTimer(TimerType.ChoosingTrump, TurnTimerConfig.I.chooseTrumpDuration, this);
        }
        else if (currentPhase == GamePhase.Playing)
        {
            TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
        }

        OnCatchupCompletedEvent?.Invoke();
        CardInteraction.CanAllCardsInteract = true;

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
        hasSessionStarted = true;

        base.OnSessionStart();

        hasGivenUp = new bool[PLAYER_COUNT];
        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = i < Members.Count ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        roundSeed = RandomRange(100000, 999999);
        initialBaseSeed = roundSeed;

        hakemIndex = RandomRange(0, PLAYER_COUNT);
        currentHandInRound = 1;

        IECall(IE_StartRound());
    }

    private IEnumerator IE_StartRound()
    {
        team0Tricks = team1Tricks = trickNumber = 0;
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        if (initialBaseSeed == -1) initialBaseSeed = roundSeed;

        deck = new Deck(roundSeed);

        Debug.Log($"[DEAL-DEBUG] Round={currentHandInRound}, Seed={roundSeed}, Hakem=P{hakemIndex}, MyPlayerIndex={MyPlayerIndex}");

        OnPlayableCardsUpdated?.Invoke(MyPlayerIndex, new List<Card>(), false);
        OnDealClearAll?.Invoke();
        CardInteraction.CanAllCardsInteract = false;
        yield return IEWait(0.3f);

        SetPhase(GamePhase.DealingFirstFive);

        var firstFive = deck.Deal(5);
        players[hakemIndex].AddCards(firstFive);
        players[hakemIndex].SortHand();

        string cardStr = "";
        foreach (var c in firstFive) cardStr += c.ToEmojiString() + " ";
        Debug.Log($"[DEAL-DEBUG] Hakem(P{hakemIndex}) first 5: {cardStr}");

        bool hakemIsLocal = (hakemIndex == MyPlayerIndex);
        OnDealBatch?.Invoke(hakemIndex, new List<Card>(firstFive), hakemIsLocal);

        yield return IEWait(firstFive.Count * 0.15f + 0.5f);

        SetPhase(GamePhase.ChoosingTrump);
        OnHakemMustChooseTrump?.Invoke(hakemIndex, new List<Card>(firstFive));
        TurnTimerManager.I.StartTimer(TimerType.ChoosingTrump, TurnTimerConfig.I.chooseTrumpDuration, this);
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

            string cardStr = "";
            foreach (var c in cards) cardStr += c.ToEmojiString() + " ";
            Debug.Log($"[DEAL-DEBUG] P{pIdx} batch-5: {cardStr}");

            bool isLocal = (pIdx == MyPlayerIndex);
            OnDealBatch?.Invoke(pIdx, new List<Card>(cards), isLocal);
            yield return IEWait(cards.Count * 0.15f + 0.2f);
        }

        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < PLAYER_COUNT; i++)
            {
                int pIdx = (hakemIndex + i) % PLAYER_COUNT;
                var cards = deck.Deal(4);
                players[pIdx].AddCards(cards);

                string cardStr = "";
                foreach (var c in cards) cardStr += c.ToEmojiString() + " ";
                //Debug.Log($"[DEAL-DEBUG] P{pIdx} batch-4 round{round}: {cardStr}");

                bool isLocal = (pIdx == MyPlayerIndex);
                OnDealBatch?.Invoke(pIdx, new List<Card>(cards), isLocal);

                yield return IEWait(cards.Count * 0.15f + 0.2f);
            }
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string handStr = "";
            foreach (var c in players[i].Hand) handStr += c.ToEmojiString() + " ";
            //Debug.Log($"[DEAL-DEBUG] Final hand P{i}: {handStr}");
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].SortHand();

        OnDealAllDone?.Invoke();
        OnCardsDealt?.Invoke();
        CardInteraction.CanAllCardsInteract = true;
        SetPhase(GamePhase.Playing);
        if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundStart();

        currentTrick = new TrickManager(trumpSuit);
        SetNextTurn(hakemIndex);
    }


    private IEnumerator IE_EndRound(int winningTeam)
    {
        TurnTimerManager.I.Stop();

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
        if (!IsCatchingUp) HokmAudioManager.Instance?.PlayRoundEnd();

        OnRoundOver?.Invoke(winningTeam);
        OnRoundScored?.Invoke(winningTeam, points, winningTeam == 0 ? team0MatchScore : team1MatchScore);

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
                    if (isBot != null) isBot[pIdx] = false;

                    if (hasSessionStarted)
                    {
                        Debug.Log($"<color=green>[Network] Player {pIdx} reconnected! Bot disabled.</color>");
                    }
                }
            }
        }
    }

    public override void OnExitMember(SessionMember sp)
    {
        base.OnExitMember(sp);

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);
        if (pIdx != -1 && hasGivenUp != null && !hasGivenUp[pIdx])
        {
            if (isBot != null) isBot[pIdx] = true;
            Debug.Log($"<color=red>[Network] Player {pIdx} disconnected. Bot taking over.</color>");

            if (currentPhase == GamePhase.Playing && currentTurnIndex == pIdx)
                TryBotAction();
            else if (currentPhase == GamePhase.ChoosingTrump && hakemIndex == pIdx)
                TryBotAction();
        }
    }

    public override void OnGiveUpMember(SessionMember sp)
    {
        base.OnGiveUpMember(sp);

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);
        if (pIdx != -1)
        {
            if (isBot != null) isBot[pIdx] = true;
            if (hasGivenUp != null) hasGivenUp[pIdx] = true;
            Debug.Log($"<color=red>[Network] Player {pIdx} GAVE UP. Bot permanently takes over.</color>");

            if (currentPhase == GamePhase.Playing && currentTurnIndex == pIdx)
                TryBotAction();
            else if (currentPhase == GamePhase.ChoosingTrump && hakemIndex == pIdx)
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

        if (!IsCatchingUp)
        {
            if (isWinner) HokmAudioManager.Instance?.PlayWin();
            else HokmAudioManager.Instance?.PlayLose();
        }

        if (MatchmakingManager.CurrentMode != null)
        {
            RequestMatchReward(MatchmakingManager.CurrentMode, isWinner, myPoints);
        }

        OnMatchOver?.Invoke(winnerTeam);

        string chatRoomId = ClientFlexData["MatchInfo"]["ChatRoomId"].asString;

        if (!string.IsNullOrEmpty(chatRoomId))
        {
            // فقط درخواست باز شدن چت رو می‌دیم
            ChatRoomUI.Instance.OpenMatchChat($"match_{chatRoomId}");

            // چک کردن تعداد پلیرها و تزریق پیام ویس رو می‌بریم داخل کوروتین!
            // دقت کن که chatRoomId رو داریم به عنوان ورودی می‌فرستیم به کوروتین
            StartCoroutine(IE_BotGoodbyeChatSequence(chatRoomId));
        }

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
        // ۱. ترمز می‌گیریم تا کلاینت کاملاً به سرور وصل بشه
        while (ChatRoomManager.Instance == null || !ChatRoomManager.Instance.IsConnected)
        {
            yield return null;
        }

        // یه مکث کوچیک برای لود شدن کامل UI
        yield return new WaitForSeconds(0.5f);

        // ۲. حالا که وصل شدیم، پلیرهای واقعی رو می‌شمریم
        int realPlayerCount = 0;
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (!IsBot(i)) realPlayerCount++;
        }

        // ۳. اگر پلیر واقعی بیشتر از یکی بود، پیام ویس چت رو تزریق می‌کنیم
        if (realPlayerCount > 1)
        {
            ChatRoomManager.Instance.InjectSystemMessage("sys_voice_invite", chatRoomId);
            yield return new WaitForSeconds(0.5f); // یه مکث کوچیک قبل از پیام بات‌ها
        }

        // ۴. خداحافظی بات‌ها
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (IsBot(i))
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(1.0f, 3.0f));

                string botName = players[i].DisplayName;
                string botAccountId = $"bot_{i}";

                string msg = BotChatDatabase.GetRandomGoodbye();

                ChatRoomManager.Instance.InjectBotFakeMessage(botAccountId, botName, msg);
            }
        }
    }

    public void RequestMatchReward(GameModeConfig modeConfig, bool isWinner, int myPoints)
    {
        Entity economyEntity = TetraServer.EntityManager.GetEntity("Economy", "Manager");

        if (economyEntity != null)
        {
            FlexData requestData = new FlexData();
            requestData["ModeName"].asString = modeConfig.modeName;
            requestData["IsWinner"].asBool = isWinner;

            requestData["MyPoints"].asInt = myPoints;

            requestData["RewardAmount"].asInt = modeConfig.rewardAmount;
            requestData["RewardType"].asInt = (int)modeConfig.rewardType;

            requestData["XpReward"].asInt = modeConfig.xpReward;
            requestData["WinTrophy"].asInt = modeConfig.winTrophy;
            requestData["LoseTrophyPenalty"].asInt = modeConfig.loseTrophyPenalty;

            economyEntity.RPC("ClaimMatchReward", (RPCCallBack cb) =>
            {
                if (cb.Success)
                {
                    Debug.Log($"[Reward] Processed Match Result: {cb.Value}");
                    CurrencyManager.Refresh();
                }
                else
                {
                    Debug.LogError($"[Reward] Failed to claim match reward: {cb.Value}");
                }
            }, requestData);
        }
    }

    private void SetNextTurn(int nextPlayerIndex)
    {
        TurnTimerManager.I.Stop();
        currentTurnIndex = nextPlayerIndex;
        isActionPending = false;

        if (currentTurnIndex == MyPlayerIndex)
        {
            CardInteraction.CanAllCardsInteract = true;
        }

        OnTurnChanged?.Invoke(currentTurnIndex);
        TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
        TryBotAction();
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