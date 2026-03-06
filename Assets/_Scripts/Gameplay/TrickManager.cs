using CardGame.Core;
using CardGame.Visuals;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using UnityEngine;

public class TrickManager : MonoBehaviour
{
    public static TrickManager Instance;

    // ─────────────────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────────────────
    public Suit? leadSuit = null;
    public Suit? trumpSuit = null;   // null = هنوز انتخاب نشده

    public List<CardView> cardsOnTable = new List<CardView>();
    public int cardsPlayedThisTrick = 0;

    // ─────────────────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────────────────
    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ═════════════════════════════════════════════════════════
    //  Public API
    // ═════════════════════════════════════════════════════════

    /// <summary>
    /// توسط HokmGameSession.ReceiveTrumpSelection (آنلاین)
    /// و TrumpSelector.ApplyTrumpOffline (آفلاین) صدا زده میشه
    /// </summary>
    public void SetTrumpSuit(Suit suit)
    {
        trumpSuit = suit;
        Debug.Log($"[TrickManager] Trump suit set to: {suit}");
    }

    public void RegisterPlayedCard(CardView card)
    {
        if (cardsOnTable.Contains(card)) return;

        // ── Guard: حکم هنوز انتخاب نشده ──
        if (trumpSuit == null)
        {
            Debug.LogWarning("[TrickManager] RegisterPlayedCard called but trumpSuit is null!");
            return;
        }

        cardsOnTable.Add(card);
        cardsPlayedThisTrick++;

        if (cardsPlayedThisTrick == 1)
            leadSuit = card.Model.Data.suit;

        if (cardsPlayedThisTrick == 4)
            StartCoroutine(EvaluateTrickWinner());
    }

    // ═════════════════════════════════════════════════════════
    //  Trick Evaluation
    // ═════════════════════════════════════════════════════════

    private IEnumerator EvaluateTrickWinner()
    {
        yield return new WaitForSeconds(0.6f);

        CardView currentBest = cardsOnTable[0];

        for (int i = 1; i < cardsOnTable.Count; i++)
        {
            if (IsBetterCard(cardsOnTable[i], currentBest))
                currentBest = cardsOnTable[i];
        }

        int winnerIndex = currentBest.Model.OwnerIndex;
        Debug.Log($"[TrickManager] Trick winner: player {winnerIndex}");

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.AddTrickPoint(winnerIndex);

        yield return StartCoroutine(AnimateTrickCollection(winnerIndex));
        CleanTable(winnerIndex);
    }

    private bool IsBetterCard(CardView next, CardView currentBest)
    {
        Suit trump = trumpSuit!.Value;

        var n = next.Model.Data;
        var b = currentBest.Model.Data;

        // ── برنده با حکم ──
        if (n.suit == trump)
        {
            if (b.suit != trump) return true;
            return (int)n.rank > (int)b.rank;
        }

        if (b.suit == trump) return false;

        // ── هیچکدام حکم نیستن ──
        if (leadSuit.HasValue && n.suit == leadSuit.Value)
        {
            if (b.suit != leadSuit.Value) return true;
            return (int)n.rank > (int)b.rank;
        }

        return false;
    }

    // ═════════════════════════════════════════════════════════
    //  Animation & Cleanup
    // ═════════════════════════════════════════════════════════

    private IEnumerator AnimateTrickCollection(int winnerIndex)
    {
        if (TableManager.Instance == null ||
            winnerIndex < 0 ||
            winnerIndex >= TableManager.Instance.allPlayerHands.Length)
        {
            Debug.LogError($"[TrickManager] AnimateTrickCollection: invalid winnerIndex {winnerIndex}");
            yield break;
        }

        Vector3 targetPos = TableManager.Instance
                                        .allPlayerHands[winnerIndex]
                                        .transform.position;

        foreach (var card in cardsOnTable)
        {
            if (card == null) continue;

            if (CardAnimator.Instance != null)
            {
                CardAnimator.Instance.MoveToPoint(card.transform, targetPos, 0.5f);
                LeanTween.scale(card.gameObject, Vector3.zero, 0.5f)
                         .setEase(LeanTweenType.easeInBack);
            }
        }

        yield return new WaitForSeconds(0.6f);
    }

    // ─────────────────────────────────────────────────────────
    //  Clean Table (بعد از هر دست — با callback بازی)
    // ─────────────────────────────────────────────────────────
    public void CleanTable(int winnerIndex)
    {
        ClearTableVisuals();

        bool isOnline = TetraServer.HasGameSession;

        if (isOnline)
        {
            if (HokmGameSession.Instance != null)
                HokmGameSession.Instance.OnTrickFinished(winnerIndex);
            else
                Debug.LogWarning("[TrickManager] CleanTable: HokmGameSession not found!");
        }
        else
        {
            if (GameManager.Instance != null && GameManager.Instance.isRoundActive)
                GameManager.Instance.StartNextTrick(winnerIndex);
            else
                Debug.LogWarning("[TrickManager] CleanTable: GameManager not active!");
        }
    }

    // ─────────────────────────────────────────────────────────
    //  Reset Table Only (بدون callback — برای شروع دست جدید)
    //  توسط TableManager.StartHokmDealing صدا زده میشه
    // ─────────────────────────────────────────────────────────
    public void ResetTableOnly()
    {
        ClearTableVisuals();
        // ✅ trumpSuit پاک نمیشه (ممکن است قبلاً انتخاب شده باشد)
        // ✅ هیچ callback بازی صدا نمیزنیم
        Debug.Log("[TrickManager] Table visuals reset (no game callback).");
    }

    // ─────────────────────────────────────────────────────────
    //  Reset For New Round (شروع کامل — trumpSuit هم پاک میشه)
    // ─────────────────────────────────────────────────────────
    public void ResetForNewRound()
    {
        ClearTableVisuals();
        trumpSuit = null;   // ← حکم جدید باید انتخاب بشه
        Debug.Log("[TrickManager] Full reset for new round.");
    }

    // ─────────────────────────────────────────────────────────
    //  Helper مشترک
    // ─────────────────────────────────────────────────────────
    private void ClearTableVisuals()
    {
        foreach (var card in cardsOnTable)
        {
            if (card == null) continue;
            card.gameObject.SetActive(false);
            card.transform.localScale = Vector3.one;
        }

        cardsOnTable.Clear();
        cardsPlayedThisTrick = 0;
        leadSuit = null;
    }
}
