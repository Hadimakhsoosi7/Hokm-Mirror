using Hokm;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using static UnityEngine.GraphicsBuffer;

public class CardDealAnimator : MonoBehaviour
{
    [Header("=== DEBUG ===")]
    [SerializeField] private bool debugShowAllFaceUp = false;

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

    [Header("Anchor Reference")]
    [SerializeField] private RectTransform anchorReference;



    private List<CardView>[] _handCards = new List<CardView>[4];
    private int _localPlayerIndex;

    private List<GameObject> _tableCards = new List<GameObject>();

    public event Action<Card> OnLocalCardPlayed;

    private void ApplyAnchorPreset(RectTransform target)
    {
        if (anchorReference == null) return;

        target.anchorMin = anchorReference.anchorMin;
        target.anchorMax = anchorReference.anchorMax;
        target.pivot = anchorReference.pivot;
    }
    private void ResetAnchorsForAnimation(RectTransform target)
    {
        if (anchorReference == null) return;

        target.anchorMin = anchorReference.anchorMin;
        target.anchorMax = anchorReference.anchorMax;
        target.pivot = anchorReference.pivot;

        target.offsetMin = new Vector2(target.offsetMin.x, 0);
        target.offsetMax = new Vector2(target.offsetMax.x, 0);
    }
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

    public IEnumerator DealCardsToPlayer(int playerIndex, List<Card> cards, bool faceUp)
    {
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

        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        SplineContainer spline = handSplines[seat];
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);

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
            ResetAnchorsForAnimation(rt);
            rt.position = deckSpawnPoint.position;
            rt.localScale = Vector3.one * 0.5f;

            cv.Init(card, cardSpriteData, faceUp || debugShowAllFaceUp);
            _handCards[playerIndex].Add(cv);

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
            LeanTween.scale(cv.gameObject, Vector3.one, dealDuration).setEase(dealEase);
            LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(dealEase);

            // 👇 صدای پخش کارت دقیقاً اینجا فراخوانی می‌شود 👇
            HokmAudioManager.Instance?.PlayCardDeal();

