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

    private List<CardView>[] _handCards = new List<CardView>[4];
    private int _localPlayerIndex;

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

    /// <summary>
    /// World position روی اسپلاین با استفاده از SplineUtility
    /// </summary>
    private void EvaluateSplineWorld(SplineContainer container, float t,
        out Vector3 worldPos, out Vector3 worldTangent)
    {
        // SplineUtility.Evaluate با native spline و localToWorld matrix
        var spline = container.Spline;
        Unity.Mathematics.float4x4 localToWorld = (Unity.Mathematics.float4x4)container.transform.localToWorldMatrix;

        Unity.Mathematics.float3 pos, tan, up;
        SplineUtility.Evaluate(spline, t, out pos, out tan, out up);

        // pos از Evaluate در local space اسپلاینه — دستی transform کن
        worldPos = container.transform.TransformPoint(new Vector3(pos.x, pos.y, pos.z));
        worldTangent = container.transform.TransformDirection(new Vector3(tan.x, tan.y, tan.z)).normalized;
    }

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

        // parent برای کارت‌ها: اگه cardParent ست نشده، از deckSpawnPoint.parent استفاده کن
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        SplineContainer spline = handSplines[seat];

        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];

            // ساخت کارت — child یه parent ثابت، نه اسپلاین
            CardView cv = Instantiate(cardPrefab, parent);

            if (cv == null)
            {
                Debug.LogError("[DEAL] Instantiate returned NULL!");
                continue;
            }

            RectTransform rt = cv.GetComponent<RectTransform>();
            rt.position = deckSpawnPoint.position;
            rt.localScale = Vector3.one * 0.5f;

            cv.Init(card, cardSpriteData, faceUp);
            _handCards[playerIndex].Add(cv);

            // محاسبه world position هدف روی اسپلاین
            float t = GetSplineT(playerIndex, _handCards[playerIndex].Count - 1);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);

            // تبدیل world target به local نسبت به parent کارت
            Vector3 localTarget = parent.InverseTransformPoint(worldTarget);

            Debug.Log($"[DEAL] Card {i} -> world={worldTarget}, local={localTarget}, rot={targetRot}, t={t}");

            LeanTween.moveLocal(cv.gameObject, localTarget, dealDuration).setEase(dealEase);
            LeanTween.scale(cv.gameObject, Vector3.one, dealDuration).setEase(dealEase);
            LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(dealEase);

            yield return new WaitForSeconds(delayBetweenCards);
        }

        yield return RepositionHand(playerIndex);
        Debug.Log($"[DEAL] DealCardsToPlayer DONE for player {playerIndex}");
    }

    public IEnumerator RepositionHand(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        for (int i = 0; i < hand.Count; i++)
        {
            float t = GetSplineT(playerIndex, i);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);

            // تبدیل به local نسبت به parent واقعی کارت
            Transform cardParentTransform = hand[i].transform.parent;
            Vector3 localTarget = cardParentTransform.InverseTransformPoint(worldTarget);

            LeanTween.moveLocal(hand[i].gameObject, localTarget, 0.2f).setEase(LeanTweenType.easeOutQuad);
            LeanTween.rotateZ(hand[i].gameObject, targetRot, 0.2f).setEase(LeanTweenType.easeOutQuad);
        }

        yield return new WaitForSeconds(0.25f);
    }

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
                if (cv != null) Destroy(cv.gameObject);
            _handCards[i].Clear();
        }
    }

    public List<CardView> GetHand(int playerIndex) => _handCards[playerIndex];

    public void SetupCardButtons(int playerIndex, System.Action<int, Card> onClick)
    {
        bool isLocal = (playerIndex == _localPlayerIndex);
        foreach (var cv in _handCards[playerIndex])
        {
            var btn = cv.GetComponent<UnityEngine.UI.Button>();
            if (btn == null) continue;

            btn.onClick.RemoveAllListeners();
            if (isLocal)
            {
                Card captured = cv.Card;
                int pIdx = playerIndex;
                btn.onClick.AddListener(() => onClick(pIdx, captured));
                btn.interactable = true;
            }
            else
            {
                btn.interactable = false;
            }
        }
    }

    public void UpdatePlayableState(int playerIndex, List<Card> playableCards, bool isMyTurn)
    {
        var hand = _handCards[playerIndex];
        if (hand == null) return;

        HashSet<int> playableIds = new HashSet<int>();
        foreach (var c in playableCards)
            playableIds.Add(c.Id);

        foreach (var cv in hand)
        {
            var btn = cv.GetComponent<UnityEngine.UI.Button>();
            if (btn == null) continue;

            bool canPlay = isMyTurn && playableIds.Contains(cv.Card.Id);
            btn.interactable = canPlay;

            var img = cv.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
                img.color = canPlay ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
        }
    }
}
