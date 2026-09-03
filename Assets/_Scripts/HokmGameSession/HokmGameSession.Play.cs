using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public partial class HokmGameSession
{
    private int validCutsInCurrentTrick = 0;
    private bool isActionPending = false;

    public void RequestChooseTrump(int suitIndex)
    {
        localMissedTurnsCount = 0;
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;
        NetCall("Net_ChooseTrump", suitIndex);
    }

    public void RequestPlayCard(int cardId)
    {
        localMissedTurnsCount = 0;
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.Playing) return;
        if (MyPlayerIndex != currentTurnIndex) return;
        if (currentTrick == null) return;
        if (isActionPending) return;

        var card = Card.FromId(cardId);
        if (card == null || !players[MyPlayerIndex].HasCard(card)) return;

        var playable = players[MyPlayerIndex].GetPlayableCards(currentTrick.LeadSuit);
        if (!playable.Contains(card)) return;

        isActionPending = true;

        // محاسبه اینکه آیا برش است یا نه
        bool isOverCutLocal = false;
        if (currentTrick.LeadSuit.HasValue && currentTrick.LeadSuit.Value != trumpSuit)
        {
            if (card.Suit == trumpSuit)
            {
                Card currentWinningCard = currentTrick.GetCurrentWinningCard();
                if (currentWinningCard != null && currentWinningCard.Suit != trumpSuit)
                    isOverCutLocal = true;
                else if (currentWinningCard != null && currentWinningCard.Suit == trumpSuit && card.Rank > currentWinningCard.Rank)
                    isOverCutLocal = true;
            }
        }

        // Presentation prediction must never prevent the authoritative packet from being sent.
        int localCutLevel = 0;
        if (isOverCutLocal)
        {
            localCutLevel = validCutsInCurrentTrick + 1;
        }

        RunPresentationSafely(() =>
        {
            if (isOverCutLocal)
            {
                HokmAudioManager.Instance?.PlayCardCut(localCutLevel);
                FindObjectOfType<HokmUIManager>()?.PlayCutEffectForPlayer(MyPlayerIndex);
            }
            else
            {
                HokmAudioManager.Instance?.PlayCardPlay();
            }

            FindObjectOfType<CardDealAnimator>()?.PlayRemoteCard(
                MyPlayerIndex,
                card,
                false,
                localCutLevel,
                false);
        }, "LocalCardPrediction");

        // ارسال پکِت به سرور تترا
        NetCall("Net_PlayCard", MyPlayerIndex, cardId);
    }

    public void Net_ChooseTrump(int suitIndex)
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;

        TurnTimerManager.I.Stop();
        trumpSuit = (Suit)suitIndex;
        RunPresentationSafely(() =>
        {
            if (!IsCatchingUp) HokmAudioManager.Instance?.PlayTrumpSelected();
        }, "TrumpSelectedAudio");
        InvokeGameEventSafely(OnTrumpChosen, nameof(OnTrumpChosen), trumpSuit);
        IECall(IE_DealAndStartPlay());
        TryBotAction();
    }

    public void Net_PlayCard(int playerIndex, int cardId)
    {
        if (currentTrick == null || currentTrick.IsComplete) return;

        if (currentPhase != GamePhase.Playing) return;
        if (playerIndex != currentTurnIndex) return;

        if (playerIndex == MyPlayerIndex)
        {
            isActionPending = false;
        }

        var card = Card.FromId(cardId);
        var player = players[playerIndex];
        if (!player.HasCard(card))
        {
            if (playerIndex == MyPlayerIndex) isActionPending = false;
            return;
        }

        bool isOverCut = false;

        if (currentTrick.LeadSuit.HasValue && currentTrick.LeadSuit.Value != trumpSuit)
        {
            if (card.Suit == trumpSuit)
            {
                Card currentWinningCard = currentTrick.GetCurrentWinningCard();

                if (currentWinningCard.Suit != trumpSuit)
                {
                    isOverCut = true;
                }
                else if (currentWinningCard.Suit == trumpSuit && card.Rank > currentWinningCard.Rank)
                {
                    isOverCut = true;
                }
            }
        }

        int currentCutLevel = 0;
        if (isOverCut)
        {
            validCutsInCurrentTrick++;
            currentCutLevel = validCutsInCurrentTrick;
        }

        player.PlayCard(card);
        currentTrick.AddCard(playerIndex, card);
        playedCardsThisRound.Add(card);

        bool trickCompleted = currentTrick.IsComplete;
        int winner = -1;

        // Commit every gameplay field before notifying presentation code.
        if (trickCompleted)
        {
            TurnTimerManager.I.Stop();
            winner = currentTrick.DetermineWinner();
            int winnerTeam = players[winner].TeamIndex;

            if (winnerTeam == 0) team0Tricks++; else team1Tricks++;
            trickNumber++;

            currentTurnIndex = -1;

            currentTrick = new TrickManager(trumpSuit);
            validCutsInCurrentTrick = 0;
        }
        else
        {
            int nextPlayerIndex = (currentTurnIndex + 1) % PLAYER_COUNT;
            CommitNextTurnState(nextPlayerIndex);
        }

        RunPresentationSafely(() =>
        {
            if (IsCatchingUp || playerIndex == MyPlayerIndex) return;

            if (isOverCut)
            {
                HokmAudioManager.Instance?.PlayCardCut(currentCutLevel);
                FindObjectOfType<HokmUIManager>()?.PlayCutEffectForPlayer(playerIndex);
            }
            else
            {
                HokmAudioManager.Instance?.PlayCardPlay();
            }
        }, "RemoteCardAudioAndCutEffect");

        InvokeGameEventSafely(
            OnCardPlayed,
            nameof(OnCardPlayed),
            playerIndex,
            card,
            currentCutLevel);

        if (trickCompleted)
        {
            InvokeGameEventSafely(OnTurnChanged, nameof(OnTurnChanged), -1);
            IECall(IE_CompleteTrickTransition(winner));
        }
        else
        {
            NotifyAndRunCommittedTurn();
        }
    }

    private IEnumerator IE_CompleteTrickTransition(int winner)
    {
        InvokeGameEventSafely(
            OnTrickWon,
            nameof(OnTrickWon),
            winner,
            team0Tricks,
            team1Tricks);

        // HOKM-009: IEWait advances with GameSessionBase.DeltaTime. Keeping the
        // same simulated delay on every client makes the next-turn transition
        // deterministic; catch-up merely processes those ticks faster visually.
        yield return IEWait(1.5f);

        if (team0Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(0)); yield break; }
        if (team1Tricks >= TRICKS_TO_WIN) { IECall(IE_EndRound(1)); yield break; }

        SetNextTurn(winner);
    }

    public void RequestReDeal()
    {
        if (IsCatchingUp) return;
        if (currentPhase != GamePhase.ChoosingTrump) return;
        if (MyPlayerIndex != hakemIndex) return;

        // 🟢 ۱. محدودیت ۳ بار در کلاینت
        if (redealCountInCurrentHand >= 3)
        {
            Debug.LogWarning("[REDEAL] You have reached the maximum of 3 redeals.");
            // به UI اخطار بده که دکمه رو غیرفعال کنه
            return;
        }

        // 🟢 ۲. دریافت نام میز فعلی
        string currentModeName = "Table_1"; // دیفالت
        if (MatchmakingManager.CurrentMode != null)
        {
            currentModeName = MatchmakingManager.CurrentMode.modeName;
        }
        else
        {
            // برای اطمینان، اگر احیاناً در Editor تست می‌کردی و نال بود از PlayerPrefs بخون
            currentModeName = PlayerPrefs.GetString("ActiveTableModeName", "Table_1");
        }

        // 🟢 ۳. درخواست تراکنش به سرور
        MatchEconomyManager.BuyReDeal(currentModeName, redealCountInCurrentHand,
            onSuccess: () =>
            {
                Debug.Log($"<color=green>[ECONOMY]</color> Paid for ReDeal on {currentModeName}!");
                // پیام شبکه رو برای همه کلاینت‌ها (و خودش) بفرست تا کارت‌ها جمع و دوباره پخش بشن
                NetCall("Net_ReDeal");
            },
            onError: (errorMsg) =>
            {
                Debug.LogError($"[REDEAL ERROR] {errorMsg}");
                // اینجا ارور رو در UI به کاربر نشون بده (مثلا کمبود سکه)
            });
    }

    // ══ Net Receivers ══
    public void Net_ReDeal()
    {
        if (currentPhase != GamePhase.ChoosingTrump) return;

        TurnTimerManager.I.Stop();

        redealCountInCurrentHand++;

        roundSeed = GenerateDeterministicSeed();

        Debug.Log($"<color=cyan>[REDEAL] Hakem Redealed! Count: {redealCountInCurrentHand}, New Seed: {roundSeed}</color>");

        if (!IsCatchingUp)
        {
            // HokmAudioManager.Instance?.PlayRedealSound();
        }

        IECall(IE_StartRound());
    }
}
