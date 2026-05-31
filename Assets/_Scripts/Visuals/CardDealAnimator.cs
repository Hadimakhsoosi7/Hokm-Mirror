using Hokm;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

public class CardDealAnimator : MonoBehaviour
{
    [SerializeField] private bool debugShowAllFaceUp = false;
    [SerializeField] private CardSpriteData cardSpriteData;
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private RectTransform deckSpawnPoint;
    [SerializeField] private RectTransform cardParent;
    [SerializeField] private SplineContainer[] handSplines;
    [SerializeField] private float dealDuration = 0.3f;
    [SerializeField] private float delayBetweenCards = 0.1f;
    [SerializeField] private LeanTweenType dealEase = LeanTweenType.easeOutQuad;
    [SerializeField] private RectTransform tableDropZone;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Transform[] tableSlots = new Transform[4];
    [SerializeField] private RectTransform anchorReference;

    private List<CardView>[] _handCards = new List<CardView>[4];
    private int _localPlayerIndex;
    private List<GameObject> _tableCards = new List<GameObject>();
    private bool _isLocalTurn = false;
    private HashSet<int> _playableCardIds = new HashSet<int>();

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

    private void Awake()
    {
        for (int i = 0; i < 4; i++)
        {
            _handCards[i] = new List<CardView>();
        }
    }

    public void Initialize(int localPlayerIndex)
    {
        _localPlayerIndex = localPlayerIndex;
    }

    private int ToSeatIndex(int playerIndex)
    {
        return (playerIndex - _localPlayerIndex + 4) % 4;
    }

