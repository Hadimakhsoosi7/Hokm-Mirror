using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    public override void NetStart()
    {
        players = new Player[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            string name = i < Members.Count ? Members[i].Nickname : $"Player {i}";
            players[i] = new Player(i, name);
        }

        InitBots();

        team0MatchScore = 0;
        team1MatchScore = 0;
        TurnTimerManager.I.Initialize(this);

        roundSeed = RandomRange(0, 999999);
        hakemIndex = RandomRange(0, PLAYER_COUNT) % PLAYER_COUNT;
        IECall(IE_StartRound());
    }

    private IEnumerator IE_StartRound()
    {
        team0Tricks = team1Tricks = trickNumber = 0;
        for (int i = 0; i < PLAYER_COUNT; i++) players[i].ClearHand();

        deck = new Deck(roundSeed);
        SetPhase(GamePhase.DealingFirstFive);
        yield return IEWait(0.5f);

        // حکم ۵ کارت اول رو میگیره
        var firstFive = deck.Deal(5);
        players[hakemIndex].AddCards(firstFive);
        players[hakemIndex].SortHand();

        SetPhase(GamePhase.ChoosingTrump);
        OnHakemMustChooseTrump?.Invoke(hakemIndex, new List<Card>(firstFive));

        if (IsBot(hakemIndex))
            TryBotAction();
        else
            TurnTimerManager.I.StartTimer(TimerType.ChoosingTrump, TurnTimerConfig.I.chooseTrumpDuration, this);
    }

    private IEnumerator IE_DealAndStartPlay()
    {
        SetPhase(GamePhase.DealingRemaining);
        yield return IEWait(0.3f);

        DealRemainingCards();

        for (int i = 0; i < PLAYER_COUNT; i++)
            players[i].SortHand();

        OnCardsDealt?.Invoke();
        SetPhase(GamePhase.Playing);

        currentTurnIndex = hakemIndex;
        currentTrick = new TrickManager(trumpSuit);
        OnTurnChanged?.Invoke(currentTurnIndex);

        if (IsBot(currentTurnIndex))
            TryBotAction();
        else
            TurnTimerManager.I.StartTimer(TimerType.PlayingCard, TurnTimerConfig.I.playCardDuration, this);
    }

    
    private void DealRemainingCards()
    {
        for (int i = 1; i < PLAYER_COUNT; i++)
            players[(hakemIndex + i) % PLAYER_COUNT].AddCards(deck.Deal(5));

        for (int round = 0; round < 2; round++)
            for (int i = 0; i < PLAYER_COUNT; i++)
                players[(hakemIndex + i) % PLAYER_COUNT].AddCards(deck.Deal(4));
    }

    private IEnumerator IE_EndRound(int winningTeam)
    {
        TurnTimerManager.I.Stop();

        int loserTricks = (winningTeam == 0) ? team1Tricks : team0Tricks;
        int points = (loserTricks == 0) ? HokmMatchConfig.I.KoutBonusPoints : 1;

        if (winningTeam == 0) team0MatchScore += points;
        else team1MatchScore += points;
        lastRoundWinnerTeam = winningTeam;

        SetPhase(GamePhase.RoundOver);
        OnRoundOver?.Invoke(winningTeam);
        OnRoundScored?.Invoke(winningTeam, points, winningTeam == 0 ? team0MatchScore : team1MatchScore);

        yield return IEWait(HokmMatchConfig.I.RoundEndDelay);

        int target = HokmMatchConfig.I.TargetScore;
        if (team0MatchScore >= target) { EndMatch(0); yield break; }
        if (team1MatchScore >= target) { EndMatch(1); yield break; }

        if (lastRoundWinnerTeam != players[hakemIndex].TeamIndex)
            hakemIndex = (hakemIndex + 1) % PLAYER_COUNT;

        roundSeed = RandomRange(0, 999999);
        IECall(IE_StartRound());
    }

    private void EndMatch(int winnerTeam)
    {
        SetPhase(GamePhase.MatchOver);
        OnMatchOver?.Invoke(winnerTeam);
        FinishGame();
    }
}
