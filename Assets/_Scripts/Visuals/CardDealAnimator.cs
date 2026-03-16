using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using Hokm;

public class CardDealAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CardSpriteData cardSpriteData;
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private RectTransform deckSpawnPoint;

    [Header("Card Parent (e.g. Canvas or a fixed RectTransform)")]
    [SerializeField] private RectTransform cardParent;

    [Header("Spline Hands (South, East, North, West)")]
    [SerializeField] private SplineContainer[] handSplines;

    [Header("Animation Settings")]
    [SerializeField] private float dealDuration = 0.3f;
    [SerializeField] private float delayBetweenCards = 0.1f;
    [SerializeField] private LeanTweenType dealEase = LeanTweenType.easeOutQuad;

    [Header("Interaction")]
    [SerializeField] private RectTransform tableDropZone;
    [SerializeField] private Canvas canvas;

    [Header("Table Slots (South, East, North, West)")]
    [SerializeField] private Transform[] tableSlots = new Transform[4];

    [Header("Card Sizes")]
    [SerializeField] private float localCardScale = 1.0f;
    [SerializeField] private float opponentCardScale = 0.55f;
    [SerializeField] private float tableCardScale = 0.8f;

    private List<CardView>[] _handCards = new List<CardView>[4];
    private int _localPlayerIndex;

    private List<GameObject> _tableCards = new List<GameObject>();

    public event Action<Card> OnLocalCardPlayed;

    public void Initialize(int localPlayerIndex)
    {
        _localPlayerIndex = localPlayerIndex;
        for (int i = 0; i < 4; i++)
            _handCards[i] = new List<CardView>();
    }

    private int ToSeatIndex(int playerIndex)
    {
        return (playerIndex - _localPlayerIndex + 4) % 4;
    }

    private void EvaluateSplineWorld(SplineContainer container, float t,
        out Vector3 worldPos, out Vector3 worldTangent)
    {
        var spline = container.Spline;

        Unity.Mathematics.float3 pos, tan, up;
        SplineUtility.Evaluate(spline, t, out pos, out tan, out up);

        worldPos = container.transform.TransformPoint(new Vector3(pos.x, pos.y, pos.z));
        worldTangent = container.transform.TransformDirection(new Vector3(tan.x, tan.y, tan.z)).normalized;
    }

    private Transform GetTableSlot(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        if (tableSlots == null || seat < 0 || seat >= tableSlots.Length || tableSlots[seat] == null)
        {
            Debug.LogError($"[TABLE] tableSlots[{seat}] is null! playerIndex={playerIndex}. Check Inspector.");
            return null;
        }
        return tableSlots[seat];
    }

    // ─────────────────────────────────────────────
    //  Deal — بازیکن محلی face-up، حریف‌ها face-down
    // ─────────────────────────────────────────────
    public IEnumerator DealCardsToPlayer(int playerIndex, List<Card> cards, bool faceUp)
    {
        Debug.Log($"[DEAL] DealCardsToPlayer START: player={playerIndex}, cards={cards?.Count}, faceUp={faceUp}");

        if (cards == null || cards.Count == 0)
        {
            Debug.LogError("[DEAL] cards is null or empty!");
            yield break;
        }
        if (deckSpawnPoint == null || cardPrefab == null || cardSpriteData == null)
        {
            Debug.LogError("[DEAL] Missing reference in Inspector!");
            yield break;
        }

        int seat = ToSeatIndex(playerIndex);
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);

        if (handSplines == null || seat < 0 || seat >= handSplines.Length || handSplines[seat] == null)
        {
            Debug.LogError($"[DEAL] handSplines problem! seat={seat}");
            yield break;
        }
        if (_handCards == null || playerIndex < 0 || playerIndex >= _handCards.Length || _handCards[playerIndex] == null)
        {
            Debug.LogError($"[DEAL] _handCards problem! playerIndex={playerIndex}");
            yield break;
        }

        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        SplineContainer spline = handSplines[seat];

        // ─── تصمیم‌گیری: بازیکن محلی face-up، بقیه face-down ───
        bool showFaceUp = isLocalPlayer && faceUp;
        float targetScale = isLocalPlayer ? localCardScale : opponentCardScale;

        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];

            CardView cv = Instantiate(cardPrefab, parent);

            if (cv == null)
            {
                Debug.LogError("[DEAL] Instantiate returned NULL!");
                continue;
            }

            RectTransform rt = cv.GetComponent<RectTransform>();
            rt.position = deckSpawnPoint.position;
            rt.localScale = Vector3.one * 0.5f;

            // بازیکن محلی: کارت واقعی face-up
            // حریف: کارت واقعی ذخیره میشه ولی پشت کارت نمایش داده میشه
            cv.Init(card, cardSpriteData, showFaceUp);
            _handCards[playerIndex].Add(cv);

            // فقط بازیکن محلی بتونه drag & drop کنه
            if (isLocalPlayer)
            {
                var interaction = cv.gameObject.AddComponent<CardInteraction>();
                interaction.Setup(cv, tableDropZone, canvas);
                interaction.OnCardPlayed += HandleCardPlayed;
            }

            float t = GetSplineT(playerIndex, _handCards[playerIndex].Count - 1);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);
            Vector3 localTarget = parent.InverseTransformPoint(worldTarget);

            LeanTween.moveLocal(cv.gameObject, localTarget, dealDuration).setEase(dealEase);
            LeanTween.scale(cv.gameObject, Vector3.one * targetScale, dealDuration).setEase(dealEase);
            LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(dealEase);

            yield return new WaitForSeconds(delayBetweenCards);
        }

        yield return RepositionHand(playerIndex);

        if (isLocalPlayer)
            SyncInteractionRestPositions(playerIndex);

        Debug.Log($"[DEAL] DealCardsToPlayer DONE for player {playerIndex} (seat={seat}, local={isLocalPlayer})");
    }

    // ─────────────────────────────────────────────
    //  Reposition — سایز بر اساس local/opponent
    // ─────────────────────────────────────────────
    public IEnumerator RepositionHand(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);
        float scale = isLocalPlayer ? localCardScale : opponentCardScale;

        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            float t = GetSplineT(playerIndex, i);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);

            Transform cardParentTransform = hand[i].transform.parent;
            Vector3 localTarget = cardParentTransform.InverseTransformPoint(worldTarget);

            GameObject obj = hand[i].gameObject;
            LeanTween.cancel(obj);
            LeanTween.moveLocal(obj, localTarget, 0.2f).setEase(LeanTweenType.easeOutQuad);
            LeanTween.rotateZ(obj, targetRot, 0.2f).setEase(LeanTweenType.easeOutQuad);
            LeanTween.scale(obj, Vector3.one * scale, 0.2f).setEase(LeanTweenType.easeOutQuad);
        }

        yield return new WaitForSeconds(0.25f);

        if (isLocalPlayer)
            SyncInteractionRestPositions(playerIndex);
    }

    private void SyncInteractionRestPositions(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        for (int i = 0; i < hand.Count; i++)
        {
            var interaction = hand[i].GetComponent<CardInteraction>();
            if (interaction == null) continue;

            float t = GetSplineT(playerIndex, i);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            Transform cardParentTransform = hand[i].transform.parent;
            Vector3 localTarget = cardParentTransform.InverseTransformPoint(worldTarget);

            interaction.UpdateRestPosition(localTarget);
        }
    }

    // ─────────────────────────────────────────────
    //  بازیکن محلی کارت بازی کرد (drag & drop)
    // ─────────────────────────────────────────────
    private void HandleCardPlayed(CardInteraction interaction)
    {
        if (interaction?.CardView?.Card == null)
        {
            Debug.LogError("[PLAY] CardView or Card is null!");
            return;
        }

        Card card = interaction.CardView.Card;

        RemoveCard(_localPlayerIndex, card);

        Transform slot = GetTableSlot(_localPlayerIndex);
        if (slot == null) return;

        _tableCards.Add(interaction.gameObject);

        interaction.AnimateToTable(slot.position, 0.3f, () =>
        {
            StartCoroutine(RepositionHand(_localPlayerIndex));
        });

        OnLocalCardPlayed?.Invoke(card);
    }

    // ─────────────────────────────────────────────
    //  حریف کارت بازی کرد — رو کن و ببر روی میز
    // ─────────────────────────────────────────────
    public void PlayRemoteCard(int playerIndex, Card card, bool flipToFaceUp = true)
    {
        Transform slot = GetTableSlot(playerIndex);
        if (slot == null) return;

        var hand = _handCards[playerIndex];
        CardView target = null;
        int targetIdx = -1;

        // اول دنبال کارت دقیق بگرد (اگه سرور Id فرستاده باشه)
        for (int i = hand.Count - 1; i >= 0; i--)
        {
            if (hand[i].Card != null && hand[i].Card.Id == card.Id)
            {
                target = hand[i];
                targetIdx = i;
                break;
            }
        }

        // اگه پیدا نشد، آخرین کارت رو بردار (پشت کارت بوده)
        if (target == null && hand.Count > 0)
        {
            targetIdx = hand.Count - 1;
            target = hand[targetIdx];
        }

        if (target == null)
        {
            Debug.LogWarning($"[PLAY] No card left for player {playerIndex}");
            return;
        }

        hand.RemoveAt(targetIdx);

        // ─── کارت رو با اطلاعات واقعی آپدیت کن و رو کن ───
        if (flipToFaceUp)
        {
            target.Init(card, cardSpriteData, true);
        }

        _tableCards.Add(target.gameObject);

        GameObject cardObj = target.gameObject;
        LeanTween.cancel(cardObj);
        LeanTween.move(cardObj, slot.position, 0.3f).setEaseOutQuad();
        LeanTween.rotateZ(cardObj, 0f, 0.2f).setEaseOutQuad();
        LeanTween.scale(cardObj, Vector3.one * tableCardScale, 0.2f).setEaseOutQuad();

        StartCoroutine(RepositionHand(playerIndex));
    }

    // ─────────────────────────────────────────────
    //  پاک کردن کارت‌های روی میز (بعد هر trick)
    // ─────────────────────────────────────────────
    public void ClearTableCards(float delay = 0.5f)
    {
        StartCoroutine(ClearTableCardsRoutine(delay));
    }

    private IEnumerator ClearTableCardsRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        foreach (var obj in _tableCards)
        {
            if (obj == null) continue;

            LeanTween.cancel(obj);
            LeanTween.scale(obj, Vector3.zero, 0.2f).setEaseInQuad().setOnComplete(() =>
            {
                Destroy(obj);
            });
        }

        _tableCards.Clear();
    }

    // ─────────────────────────────────────────────
    //  Utility
    // ─────────────────────────────────────────────
    private float GetSplineT(int playerIndex, int cardIndex)
    {
        int count = _handCards[playerIndex].Count;
        if (count <= 1) return 0.5f;

        float padding = 0.05f;
        float start = padding;
        float end = 1f - padding;
        float step = (end - start) / (count - 1);

        return start + step * cardIndex;
    }

    private float GetCardRotation(Vector3 tangent, int seat)
    {
        if (tangent.sqrMagnitude < 0.001f) return 0f;
        float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
        return angle;
    }

    public CardView RemoveCard(int playerIndex, Card card)
    {
        var hand = _handCards[playerIndex];
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i].Card.Id == card.Id)
            {
                CardView cv = hand[i];
                hand.RemoveAt(i);
                return cv;
            }
        }
        return null;
    }

    public CardView GetCardView(int playerIndex, Card card)
    {
        var hand = _handCards[playerIndex];
        foreach (var cv in hand)
            if (cv.Card.Id == card.Id) return cv;
        return null;
    }

    public void ClearAll()
    {
        for (int i = 0; i < 4; i++)
        {
            if (_handCards[i] == null) continue;
            foreach (var cv in _handCards[i])
            {
                if (cv != null)
                {
                    var interaction = cv.GetComponent<CardInteraction>();
                    if (interaction != null)
                        interaction.OnCardPlayed -= HandleCardPlayed;
                    Destroy(cv.gameObject);
                }
            }
            _handCards[i].Clear();
        }

        foreach (var obj in _tableCards)
            if (obj != null) Destroy(obj);
        _tableCards.Clear();
    }

    public List<CardView> GetHand(int playerIndex) => _handCards[playerIndex];

    public void UpdatePlayableState(int playerIndex, List<Card> playableCards, bool isMyTurn)
    {
        var hand = _handCards[playerIndex];
        if (hand == null) return;

        HashSet<int> playableIds = new HashSet<int>();
        foreach (var c in playableCards)
            playableIds.Add(c.Id);

        foreach (var cv in hand)
        {
            bool canPlay = isMyTurn && playableIds.Contains(cv.Card.Id);

            var interaction = cv.GetComponent<CardInteraction>();
            if (interaction != null)
            {
                interaction.SetPlayable(canPlay);
            }
            else
            {
                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                    img.color = canPlay ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
            }
        }
    }
}