    private void EvaluateSplineWorld(SplineContainer container, float t, out Vector3 worldPos, out Vector3 worldTangent)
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
            return null;
        return tableSlots[seat];
    }

    public IEnumerator DealCardsToPlayer(int playerIndex, List<Card> cards, bool faceUp, bool isCatchingUp = false)
    {
        if (cards == null || cards.Count == 0) yield break;
        if (deckSpawnPoint == null || cardPrefab == null || cardSpriteData == null) yield break;

        int seat = ToSeatIndex(playerIndex);
        if (handSplines == null || seat < 0 || seat >= handSplines.Length || handSplines[seat] == null) yield break;

        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        SplineContainer spline = handSplines[seat];
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);

        float currentDealDuration = isCatchingUp ? 0f : dealDuration;

        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            CardView cv = Instantiate(cardPrefab, parent);
            if (cv == null) continue;

            if (cv.GetComponent<CanvasGroup>() == null)
            {
                cv.gameObject.AddComponent<CanvasGroup>();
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

            if (isCatchingUp)
            {
                cv.transform.localPosition = localTarget;
                cv.transform.localScale = Vector3.one;
                cv.transform.localRotation = Quaternion.Euler(0, 0, targetRot);
            }
            else
            {
                LeanTween.moveLocal(cv.gameObject, localTarget, dealDuration).setEase(dealEase);
                LeanTween.scale(cv.gameObject, Vector3.one, dealDuration).setEase(dealEase);
                LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(dealEase);

                HokmAudioManager.Instance?.PlayCardDeal();
                yield return new WaitForSeconds(delayBetweenCards);
            }
        }

        if (!isCatchingUp)
        {
            float remainingTime = dealDuration - delayBetweenCards;
            if (remainingTime > 0) yield return new WaitForSeconds(remainingTime);
        }

        yield return RepositionHand(playerIndex, isCatchingUp);
    }

    public IEnumerator RepositionHand(int playerIndex, bool isCatchingUp = false)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        float animDuration = isCatchingUp ? 0f : 0.35f;
        float[] ts = CalculateSplineTs(playerIndex);

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null || hand[i].gameObject == null) continue;

            LeanTween.cancel(hand[i].gameObject);
            hand[i].transform.SetSiblingIndex(i);

            float t = ts[i];
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            float targetRot = GetCardRotation(worldTangent, seat);

            if (isCatchingUp)
            {
                hand[i].transform.position = worldTarget;
                hand[i].transform.rotation = Quaternion.Euler(0, 0, targetRot);
                hand[i].transform.localScale = Vector3.one;
            }
            else
            {
                LeanTween.move(hand[i].gameObject, worldTarget, animDuration).setEase(LeanTweenType.easeOutQuint);
                LeanTween.rotateZ(hand[i].gameObject, targetRot, animDuration).setEase(LeanTweenType.easeOutQuint);
                LeanTween.scale(hand[i].gameObject, Vector3.one, animDuration).setEase(LeanTweenType.easeOutQuint);
            }
        }

        if (!isCatchingUp) yield return new WaitForSeconds(animDuration);

        if (playerIndex == _localPlayerIndex)
        {
            SyncInteractionRestPositions(playerIndex);
        }
    }

    private void SyncInteractionRestPositions(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];
        float[] ts = CalculateSplineTs(playerIndex);

        for (int i = 0; i < hand.Count; i++)
        {
            var interaction = hand[i].GetComponent<CardInteraction>();
            if (interaction == null) continue;

            float t = ts[i];
            Vector3 worldTarget, worldTangent;
            EvaluateSplineWorld(spline, t, out worldTarget, out worldTangent);

            Transform cardParentTransform = hand[i].transform.parent;
            Vector3 localTarget = cardParentTransform.InverseTransformPoint(worldTarget);

            interaction.UpdateRestPosition(localTarget);
        }
    }

    private void HandleCardPlayed(CardInteraction interaction)
    {
        if (interaction?.CardView?.Card == null) return;

        var session = FindObjectOfType<HokmGameSession>();
        if (session != null)
        {
            session.RequestPlayCard(interaction.CardView.Card.Id);
        }
    }

    public void PlayRemoteCard(int playerIndex, Card card, bool flipToFaceUp = true, int cutLevel = 0, bool isCatchingUp = false)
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

        if (target == null) return;

        hand.RemoveAt(targetIdx);

        if (flipToFaceUp || debugShowAllFaceUp)
            target.SetFaceUp(true);

        _tableCards.Add(target.gameObject);
        GameObject cardObj = target.gameObject;
        cardObj.transform.SetAsLastSibling();

        LeanTween.cancel(cardObj);

        if (isCatchingUp)
        {
            cardObj.transform.position = slot.position;
            cardObj.transform.eulerAngles = new Vector3(0, 0, slot.eulerAngles.z);
            cardObj.transform.localScale = Vector3.one;
        }
        else
        {
            if (cutLevel == 0)
            {
                LeanTween.move(cardObj, slot.position, 0.3f).setEaseOutQuad();
                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, 0.2f).setEaseOutQuad();
                LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutQuad();
            }
            else
            {
                float moveDuration = cutLevel == 1 ? 0.2f : 0.15f;
                float targetScale = cutLevel == 1 ? 1.3f : 1.5f;

                LeanTween.move(cardObj, slot.position, moveDuration).setEaseOutQuad().setOnComplete(() =>
                {
                    LeanTween.scale(cardObj, Vector3.one * targetScale, 0.1f).setEaseOutQuad().setOnComplete(() =>
                    {
                        LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutBounce();
                    });

                    if (UIShakeTest.Instance != null)
                    {
                        float shakeIntensity = cutLevel == 1 ? 1.0f : (cutLevel == 2 ? 1.5f : 2.0f);
                        UIShakeTest.Instance.PlayShake(shakeIntensity);
                    }
                });

                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, moveDuration).setEaseOutQuad();
                LeanTween.scale(cardObj, Vector3.one, moveDuration).setEaseOutQuad();
            }
        }

        StartCoroutine(RepositionHand(playerIndex, isCatchingUp));
    }

    public void ApplyLocalCutImpact(Card card, int cutLevel, bool isCatchingUp = false)
    {
        if (cutLevel <= 0 || isCatchingUp) return;

        GameObject cardObj = null;
        foreach (var tc in _tableCards)
        {
            var cv = tc.GetComponent<CardView>();
            if (cv != null && cv.Card.Id == card.Id)
            {
                cardObj = tc;
                break;
            }
        }

        if (cardObj != null)
        {
            float targetScale = cutLevel == 1 ? 1.3f : 1.5f;

            LeanTween.scale(cardObj, Vector3.one * targetScale, 0.1f).setEaseOutQuad().setOnComplete(() =>
            {
                LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutBounce();
            });
        }

        if (UIShakeTest.Instance != null)
        {
            float shakeIntensity = cutLevel == 1 ? 1.0f : (cutLevel == 2 ? 1.5f : 2.0f);
            UIShakeTest.Instance.PlayShake(shakeIntensity);
        }
    }

    public void CollectCardsToPoint(Vector3 targetPosition, Action onComplete, float delay = 0.5f, bool isCatchingUp = false)
    {
        StartCoroutine(CollectCardsRoutine(targetPosition, onComplete, delay, isCatchingUp));
    }

    private IEnumerator CollectCardsRoutine(Vector3 targetPosition, Action onComplete, float delay, bool isCatchingUp)
    {
        if (isCatchingUp)
        {
            foreach (var obj in _tableCards) if (obj != null) Destroy(obj);
            _tableCards.Clear();
            onComplete?.Invoke();
            yield break;
        }

        yield return new WaitForSeconds(delay * 0.7f);

        int cardsCount = _tableCards.Count;
        if (cardsCount == 0)
        {
            onComplete?.Invoke();
            yield break;
        }

        Vector3 centerPos = Vector3.zero;
        foreach (var obj in _tableCards)
        {
            if (obj != null) centerPos += obj.transform.position;
        }
        centerPos /= cardsCount;

        float stackDuration = 0.25f;

        for (int i = 0; i < cardsCount; i++)
        {
            var obj = _tableCards[i];
            if (obj == null) continue;

            LeanTween.cancel(obj);
            obj.transform.SetAsLastSibling();

            LeanTween.move(obj, centerPos, stackDuration).setEase(LeanTweenType.easeOutBack);
            float randomZ = UnityEngine.Random.Range(-5f, 5f);
            LeanTween.rotateZ(obj, randomZ, stackDuration).setEase(LeanTweenType.easeOutBack);
            LeanTween.scale(obj, Vector3.one * 0.8f, stackDuration).setEase(LeanTweenType.easeOutBack);
        }

        yield return new WaitForSeconds(stackDuration + 0.1f);

        float flyDuration = 0.3f;
        HokmAudioManager.Instance?.PlayTrickEnd();

        for (int i = 0; i < cardsCount; i++)
        {
            var obj = _tableCards[i];
            if (obj == null) continue;

            LeanTween.move(obj, targetPosition, flyDuration).setEase(LeanTweenType.easeInBack);
            LeanTween.scale(obj, Vector3.zero, flyDuration).setEase(LeanTweenType.easeInBack);
            float targetZ = obj.transform.localEulerAngles.z + UnityEngine.Random.Range(-20f, 20f);
            LeanTween.rotateZ(obj, targetZ, flyDuration).setEase(LeanTweenType.easeInBack);
        }

        yield return new WaitForSeconds(flyDuration);

        foreach (var obj in _tableCards)
        {
            if (obj != null) Destroy(obj);
        }
        _tableCards.Clear();

        onComplete?.Invoke();
    }

    public void ClearTableCards(float delay = 0.5f, bool isCatchingUp = false)
    {
        StartCoroutine(ClearTableCardsRoutine(delay, isCatchingUp));
    }

    private IEnumerator ClearTableCardsRoutine(float delay, bool isCatchingUp)
    {
        if (isCatchingUp)
        {
            foreach (var obj in _tableCards) if (obj != null) Destroy(obj);
            _tableCards.Clear();
            yield break;
        }

        yield return new WaitForSeconds(delay);

        if (isCatchingUp)
        {
            foreach (var obj in _tableCards)
            {
                if (obj != null)
                {
                    LeanTween.cancel(obj);
                    Destroy(obj);
                }
            }
            _tableCards.Clear();
            yield break;
        }
        _tableCards.Clear();
    }

    private float[] CalculateSplineTs(int playerIndex)
    {
        var hand = _handCards[playerIndex];
        int count = hand.Count;
        float[] ts = new float[count];

        if (count == 0) return ts;
        if (count == 1) { ts[0] = 0.5f; return ts; }

        bool doDynamicSpacing = (playerIndex == _localPlayerIndex && _isLocalTurn && _playableCardIds.Count > 0 && _playableCardIds.Count < count);

        float[] intervals = new float[count - 1];
        float totalIntervals = 0f;

        for (int i = 0; i < count - 1; i++)
        {
            if (!doDynamicSpacing)
            {
                intervals[i] = 1.0f;
            }
            else
            {
                bool currentPlayable = _playableCardIds.Contains(hand[i].Card.Id);
                bool nextPlayable = _playableCardIds.Contains(hand[i + 1].Card.Id);

                if (currentPlayable || nextPlayable)
                    intervals[i] = 1.6f;
                else
                    intervals[i] = 0.45f;
            }
            totalIntervals += intervals[i];
        }

        float baseStep = 0.075f;
        float maxSpan = 0.9f;

        float requestedSpan = totalIntervals * baseStep;
        float actualStepMultiplier = baseStep;

        if (requestedSpan > maxSpan)
        {
            actualStepMultiplier = maxSpan / totalIntervals;
            requestedSpan = maxSpan;
        }

        float currentT = 0.5f - (requestedSpan / 2f);

        for (int i = 0; i < count; i++)
        {
            ts[i] = currentT;
            if (i < count - 1)
            {
                currentT += intervals[i] * actualStepMultiplier;
            }
        }

        return ts;
    }

    private float GetSplineT(int playerIndex, int cardIndex)
    {
        float[] ts = CalculateSplineTs(playerIndex);
        if (cardIndex >= 0 && cardIndex < ts.Length) return ts[cardIndex];
        return 0.5f;
    }

    private float GetCardRotation(Vector3 tangent, int seat)
    {
        if (tangent.sqrMagnitude < 0.001f) return 0f;
        return Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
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
        _isLocalTurn = false;
        _playableCardIds.Clear();

        for (int i = 0; i < 4; i++)
        {
            if (_handCards[i] == null) continue;
            foreach (var cv in _handCards[i])
            {
                if (cv != null)
                {
                    LeanTween.cancel(cv.gameObject);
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
        if (playerIndex != _localPlayerIndex) return;

        _isLocalTurn = isMyTurn;
        _playableCardIds.Clear();
        if (isMyTurn && playableCards != null)
        {
            foreach (var c in playableCards)
                _playableCardIds.Add(c.Id);
        }

        var hand = _handCards[playerIndex];
        if (hand == null) return;

        foreach (var cv in hand)
        {
            bool canPlay = isMyTurn && _playableCardIds.Contains(cv.Card.Id);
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

        StartCoroutine(RepositionHand(playerIndex, false));
    }

    public void ReorderHand(int playerIndex, List<Card> sortedCards, bool isCatchingUp = false)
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

        foreach (var extraCard in hand)
        {
            if (extraCard != null && extraCard.gameObject != null)
            {
                Destroy(extraCard.gameObject);
            }
        }

        _handCards[playerIndex] = sorted;

        StartCoroutine(RepositionHand(playerIndex, isCatchingUp));
    }

    public void ForcePlayLocalCardVisual(Card card, bool isCatchingUp = false)
    {
        var hand = _handCards[_localPlayerIndex];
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

                float duration = isCatchingUp ? 0f : 0.3f;
                interaction.AnimateToTable(slot.position, slot.eulerAngles.z, duration, () =>
                {
                    Destroy(interaction);
                });
            }
            else
            {
                GameObject cardObj = target.gameObject;
                LeanTween.cancel(cardObj);

                if (isCatchingUp)
                {
                    cardObj.transform.position = slot.position;
                    cardObj.transform.eulerAngles = new Vector3(0, 0, slot.eulerAngles.z);
                    cardObj.transform.localScale = Vector3.one;
                }
                else
                {
                    LeanTween.move(cardObj, slot.position, 0.3f).setEaseOutQuad();
                    LeanTween.rotateZ(cardObj, slot.eulerAngles.z, 0.2f).setEaseOutQuad();
                    LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutQuad();
                }
            }
        }

        StartCoroutine(RepositionHand(_localPlayerIndex, isCatchingUp));
    }

    public void ResetForNewRound(bool isCatchingUp = false)
    {
        _isLocalTurn = false;
        _playableCardIds.Clear();

        var hand = _handCards[_localPlayerIndex];
        if (hand != null)
        {
            foreach (var cv in hand)
            {
                cv.SetPlayable(false);

                var interaction = cv.GetComponent<CardInteraction>();
                if (interaction != null)
                {
                    interaction.SetPlayable(false);
                    if (interaction.IsSelected)
                        interaction.Deselect();
                }
                else
                {
                    var img = cv.GetComponent<UnityEngine.UI.Image>();
                    if (img != null)
                        img.color = Color.white;
                }
            }
        }

        StartCoroutine(RepositionHand(_localPlayerIndex, isCatchingUp));
    }
}