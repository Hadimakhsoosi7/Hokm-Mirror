using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;
using Tetra;

public partial class HokmGameSession
{
    private int currentHandInRound = 0;

    public override void NetStart()
    {
        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = i < Members.Count ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        team0MatchScore = 0;
        team1MatchScore = 0;
        currentHandInRound = 0;

        TurnTimerManager.I.Initialize(this);
        // to do
        roundSeed = RandomRange(0, 999999);
        hakemIndex = RandomRange(0, PLAYER_COUNT) % PLAYER_COUNT;
        IECall(IE_StartRound());
    }

    private IEnumerator IE_StartRound()
    {
        team0Tricks = team1Tricks = trickNumber = 0;
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        deck = new Deck(roundSeed);

        Debug.Log($"[DEAL-DEBUG] MyPlayerIndex={MyPlayerIndex}, hakemIndex={hakemIndex}, roundSeed={roundSeed}, hand={currentHandInRound + 1}/{HokmMatchConfig.I.HandsPerRound}");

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

        HokmAudioManager.Instance?.PlayCardDeal();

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

                HokmAudioManager.Instance?.PlayCardDeal();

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

        currentTurnIndex = hakemIndex;
        currentTrick = new TrickManager(trumpSuit);
        OnTurnChanged?.Invoke(currentTurnIndex);
        TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
        TryBotAction();
    }


    private IEnumerator IE_EndRound(int winningTeam)
    {
        TurnTimerManager.I.Stop();

        int loserTricks = (winningTeam == 0) ? team1Tricks : team0Tricks;
        int points = (loserTricks == 0) ? HokmMatchConfig.I.KoutBonusPoints : 1;

        if (winningTeam == 0) team0MatchScore += points;
        else team1MatchScore += points;
        lastRoundWinnerTeam = winningTeam;

        currentHandInRound++;
        Debug.Log($"[ROUND] Hand {currentHandInRound}/{HokmMatchConfig.I.HandsPerRound} done. " +
                  $"Score: T0={team0MatchScore} T1={team1MatchScore}");

        SetPhase(GamePhase.RoundOver);
        HokmAudioManager.Instance?.PlayRoundEnd();
        OnRoundOver?.Invoke(winningTeam);
        OnRoundScored?.Invoke(winningTeam, points, winningTeam == 0 ? team0MatchScore : team1MatchScore);

        yield return IEWait(HokmMatchConfig.I.RoundEndDelay);

        Debug.Log($"[CHECK] currentHandInRound={currentHandInRound}, HandsPerRound={HokmMatchConfig.I.HandsPerRound}, condition={currentHandInRound >= HokmMatchConfig.I.HandsPerRound}");

        if (currentHandInRound >= HokmMatchConfig.I.HandsPerRound)
        {
            int winner;
            if (team0MatchScore > team1MatchScore)
                winner = 0;
            else if (team1MatchScore > team0MatchScore)
                winner = 1;
            else
                winner = lastRoundWinnerTeam; 

            EndMatch(winner);
            yield break;
        }

        if (lastRoundWinnerTeam != players[hakemIndex].TeamIndex)
            hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;

        roundSeed = RandomRange(0, 999999);
        IECall(IE_StartRound());
    }

    public override void OnEnterMember(SessionMember sp)
    {
        base.OnEnterMember(sp);
        InitBots();
        Debug.Log($"<color=cyan>[Join] Member joined, re-initializing bots. Members.Count={Members.Count}</color>");
    }

    private void EndMatch(int winnerTeam)
    {
        Debug.Log($"[MATCH] 🏆 Team {winnerTeam} wins! Final: T0={team0MatchScore} T1={team1MatchScore}");
        SetPhase(GamePhase.MatchOver);

        int myTeam = players[MyPlayerIndex].TeamIndex;

        if (myTeam == winnerTeam)
        {
            //LeaderboardManager.Instance?.AddTrophy(10, "Match Win");
            HokmAudioManager.Instance?.PlayWin();
        }
        else
        {
            //LeaderboardManager.Instance?.RemoveTrophy(5, "Match Loss");
            HokmAudioManager.Instance?.PlayLose();
        }

        OnMatchOver?.Invoke(winnerTeam);
        FinishGame();
    }

}
