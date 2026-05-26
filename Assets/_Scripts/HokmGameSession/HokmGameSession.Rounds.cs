using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;
using Tetra;
using Tetra.Data;

public partial class HokmGameSession
{
    private int currentHandInRound = 0;

    public override void NetStart()
    {
        team0MatchScore = 0;
        team1MatchScore = 0;
        currentHandInRound = 0;

        TurnTimerManager.I.Initialize(this);

        OnTurnChanged += (nextPlayerIndex) => {
            bool isMyTurn = (MyPlayerIndex == nextPlayerIndex);
            var playableCards = GetPlayableCardsForPlayer(MyPlayerIndex);

            var animator = FindObjectOfType<CardDealAnimator>();
            if (animator != null)
            {
                animator.UpdatePlayableState(MyPlayerIndex, playableCards, isMyTurn);
            }
        };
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
        hakemIndex = RandomRange(0, PLAYER_COUNT);

        IECall(IE_StartRound());
    }

    private IEnumerator IE_StartRound()
    {
        team0Tricks = team1Tricks = trickNumber = 0;
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        deck = new Deck(roundSeed);

        Debug.Log($"[DEAL-DEBUG] MyPlayerIndex={MyPlayerIndex}, hakemIndex={hakemIndex}...");

        var animator = FindObjectOfType<CardDealAnimator>();
        if (animator != null)
        {
            animator.UpdatePlayableState(MyPlayerIndex, new List<Card>(), false);
        }
        OnDealClearAll?.Invoke();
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
                Debug.Log($"[DEAL-DEBUG] P{pIdx} batch-4 round{round}: {cardStr}");

                bool isLocal = (pIdx == MyPlayerIndex);
                OnDealBatch?.Invoke(pIdx, new List<Card>(cards), isLocal);

                yield return IEWait(cards.Count * 0.15f + 0.2f);
            }
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string handStr = "";
            foreach (var c in players[i].Hand) handStr += c.ToEmojiString() + " ";
            Debug.Log($"[DEAL-DEBUG] Final hand P{i}: {handStr}");
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].SortHand();

        OnDealAllDone?.Invoke();
        OnCardsDealt?.Invoke();
        SetPhase(GamePhase.Playing);
        HokmAudioManager.Instance?.PlayRoundStart();

        currentTrick = new TrickManager(trumpSuit);
        SetNextTurn(hakemIndex);
    }

    private IEnumerator IE_EndRound(int winningTeam)
    {
        TurnTimerManager.I.Stop();

        int loserTricks = (winningTeam == 0) ? team1Tricks : team0Tricks;
        int points = (loserTricks == 0) ? HokmMatchConfig.I.KoutBonusPoints : 1;

        if (winningTeam == 0) team0MatchScore += points;
        else team1MatchScore += points;
        lastRoundWinnerTeam = winningTeam;

        Debug.Log($"[ROUND] Score: T0={team0MatchScore} T1={team1MatchScore}, Need={HokmMatchConfig.I.WinsNeeded} wins");

        SetPhase(GamePhase.RoundOver);
        HokmAudioManager.Instance?.PlayRoundEnd();
        OnRoundOver?.Invoke(winningTeam);
        OnRoundScored?.Invoke(winningTeam, points, winningTeam == 0 ? team0MatchScore : team1MatchScore);

        yield return IEWait(HokmMatchConfig.I.RoundEndDelay);

        if (team0MatchScore >= HokmMatchConfig.I.WinsNeeded || team1MatchScore >= HokmMatchConfig.I.WinsNeeded)
        {
            int winner = team0MatchScore >= HokmMatchConfig.I.WinsNeeded ? 0 : 1;
            EndMatch(winner);
            yield break;
        }

        if (lastRoundWinnerTeam != players[hakemIndex].TeamIndex)
            hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;

        roundSeed = RandomRange(0, 999999);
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

    private GameStateSnapshot CreateStateSnapshot(int targetPlayerIndex)
    {
        var snapshot = new GameStateSnapshot
        {
            currentPhase = this.currentPhase,
            trumpSuit = this.trumpSuit,
            hakemIndex = this.hakemIndex,
            currentTurnIndex = this.currentTurnIndex,
            trickNumber = this.trickNumber,
            team0Tricks = this.team0Tricks,
            team1Tricks = this.team1Tricks,
            team0MatchScore = this.team0MatchScore,
            team1MatchScore = this.team1MatchScore,
            lastRoundWinnerTeam = this.lastRoundWinnerTeam,
            validCutsInCurrentTrick = this.validCutsInCurrentTrick,
            roundSeed = this.roundSeed
        };

        snapshot.allPlayerHands = new List<List<int>>();
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            var hand = new List<int>();
            foreach (var card in players[i].Hand)
            {
                hand.Add(card.Id);
            }
            snapshot.allPlayerHands.Add(hand);
        }

        if (currentTrick != null)
        {
            snapshot.currentTrickCards = new List<int>();
            snapshot.currentTrickPlayers = new List<int>();
            var trickCards = currentTrick.GetAllPlayedCards();
            for (int i = 0; i < trickCards.Count; i++)
            {
                snapshot.currentTrickCards.Add(trickCards[i].card.Id);
                snapshot.currentTrickPlayers.Add(trickCards[i].playerIndex);
            }
        }

        snapshot.playedCardIds = new List<int>();
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            foreach (var card in players[i].PlayedCards)
            {
                snapshot.playedCardIds.Add(card.Id);
            }
        }

        return snapshot;
    }

    public void Net_ReceiveGameState(GameStateSnapshot snapshot, int reconnectPlayerIndex)
    {
        if (reconnectPlayerIndex != MyPlayerIndex) return;

        Debug.Log($"[RECONNECT] Syncing game state for player {reconnectPlayerIndex}");

        currentPhase = snapshot.currentPhase;
        trumpSuit = snapshot.trumpSuit;
        hakemIndex = snapshot.hakemIndex;
        currentTurnIndex = snapshot.currentTurnIndex;
        trickNumber = snapshot.trickNumber;
        team0Tricks = snapshot.team0Tricks;
        team1Tricks = snapshot.team1Tricks;
        team0MatchScore = snapshot.team0MatchScore;
        team1MatchScore = snapshot.team1MatchScore;
        lastRoundWinnerTeam = snapshot.lastRoundWinnerTeam;
        validCutsInCurrentTrick = snapshot.validCutsInCurrentTrick;
        roundSeed = snapshot.roundSeed;

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            players[i].ClearHand();
            foreach (int cardId in snapshot.allPlayerHands[i])
            {
                players[i].AddCard(Card.FromId(cardId));
            }
        }

        if (snapshot.currentTrickCards != null && snapshot.currentTrickCards.Count > 0)
        {
            currentTrick = new TrickManager(trumpSuit);
            for (int i = 0; i < snapshot.currentTrickCards.Count; i++)
            {
                var card = Card.FromId(snapshot.currentTrickCards[i]);
                players[snapshot.currentTrickPlayers[i]].RemoveCard(card);
                currentTrick.AddCard(snapshot.currentTrickPlayers[i], card);
            }
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            players[i].ClearPlayedCards();
        }

        OnPhaseChanged?.Invoke(currentPhase);

        if (currentPhase == GamePhase.ChoosingTrump && MyPlayerIndex == hakemIndex)
        {
            OnHakemMustChooseTrump?.Invoke(hakemIndex, new List<Card>(players[hakemIndex].Hand));
            TurnTimerManager.I.StartTimer(TimerType.ChoosingTrump, TurnTimerConfig.I.chooseTrumpDuration, this);
        }
        else if (currentPhase == GamePhase.Playing)
        {
            OnDealAllDone?.Invoke();
            OnCardsDealt?.Invoke();
            OnTurnChanged?.Invoke(currentTurnIndex);

            if (MyPlayerIndex == currentTurnIndex)
            {
                TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
            }
        }
    }

    public override void OnEnterMember(SessionMember sp)
    {
        base.OnEnterMember(sp);

        int pIdx = GetPlayerIndexBySessionId(sp.PlayerId);

        if (pIdx != -1 && sp.Type != MemberType.Bot)
        {
            if (hasGivenUp != null && !hasGivenUp[pIdx])
            {
                if (isBot != null) isBot[pIdx] = false;
                Debug.Log($"<color=green>[Network] Player {pIdx} reconnected! Sending game state...</color>");

                if (players != null && currentPhase != GamePhase.WaitingForPlayers)
                {
                    var snapshot = CreateStateSnapshot(pIdx);
                    NetCall("Net_ReceiveGameState", snapshot, pIdx);
                }
            }
            else if (hasGivenUp != null && hasGivenUp[pIdx])
            {
                Debug.Log($"<color=yellow>[Network] Player {pIdx} reconnected, but had already given up. Bot continues.</color>");
            }
        }

        InitBots();
        Debug.Log($"<color=cyan>[Join] Member joined, re-initializing bots. Members.Count={Members.Count}</color>");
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

        if (isWinner)
        {
            HokmAudioManager.Instance?.PlayWin();
        }
        else
        {
            HokmAudioManager.Instance?.PlayLose();
        }

        if (MatchmakingManager.CurrentMode != null)
        {
            RequestMatchReward(MatchmakingManager.CurrentMode, isWinner, myPoints);
        }

        OnMatchOver?.Invoke(winnerTeam);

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

    private void RequestMatchReward(GameModeConfig modeConfig, bool isWinner, int myPoints)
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

        OnTurnChanged?.Invoke(currentTurnIndex);

        TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);

        TryBotAction();
    }
}