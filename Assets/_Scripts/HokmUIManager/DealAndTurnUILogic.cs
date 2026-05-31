using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public class DealAndTurnUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;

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

        // 🟢 خطوط مربوط به OnLocalCardPlayed از اینجا حذف شدند
    }

    private void HandleDealClearAll()
    {
        if (ui.dealAnimator != null)
        {
            ui.dealAnimator.Initialize(session.MyPlayerIndex);
            // 🟢 خطوط مربوط به OnLocalCardPlayed از اینجا حذف شدند
            ui.dealAnimator.ClearAll();
        }
    }

    private void HandleCatchupCompleted()
    {
        UpdateScore();
        ReorderInstantly();
    }

    private void HandleDealBatch(int playerIndex, List<Card> cards, bool faceUp)
    {
        if (ui.dealAnimator != null)
        {
            ui.dealAnimator.Initialize(session.MyPlayerIndex);
            ui.StartCoroutine(ui.dealAnimator.DealCardsToPlayer(playerIndex, cards, faceUp, session.IsCatchingUp));
        }
    }

    private void HandleDealAllDone()
    {
        // 🟢 خطوط مربوط به OnLocalCardPlayed از اینجا حذف شدند
        UpdateScore();

        if (session.IsCatchingUp)
            ReorderInstantly();
        else
            ui.StartCoroutine(ReorderAfterDelay());
    }

    private void ReorderInstantly()
    {
        if (ui.dealAnimator != null && session.Players != null)
        {
            for (int i = 0; i < 4; i++)
                ui.dealAnimator.ReorderHand(i, new List<Card>(session.Players[i].Hand), session.IsCatchingUp);
        }
    }

    private IEnumerator ReorderAfterDelay()
    {
        yield return new WaitForSeconds(0.6f);
        if (session.IsCatchingUp) yield break;
        ReorderInstantly();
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

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        bool isLocal = (playerIndex == session.MyPlayerIndex);
        if (ui.dealAnimator != null)
        {
            if (!isLocal)
                ui.dealAnimator.PlayRemoteCard(playerIndex, card, true, cutLevel, session.IsCatchingUp);
            else
            {
                ui.dealAnimator.ForcePlayLocalCardVisual(card, session.IsCatchingUp);
                ui.dealAnimator.ApplyLocalCutImpact(card, cutLevel, session.IsCatchingUp);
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
        int targetTricks = (winnerTeam == myTeam) ? t0 : t1;

        GameObject targetTrickDot = null;

        int dotIndex = Mathf.Clamp(targetTricks - 1, 0, 6);
        if (winnerTeam == myTeam && targetTricks > 0 && ui.myTeamTrickDots != null)
            targetTrickDot = ui.myTeamTrickDots[dotIndex];
        else if (winnerTeam != myTeam && targetTricks > 0 && ui.opponentTeamTrickDots != null)
            targetTrickDot = ui.opponentTeamTrickDots[dotIndex];

        if (ui.dealAnimator != null && targetTrickDot != null)
        {
            targetTrickDot.SetActive(true);
            CanvasGroup cg = targetTrickDot.GetComponent<CanvasGroup>() ?? targetTrickDot.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            if (targetTrickDot.transform.parent != null)
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(targetTrickDot.transform.parent.GetComponent<RectTransform>());

            ui.dealAnimator.CollectCardsToPoint(targetTrickDot.transform.position, () =>
            {
                AnimateTrickDot(targetTrickDot);
                UpdateTrickDotsState();
            }, 0.5f, session.IsCatchingUp);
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

        for (int i = 0; i < 7; i++)
        {
            if (ui.myTeamTrickDots != null && i < ui.myTeamTrickDots.Length && ui.myTeamTrickDots[i] != null)
            {
                var dot = ui.myTeamTrickDots[i];
                dot.SetActive(i < myTeamTricks);
                if (i < myTeamTricks)
                {
                    dot.transform.localScale = Vector3.one;
                    CanvasGroup cg = dot.GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                }
            }

            if (ui.opponentTeamTrickDots != null && i < ui.opponentTeamTrickDots.Length && ui.opponentTeamTrickDots[i] != null)
            {
                var dot = ui.opponentTeamTrickDots[i];
                dot.SetActive(i < opponentTeamTricks);
                if (i < opponentTeamTricks)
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

        LeanTween.alphaCanvas(cg, 1f, 0.35f).setEase(LeanTweenType.easeOutBack);
        LeanTween.scale(dotObject, Vector3.one, 0.35f).setEase(LeanTweenType.easeOutBack).setOvershoot(1.5f);
    }

    private void ShowYourTurnMessage()
    {
        if (ui.yourTurnCanvasGroup == null) return;
        LeanTween.cancel(ui.yourTurnCanvasGroup.gameObject);
        ui.yourTurnCanvasGroup.gameObject.SetActive(true);
        ui.yourTurnCanvasGroup.alpha = 0f;
        RectTransform rect = ui.yourTurnCanvasGroup.GetComponent<RectTransform>();
        rect.localScale = Vector3.one * 0.9f;

        LeanTween.alphaCanvas(ui.yourTurnCanvasGroup, 1f, 0.4f).setEase(LeanTweenType.easeOutQuint);
        LeanTween.scale(rect, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutQuint);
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
            LeanTween.alphaCanvas(ui.yourTurnCanvasGroup, 0f, 0.15f).setEase(LeanTweenType.easeOutQuint)
                .setOnComplete(() => ui.yourTurnCanvasGroup.gameObject.SetActive(false));
        }
    }
}