            yield return new WaitForSeconds(delayBetweenCards);
        }

        yield return RepositionHand(playerIndex);

        if (isLocalPlayer)
            SyncInteractionRestPositions(playerIndex);

        Debug.Log($"[DEAL] DealCardsToPlayer DONE for player {playerIndex}");
    }

    public IEnumerator RepositionHand(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            LeanTween.cancel(hand[i].gameObject);

            hand[i].transform.SetSiblingIndex(i);

            float t = GetSplineT(playerIndex, i);
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);

            LeanTween.move(hand[i].gameObject, worldTarget, 0.3f)
        .setEase(LeanTweenType.easeOutQuint);

            LeanTween.rotateZ(hand[i].gameObject, targetRot, 0.3f)
        .setEase(LeanTweenType.easeOutQuint);

            LeanTween.scale(hand[i].gameObject, Vector3.one, 0.3f);
        }

        yield return new WaitForSeconds(0.3f);

        if (playerIndex == _localPlayerIndex)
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

        interaction.AnimateToTable(slot.position, slot.eulerAngles.z, 0.3f, () =>
        {
            StartCoroutine(RepositionHand(_localPlayerIndex));
        });

        OnLocalCardPlayed?.Invoke(card);
    }

    public void PlayRemoteCard(int playerIndex, Card card, bool flipToFaceUp = true)
    {
        Transform slot = GetTableSlot(playerIndex);
        if (slot == null) return;

        var hand = _handCards[playerIndex];
        CardView target = null;
        int targetIdx = -1;

        for (int i = hand.Count - 1; i >= 0; i--)
        {
            if (hand[i].Card.Id == card.Id)
            {
                target = hand[i];
                targetIdx = i;
                break;
            }
        }

        if (target == null && hand.Count > 0)
        {
            targetIdx = hand.Count - 1;
            target = hand[targetIdx];
        }

        if (target == null)
        {
            Debug.LogError($"[PLAY] No card found for player {playerIndex}");
            return;
        }

        hand.RemoveAt(targetIdx);

        if (flipToFaceUp || debugShowAllFaceUp)
            target.SetFaceUp(true);

        _tableCards.Add(target.gameObject);

        GameObject cardObj = target.gameObject;
        LeanTween.cancel(cardObj);
        LeanTween.move(cardObj, slot.position, 0.3f).setEaseOutQuad();
        LeanTween.rotateZ(cardObj, slot.eulerAngles.z, 0.2f).setEaseOutQuad();
        LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutQuad();

        StartCoroutine(RepositionHand(playerIndex));

    }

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

    private float GetSplineT(int playerIndex, int cardIndex)
    {
        int count = _handCards[playerIndex].Count;
        if (count <= 1) return 0.5f;

        float step = 0.075f;

        float maxSpan = 0.9f;

        float totalSpan = (count - 1) * step;

        if (totalSpan > maxSpan)
        {
            totalSpan = maxSpan;
            step = totalSpan / (count - 1);
        }

        float start = 0.5f - (totalSpan / 2f);

        return start + (step * cardIndex);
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

        foreach (var obj in _tableCards)
            if (obj != null) Destroy(obj);
        _tableCards.Clear();
    }

    public List<CardView> GetHand(int playerIndex) => _handCards[playerIndex];

    public void UpdatePlayableState(int playerIndex, List<Card> playableCards, bool isMyTurn)
    {
        if (playerIndex != _localPlayerIndex) return;

        var hand = _handCards[playerIndex];
        if (hand == null) return;

        HashSet<int> playableIds = new HashSet<int>();
        foreach (var c in playableCards)
            playableIds.Add(c.Id);

        foreach (var cv in hand)
        {
            bool canPlay = isMyTurn && playableIds.Contains(cv.Card.Id);

            cv.SetPlayable(canPlay);

            var interaction = cv.GetComponent<CardInteraction>();
            if (interaction != null)
            {
                interaction.SetPlayable(canPlay);

                if (!isMyTurn && interaction.IsSelected)
                {
                    interaction.Deselect();
                }
            }
            else
            {
                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                    img.color = canPlay ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
            }
        }
    }

    public void ReorderHand(int playerIndex, List<Card> sortedCards)
    {
        var hand = _handCards[playerIndex];
        var sorted = new List<CardView>(hand.Count);

        if (playerIndex == _localPlayerIndex)
        {
            foreach (var cv in hand)
            {
                var inter = cv.GetComponent<CardInteraction>();
                if (inter != null && inter.IsSelected) inter.Deselect();
            }
        }

        foreach (var card in sortedCards)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Card.Id == card.Id)
                {
                    sorted.Add(hand[i]);
                    hand.RemoveAt(i);
                    break;
                }
            }
        }
        sorted.AddRange(hand);
        _handCards[playerIndex] = sorted;

        StartCoroutine(RepositionHand(playerIndex));
    }

    public void ForcePlayLocalCardVisual(Card card)
    {
        var hand = _handCards[_localPlayerIndex];
        Debug.Log($"[Animator] Trying to force play: {card.Id}. Cards in hand: {hand.Count}");
        CardView target = null;
        int targetIdx = -1;

        for (int i = hand.Count - 1; i >= 0; i--)
        {
            if (hand[i].Card.Id == card.Id)
            {
                target = hand[i];
                targetIdx = i;
                break;
            }
        }

        if (target == null) return;

        hand.RemoveAt(targetIdx);
        _tableCards.Add(target.gameObject);

        target.transform.SetAsLastSibling();

        Transform slot = GetTableSlot(_localPlayerIndex);
        if (slot != null)
        {
            var interaction = target.GetComponent<CardInteraction>();

            if (interaction != null)
            {
                interaction.SetPlayable(false);
                interaction.Deselect();

                interaction.AnimateToTable(slot.position, slot.eulerAngles.z, 0.3f, () =>
                {
                    Destroy(interaction);
                });
            }
            else
            {
                GameObject cardObj = target.gameObject;
                LeanTween.cancel(cardObj);
                LeanTween.move(cardObj, slot.position, 0.3f).setEaseOutQuad();

                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, 0.2f).setEaseOutQuad();

                LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutQuad();
            }
        }

        StartCoroutine(RepositionHand(_localPlayerIndex));
    }

}