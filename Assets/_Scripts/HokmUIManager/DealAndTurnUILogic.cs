using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public class DealAndTurnUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;

    // Tricks beyond this count share the space of these slots by overlapping.
    private const int TrickDotSlots = 7;
    // Tricks start gathering after TrickCollectDelay and leave for the dot TrickDotShiftWindow later,
    // so the last dot slot is free before the cards arrive.
    private const float TrickCollectDelay = 0.5f;
    private const float TrickDotShiftWindow = 0.4f;
    private const float TrickDotShiftDuration = 0.2f;
    private const float TrickDotShiftMaxStagger = 0.05f;
    private readonly Dictionary<GameObject[], Vector2[]> trickDotSlotPositions = new Dictionary<GameObject[], Vector2[]>();

    public DealAndTurnUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        session.OnDealClearAll += HandleDealClearAll;
        session.OnDealBatch += HandleDealBatch;
        session.OnDealAllDone += HandleDealAllDone;
        session.OnTurnChanged += HandleTurnChanged;
        session.OnCardPlayed += HandleCardPlayed;
        session.OnTrickWon += HandleTrickWon;
        session.OnRoundScored += HandleRoundScored;
        session.OnCardsDealt += HandleCardsDealt;
        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnCatchupCompletedEvent += HandleCatchupCompleted;
        session.OnPlayableCardsUpdated += HandlePlayableCardsUpdated;
        session.OnLocalCardPredictionRollback += HandleLocalCardPredictionRollback;

        CaptureTrickDotSlots(ui.myTeamTrickDots);
        CaptureTrickDotSlots(ui.opponentTeamTrickDots);

        if (ui.dealAnimator != null) ui.dealAnimator.OnCutImpact += ui.PlayCutEffectForPlayer;

        if (ui.dealAnimator != null && session.MyPlayerIndex >= 0)
            ui.dealAnimator.Initialize(session.MyPlayerIndex);
    }

    public void Dispose()
    {
        session.OnDealClearAll -= HandleDealClearAll;
        session.OnDealBatch -= HandleDealBatch;
        session.OnDealAllDone -= HandleDealAllDone;
        session.OnTurnChanged -= HandleTurnChanged;
        session.OnCardPlayed -= HandleCardPlayed;
        session.OnTrickWon -= HandleTrickWon;
        session.OnRoundScored -= HandleRoundScored;
        session.OnCardsDealt -= HandleCardsDealt;
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnCatchupCompletedEvent -= HandleCatchupCompleted;
        session.OnPlayableCardsUpdated -= HandlePlayableCardsUpdated;
        session.OnLocalCardPredictionRollback -= HandleLocalCardPredictionRollback;

        if (ui.dealAnimator != null) ui.dealAnimator.OnCutImpact -= ui.PlayCutEffectForPlayer;
    }

    private void HandleDealClearAll()
    {
        if (ui.dealAnimator != null)
        {
            ui.dealAnimator.Initialize(session.MyPlayerIndex);
            ui.dealAnimator.ClearAll();
        }
        UpdateDotsArray(ui.myTeamTrickDots, 0);
        UpdateDotsArray(ui.opponentTeamTrickDots, 0);
    }

    private void HandleCatchupCompleted()
    {
        UpdateScore();
        ReorderInstantly();

        if (session.CurrentPhase == GamePhase.Playing)
        {
            var playable = session.GetPlayableCardsForPlayer(session.MyPlayerIndex);
            bool isMyTurn = session.CurrentTurnIndex == session.MyPlayerIndex;
            HandlePlayableCardsUpdated(session.MyPlayerIndex, playable, isMyTurn);
        }
    }

    private void HandleDealBatch(int playerIndex, List<Card> cards, bool faceUp)
    {
        if (ui.dealAnimator != null)
        {
            ui.dealAnimator.Initialize(session.MyPlayerIndex);
            ui.StartCoroutine(ui.dealAnimator.DealCardsToPlayer(playerIndex, cards, faceUp, session.IsCatchingUp));

            if (session.IsCatchingUp)
            {
                ReorderInstantly();
            }
            else
            {
                LeanTween.delayedCall(ui.gameObject, 0.6f, () =>
                {
                    if (!session.IsCatchingUp) ReorderInstantly();
                });
            }
        }
    }

    private void HandleDealAllDone()
    {
        UpdateScore();

        if (session.IsCatchingUp)
        {
            ui.StartCoroutine(DelayReorderInstantly());
        }
        else
        {
            LeanTween.delayedCall(ui.gameObject, 0.6f, () =>
            {
                if (!session.IsCatchingUp) ReorderInstantly();
            });
        }
    }

    private IEnumerator DelayReorderInstantly()
    {
        yield return null;
        ReorderInstantly();
    }

    private void ReorderInstantly()
    {
        // Liars hands are not in session.Players; LiarsTableUI owns them.
        if (session.IsLiarsMode) return;

        if (ui.dealAnimator != null && session.Players != null)
        {
            for (int i = 0; i < 4; i++)
                ui.dealAnimator.ReorderHand(i, new List<Card>(session.Players[i].Hand), session.IsCatchingUp);
        }
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (ui.phaseText != null) ui.phaseText.text = $"Phase: {phase}";
    }

    private void HandleTurnChanged(int playerIndex)
    {
        int seat = ui.ToSeatIndex(playerIndex);

        if (!session.IsCatchingUp)
        {
            if (ui.turnTimerUI != null) ui.turnTimerUI.SetCurrentPlayer(seat);
            if (ui.trickInfoText != null)
            {
                string[] seatNames = { "South (You)", "East", "North", "West" };
                ui.trickInfoText.text = $"Trick {session.TrickNumber + 1}/13 | Turn: {seatNames[seat]}";
            }
        }

        if (playerIndex == session.MyPlayerIndex && !session.IsCatchingUp)
            ShowYourTurnMessage();
        else
            HideYourTurnMessage();
    }

    private void HandlePlayableCardsUpdated(int playerIndex, List<Card> playableCards, bool isMyTurn)
    {
        if (session.IsCatchingUp) return;
        if (ui.dealAnimator != null)
            ui.dealAnimator.UpdatePlayableState(playerIndex, playableCards, isMyTurn);
    }

    private void HandleLocalCardPredictionRollback(Card card)
    {
        if (card == null || ui.dealAnimator == null || session.Players == null) return;

        int localPlayerIndex = session.MyPlayerIndex;
        if (localPlayerIndex < 0 || localPlayerIndex >= session.Players.Length) return;

        // ReorderHand already knows how to recover a matching CardView from the
        // table and reattach CardInteraction. This keeps the optimistic animation
        // fast while making a failed prediction fully reversible.
        ui.dealAnimator.ReorderHand(
            localPlayerIndex,
            new List<Card>(session.Players[localPlayerIndex].Hand),
            session.IsCatchingUp);
    }

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        bool isLocal = (playerIndex == session.MyPlayerIndex);
        if (ui.dealAnimator != null)
        {
            if (!isLocal)
            {
                ui.dealAnimator.PlayRemoteCard(playerIndex, card, true, cutLevel, session.IsCatchingUp);
            }
            else
            {
                ui.dealAnimator.ForcePlayLocalCardVisual(card, session.IsCatchingUp);
            }
        }
    }

    private void HandleTrickWon(int winnerIndex, int t0, int t1)
    {
        if (session.IsCatchingUp)
        {
            UpdateScore();
            if (ui.dealAnimator != null) ui.dealAnimator.ClearTableCards(0f, true);
            return;
        }

        if (ui.scoreText != null)
            ui.scoreText.text = $"T0: {t0} | T1: {t1}  [Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";

        int myTeam = session.MyPlayerIndex % 2;
        int winnerTeam = winnerIndex % 2;
        int targetTricks = (winnerTeam == 0) ? t0 : t1;

        GameObject targetTrickDot = null;
        GameObject[] winnerDots = winnerTeam == myTeam ? ui.myTeamTrickDots : ui.opponentTeamTrickDots;

        // A mode with more tricks than dots keeps using the last dot.
        if (winnerDots != null && winnerDots.Length > 0)
            targetTrickDot = winnerDots[Mathf.Clamp(targetTricks - 1, 0, winnerDots.Length - 1)];

        if (ui.dealAnimator != null)
        {
            Vector3 targetPos = Vector3.zero;
            if (targetTrickDot != null)
            {
                if (targetTrickDot.transform.parent != null)
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(targetTrickDot.transform.parent.GetComponent<RectTransform>());

                targetPos = targetTrickDot.transform.position;

                if (targetTricks > TrickDotSlots && trickDotSlotPositions.ContainsKey(winnerDots))
                    ShiftTrickDotsForOverflow(winnerDots, Mathf.Min(targetTricks, winnerDots.Length));
            }

            ui.dealAnimator.CollectCardsToPoint(targetPos, () =>
            {
                UpdateScore();
                if (targetTrickDot != null)
                {
                    AnimateTrickDot(targetTrickDot);
                }
            }, TrickCollectDelay, false);
        }
    }

    private void HandleRoundScored(int winTeam, int points, int totalScore)
    {
        UpdateScore();
        if (ui.myTeamHandScoreText != null && ui.opponentTeamHandScoreText != null)
        {
            int myTeam = session.MyPlayerIndex % 2;
            ui.myTeamHandScoreText.text = (myTeam == 0) ? session.Team0MatchScore.ToString() : session.Team1MatchScore.ToString();
            ui.opponentTeamHandScoreText.text = (myTeam == 0) ? session.Team1MatchScore.ToString() : session.Team0MatchScore.ToString();
        }
    }

    private void HandleCardsDealt() => UpdateScore();

    private void UpdateScore()
    {
        if (ui.scoreText != null)
            ui.scoreText.text = $"T0: {session.Team0Tricks} | T1: {session.Team1Tricks}  [Match: {session.Team0MatchScore}-{session.Team1MatchScore}]";
        UpdateTrickDotsState();
    }

    private void UpdateTrickDotsState()
    {
        int myTeam = session.MyPlayerIndex % 2;
        int myTeamTricks = (myTeam == 0) ? session.Team0Tricks : session.Team1Tricks;
        int opponentTeamTricks = (myTeam == 0) ? session.Team1Tricks : session.Team0Tricks;

        UpdateDotsArray(ui.myTeamTrickDots, myTeamTricks);
        UpdateDotsArray(ui.opponentTeamTrickDots, opponentTeamTricks);
    }

    private void UpdateDotsArray(GameObject[] dotsArray, int tricksWon)
    {
        if (dotsArray == null) return;

        for (int i = 0; i < dotsArray.Length; i++)
        {
            if (dotsArray[i] != null)
            {
                var dot = dotsArray[i];
                bool isActive = i < tricksWon;

                if (trickDotSlotPositions.ContainsKey(dotsArray))
                {
                    // A hidden dot waits where it will appear, which is also where won cards fly to.
                    LeanTween.cancel(dot);
                    int visibleCount = Mathf.Max(tricksWon, i + 1);
                    ((RectTransform)dot.transform).anchoredPosition = GetTrickDotAnchoredPosition(dotsArray, i, visibleCount);
                }

                dot.SetActive(isActive);

                if (isActive)
                {
                    dot.transform.localScale = Vector3.one;
                    CanvasGroup cg = dot.GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                }
            }
        }
    }

    private void AnimateTrickDot(GameObject dotObject)
    {
        dotObject.SetActive(true);
        CanvasGroup cg = dotObject.GetComponent<CanvasGroup>() ?? dotObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        dotObject.transform.localScale = Vector3.zero;

        LeanTween.alphaCanvas(cg, 1f, 0.35f).setEaseOutBack();
        LeanTween.scale(dotObject, Vector3.one, 0.35f).setEaseOutBack().setOvershoot(1.5f);
    }

    private void CaptureTrickDotSlots(GameObject[] dots)
    {
        if (dots == null || dots.Length <= TrickDotSlots) return;

        Vector2[] slots = new Vector2[TrickDotSlots];
        for (int i = 0; i < TrickDotSlots; i++)
        {
            if (dots[i] == null) return;
            slots[i] = ((RectTransform)dots[i].transform).anchoredPosition;
        }

        trickDotSlotPositions[dots] = slots;
    }

    /// <summary>
    /// Up to TrickDotSlots dots sit on their own slots. Beyond that, the first stays on
    /// the first slot, the last takes the last slot and the rest spread evenly between.
    /// </summary>
    private Vector2 GetTrickDotAnchoredPosition(GameObject[] dots, int index, int visibleCount)
    {
        RectTransform rect = (RectTransform)dots[index].transform;

        if (visibleCount <= TrickDotSlots)
            return GetTrickDotSlotInParent(dots, index) - GetAnchorReference(rect);

        Vector2 first = GetTrickDotSlotInParent(dots, 0);
        Vector2 last = GetTrickDotSlotInParent(dots, TrickDotSlots - 1);
        return Vector2.Lerp(first, last, index / (float)(visibleCount - 1)) - GetAnchorReference(rect);
    }

    private Vector2 GetTrickDotSlotInParent(GameObject[] dots, int slot)
    {
        return GetAnchorReference((RectTransform)dots[slot].transform) + trickDotSlotPositions[dots][slot];
    }

    // The parent-space point anchoredPosition is measured from.
    private static Vector2 GetAnchorReference(RectTransform rect)
    {
        Rect parentRect = ((RectTransform)rect.parent).rect;
        Vector2 anchor = rect.anchorMin + Vector2.Scale(rect.anchorMax - rect.anchorMin, rect.pivot);
        return parentRect.min + Vector2.Scale(parentRect.size, anchor);
    }

    // Slides the visible dots toward the first one, the newest first, to free the last slot.
    private void ShiftTrickDotsForOverflow(GameObject[] dots, int visibleCount)
    {
        int movingCount = visibleCount - 2; // The first dot stays and the new dot is still hidden.
        if (movingCount <= 0) return;

        float stagger = movingCount > 1
            ? Mathf.Min(TrickDotShiftMaxStagger, (TrickDotShiftWindow - TrickDotShiftDuration) / (movingCount - 1))
            : 0f;

        for (int step = 0; step < movingCount; step++)
        {
            int index = visibleCount - 2 - step;
            if (dots[index] == null) continue;

            RectTransform rect = (RectTransform)dots[index].transform;
            LeanTween.cancel(dots[index]);
            LeanTween.move(rect, GetTrickDotAnchoredPosition(dots, index, visibleCount), TrickDotShiftDuration)
                .setDelay(TrickCollectDelay + step * stagger)
                .setEaseInOutSine();
        }
    }

    private void ShowYourTurnMessage()
    {
        if (ui.yourTurnCanvasGroup == null) return;

        LeanTween.cancel(ui.yourTurnCanvasGroup.gameObject);
        ui.yourTurnCanvasGroup.gameObject.SetActive(true);
        ui.yourTurnCanvasGroup.alpha = 0f;

        RectTransform rect = ui.yourTurnCanvasGroup.GetComponent<RectTransform>();
        rect.localScale = Vector3.one * 0.9f;

        LeanTween.scale(rect, Vector3.one, 0.4f).setEaseOutQuint();

        LeanTween.alphaCanvas(ui.yourTurnCanvasGroup, 1f, 0.4f).setEaseOutQuint().setOnComplete(() =>
        {
            LeanTween.alphaCanvas(ui.yourTurnCanvasGroup, 0.2f, 0.5f).setLoopPingPong();
        });
    }

    private void HideYourTurnMessage()
    {
        if (ui.yourTurnCanvasGroup == null || !ui.yourTurnCanvasGroup.gameObject.activeSelf) return;

        LeanTween.cancel(ui.yourTurnCanvasGroup.gameObject);

        if (session.IsCatchingUp)
        {
            ui.yourTurnCanvasGroup.gameObject.SetActive(false);
        }
        else
        {
            LeanTween.alphaCanvas(ui.yourTurnCanvasGroup, 0f, 0.15f).setEaseOutQuint()
                .setOnComplete(() => ui.yourTurnCanvasGroup.gameObject.SetActive(false));
        }
    }
}
