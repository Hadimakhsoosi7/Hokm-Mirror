using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // 👈 اضافه شد برای مدیریت تغییر صحنه
using Hokm;
using Tetra;
using Tetra.Data;

public partial class HokmGameSession
{
    private int currentHandInRound = 0;

    public override void NetStart()
    {
        // 👈 فقط یک‌بار در ابتدای بازی بات‌ها را تنظیم می‌کنیم
        InitBots();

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

        OnTurnChanged += (nextPlayerIndex) => {
            bool isMyTurn = (MyPlayerIndex == nextPlayerIndex);
            var playableCards = GetPlayableCardsForPlayer(MyPlayerIndex);

            var animator = FindObjectOfType<CardDealAnimator>();
            if (animator != null)
            {
                animator.UpdatePlayableState(MyPlayerIndex, playableCards, isMyTurn);
            }
        };

        IECall(IE_WaitAndStartMatch());
    }

    private IEnumerator IE_WaitAndStartMatch()
    {
        Debug.Log("[MatchSeed] Waiting for server to sync the match seed...");

        float timeout = 15f; // حداکثر ۱۵ ثانیه به کلاینت فرصت می‌دهیم

        // منتظر می‌مانیم تا دیتا بیاید یا زمان تمام شود
        while (ClientFlexData["MatchSeed"].asInt == 0 && timeout > 0)
        {
            yield return IEWait(0.1f);
            timeout -= 0.1f;
        }

        // بررسی می‌کنیم که آیا زمان تمام شده و دیتا هنوز نیامده است؟
        if (ClientFlexData["MatchSeed"].asInt == 0)
        {
            Debug.LogError("[MatchSeed] CRITICAL: Failed to receive seed from server. Connection too slow or lost.");

            // توقف اجرای بازی و بازگشت به منوی اصلی
            LeaveGameAndReturnToMenu();

            yield break; // کوروتین را همینجا متوقف می‌کنیم
        }

        // اگر به اینجا رسیدیم، یعنی دیتا با موفقیت و قبل از ۱۵ ثانیه دریافت شده است
        int realSeed = ClientFlexData["MatchSeed"].asInt;
        Debug.Log($"[MatchSeed] Success! Received seed from server: {realSeed}");

        // اعمال Seed یکپارچه سرور روی کلاینت
        SetRandomState(realSeed);

        roundSeed = RandomRange(0, 999999);
        hakemIndex = RandomRange(0, PLAYER_COUNT) % PLAYER_COUNT;

        IECall(IE_StartRound());
    }

    // ─── تابع جدید برای خروج از بازی و بازگشت به لابی ────────────
    public void LeaveGameAndReturnToMenu()
    {
        Debug.Log("<color=red>[GameSession] Leaving game and returning to menu...</color>");

        // ۱. اعلام تسلیم به سرور (تا بات جایگزین ما شود)
        Giveup();

        // ۲. متوقف کردن تایمرها
        TurnTimerManager.I.Stop();

        // ۳. بازگشت به منوی اصلی (نام صحنه را اگر فرق دارد، تغییر دهید)
        SceneManager.LoadScene("Menu");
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

    // ─── مدیریت ورود، خروج و قطع اتصال بازیکنان ─────────────────────────────

    public override void OnEnterMember(SessionMember sp)
    {
        base.OnEnterMember(sp);

        // اگر بازیکنی که اینترنتش قطع شده بود دوباره برگشت (Reconnect)
        int playerIndex = Members.FindIndex(m => m.PlayerId == sp.PlayerId);
        if (playerIndex >= 0 && playerIndex < PLAYER_COUNT && isBot != null)
        {
            Debug.Log($"<color=cyan>[Reconnect] Player {playerIndex} came back. Removing bot.</color>");
            isBot[playerIndex] = false; // خارج کردن از حالت بات
        }
    }

    public override void OnExitMember(SessionMember sp)
    {
        base.OnExitMember(sp);
        HandlePlayerLeft(sp);
    }

    public override void OnGiveUpMember(SessionMember sp)
    {
        base.OnGiveUpMember(sp);
        HandlePlayerLeft(sp);
    }

    private void HandlePlayerLeft(SessionMember sp)
    {
        int playerIndex = Members.FindIndex(m => m.PlayerId == sp.PlayerId);
        if (playerIndex >= 0 && playerIndex < PLAYER_COUNT && isBot != null)
        {
            Debug.Log($"<color=red>[Disconnect/Giveup] Player {playerIndex} left. Bot taking over.</color>");

            // ۱. تبدیل صندلی به بات
            isBot[playerIndex] = true;
            if (botDifficulties != null)
            {
                botDifficulties[playerIndex] = defaultBotDifficulty; // سطح سختی بات جایگزین
            }

            // ۲. متوقف کردن تایمر (چون دیگه نیازی نیست منتظر بازیکن واقعی بمونیم)
            if (currentTurnIndex == playerIndex || (currentPhase == GamePhase.ChoosingTrump && hakemIndex == playerIndex))
            {
                TurnTimerManager.I.Stop();
            }

            // ۳. اگر نوبت همین بازیکنی بوده که رفته، بلافاصله به بات می‌گیم حرکتش رو انجام بده
            TryBotAction();
        }
    }

    // ───────────────────────────────────────────────────────────────────────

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