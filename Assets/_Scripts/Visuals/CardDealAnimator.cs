using Hokm;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Splines;

public class CardDealAnimator : MonoBehaviour
{
    [Header("=== References ===")]
    [SerializeField] private bool debugShowAllFaceUp = false;
    [SerializeField] private CardSpriteData cardSpriteData;
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private RectTransform deckSpawnPoint;
    [SerializeField] private RectTransform cardParent;
    [SerializeField] private SplineContainer[] handSplines;
    [SerializeField] private RectTransform tableDropZone;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Transform[] tableSlots = new Transform[4];
    [SerializeField] private RectTransform anchorReference;

    [Header("=== Animation Settings ===")]
    [SerializeField] private float dealDuration = 0.3f;
    [SerializeField] private float delayBetweenCards = 0.1f;
    [SerializeField] private LeanTweenType dealEase = LeanTweenType.easeOutQuad;

    // State
    private readonly List<CardView>[] _handCards = new List<CardView>[4];
    private readonly List<GameObject> _tableCards = new List<GameObject>();
    private int _localPlayerIndex;
    private bool _isLocalTurn = false;
    private readonly HashSet<int> _playableCardIds = new HashSet<int>();
    private CardView _dynamicDeckVisual;
    private int _dealtCardsCounter = 0;

    private void Awake()
    {
        for (int i = 0; i < 4; i++) _handCards[i] = new List<CardView>();
    }

    public void Initialize(int localPlayerIndex) => _localPlayerIndex = localPlayerIndex;

    private int ToSeatIndex(int playerIndex) => (playerIndex - _localPlayerIndex + 4) % 4;

    #region Helpers

    private void ResetAnchorsForAnimation(RectTransform target)
    {
        if (anchorReference == null) return;
        target.anchorMin = anchorReference.anchorMin;
        target.anchorMax = anchorReference.anchorMax;
        target.pivot = anchorReference.pivot;
        target.offsetMin = new Vector2(target.offsetMin.x, 0);
        target.offsetMax = new Vector2(target.offsetMax.x, 0);
    }

    private void EvaluateSplineWorld(SplineContainer container, float t, out Vector3 worldPos, out Vector3 worldTangent)
    {
        SplineUtility.Evaluate(container.Spline, t, out var pos, out var tan, out var up);
        worldPos = container.transform.TransformPoint(new Vector3(pos.x, pos.y, pos.z));
        worldTangent = container.transform.TransformDirection(new Vector3(tan.x, tan.y, tan.z)).normalized;
    }

    private Transform GetTableSlot(int playerIndex)
    {
        int seat = ToSeatIndex(playerIndex);
        return (tableSlots != null && seat >= 0 && seat < tableSlots.Length) ? tableSlots[seat] : null;
    }

    private float GetCardRotation(Vector3 tangent) => tangent.sqrMagnitude < 0.001f ? 0f : Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;

    #endregion

    #region Dealing & Hand Management

    public IEnumerator DealCardsToPlayer(int playerIndex, List<Card> cards, bool faceUp, bool isCatchingUp = false)
    {
        if (cards == null || cards.Count == 0 || deckSpawnPoint == null || handSplines == null) yield break;

        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);

        // ==========================================
        // کنترل امنیتی برای حالت CatchUp (ریکانکت)
        // ==========================================
        if (isCatchingUp)
        {
            if (_dynamicDeckVisual != null)
            {
                LeanTween.cancel(_dynamicDeckVisual.gameObject);
                Destroy(_dynamicDeckVisual.gameObject);
                _dynamicDeckVisual = null;
            }
            _dealtCardsCounter = 0;
        }
        else if (_dynamicDeckVisual == null)
        {
            _dynamicDeckVisual = Instantiate(cardPrefab, parent);
            RectTransform rtDeck = _dynamicDeckVisual.GetComponent<RectTransform>();
            ResetAnchorsForAnimation(rtDeck);
            rtDeck.position = deckSpawnPoint.position;
            rtDeck.localScale = Vector3.one;

            _dynamicDeckVisual.Init(Card.FromId(1), cardSpriteData, false);
            _dynamicDeckVisual.transform.SetAsLastSibling();
        }

        List<CardView> newlySpawnedCards = new List<CardView>();

        for (int i = 0; i < cards.Count; i++)
        {
            CardView cv;

            // ==========================================
            // ترفند اصلی: آیا این کارت ۵۲ام (آخرین کارت کل بازی) است؟
            // ==========================================
            bool isVeryLastCardOfDeck = (!isCatchingUp && _dealtCardsCounter + i + 1 == 52);

            if (isVeryLastCardOfDeck && _dynamicDeckVisual != null)
            {
                // آبجکتِ فیکِ روی میز، خودش رو به عنوان آخرین کارت جا می‌زنه و آماده پرتاب میشه!
                cv = _dynamicDeckVisual;
                _dynamicDeckVisual = null; // رفرنس رو خالی می‌کنیم تا دیگه به عنوان دک نمایشی نشناسیمش
            }
            else
            {
                cv = Instantiate(cardPrefab, parent);
                if (cv.GetComponent<CanvasGroup>() == null) cv.gameObject.AddComponent<CanvasGroup>();
                RectTransform rt = cv.GetComponent<RectTransform>();
                ResetAnchorsForAnimation(rt);
                rt.position = deckSpawnPoint.position;
                rt.localScale = Vector3.one;
            }

            // مقداردهی کارت (چه آبجکت جدید باشه، چه همون دک وسط میز، اینجا دیتای واقعی رو می‌گیره)
            cv.Init(cards[i], cardSpriteData, false);

            if (_dynamicDeckVisual != null && !isCatchingUp)
                cv.transform.SetSiblingIndex(_dynamicDeckVisual.transform.GetSiblingIndex());

            _handCards[playerIndex].Add(cv);
            newlySpawnedCards.Add(cv);

            if (isLocalPlayer)
            {
                var interaction = cv.gameObject.AddComponent<CardInteraction>();
                interaction.Setup(cv, tableDropZone, canvas);
                interaction.OnCardPlayed += HandleCardPlayed;
            }
        }

        // ==========================================
        // پرتاب کارت‌ها به سمت دست بازیکن
        // ==========================================
        for (int i = 0; i < newlySpawnedCards.Count; i++)
        {
            CardView cv = newlySpawnedCards[i];

            if (faceUp || debugShowAllFaceUp)
                cv.SetFaceUp(true);

            int indexOfCard = _handCards[playerIndex].IndexOf(cv);
            float t = GetSplineT(playerIndex, indexOfCard);
            EvaluateSplineWorld(spline, t, out var worldTarget, out var worldTangent);

            Vector3 localTarget = parent.InverseTransformPoint(worldTarget);
            float targetRot = GetCardRotation(worldTangent);

            if (isCatchingUp)
            {
                cv.transform.SetLocalPositionAndRotation(localTarget, Quaternion.Euler(0, 0, targetRot));
                cv.transform.localScale = Vector3.one;
            }
            else
            {
                LeanTween.moveLocal(cv.gameObject, localTarget, dealDuration).setEase(dealEase);
                LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(dealEase);

                HokmAudioManager.Instance?.PlayCardDeal();
                yield return new WaitForSeconds(delayBetweenCards);
            }
        }

        if (!isCatchingUp)
        {
            float remainingTime = dealDuration - delayBetweenCards;
            if (remainingTime > 0) yield return new WaitForSeconds(remainingTime);

            // اضافه کردن به شمارنده برای دسته‌های بعدی
            _dealtCardsCounter += cards.Count;

            // 🔥 تغییر جدید: پاکسازی هوشمند و قطعی
            // اگر پخش ۵۲ کارت تمام شد یا به هر دلیلی کانتر از حد مجاز گذشت، میز را تمیز کن
            if (_dealtCardsCounter >= 52)
            {
                _dealtCardsCounter = 0;

                // در شرایط خاص (مثل دیسکانکت و وصل شدن مجدد وسط دیل)، ممکنه کانتر به 52 برسه 
                // ولی اون ترفند `isVeryLastCardOfDeck` اجرا نشده باشه. پس دستی پاکش می‌کنیم.
                if (_dynamicDeckVisual != null)
                {
                    LeanTween.cancel(_dynamicDeckVisual.gameObject);
                    Destroy(_dynamicDeckVisual.gameObject);
                    _dynamicDeckVisual = null;
                }
            }
        }

        RepositionHand(playerIndex, isCatchingUp);
    }

    public void RepositionHand(int playerIndex, bool isCatchingUp = false)
    {
        int seat = ToSeatIndex(playerIndex);
        SplineContainer spline = handSplines[seat];
        List<CardView> hand = _handCards[playerIndex];

        // ۱. زمان انیمیشن رو پایین آوردیم تا شدیداً سریع و اسنپی بشه
        float animDuration = isCatchingUp ? 0f : 0.25f;
        float[] ts = CalculateSplineTs(playerIndex);

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            GameObject cardObj = hand[i].gameObject;
            LeanTween.cancel(cardObj);

            // تنظیم لایه نمایش تا کارتی که جلوتره روی بقیه قرار بگیره
            cardObj.transform.SetSiblingIndex(i);

            EvaluateSplineWorld(spline, ts[i], out var worldTarget, out var worldTangent);
            float targetRot = GetCardRotation(worldTangent);

            if (isCatchingUp)
            {
                cardObj.transform.SetPositionAndRotation(worldTarget, Quaternion.Euler(0, 0, targetRot));
                cardObj.transform.localScale = Vector3.one;
            }
            else
            {
                // ۲. حذف Delay و استفاده از easeInOutQuad برای یک حرکت تعویضی (Swap) کاملاً نرم و همزمان
                LeanTween.move(cardObj, worldTarget, animDuration).setEase(LeanTweenType.easeInOutQuad);
                LeanTween.rotateZ(cardObj, targetRot, animDuration).setEase(LeanTweenType.easeInOutQuad);
                LeanTween.scale(cardObj, Vector3.one, animDuration).setEase(LeanTweenType.easeInOutQuad);
            }

            if (playerIndex == _localPlayerIndex)
            {
                var interaction = hand[i].GetComponent<CardInteraction>();
                if (interaction != null)
                {
                    interaction.UpdateRestPosition(cardObj.transform.parent.InverseTransformPoint(worldTarget));
                }
            }
        }
    }

    private float[] CalculateSplineTs(int playerIndex)
    {
        var hand = _handCards[playerIndex];
        int count = hand.Count;
        if (count == 0) return Array.Empty<float>();
        if (count == 1) return new float[] { 0.5f };

        bool doDynamicSpacing = playerIndex == _localPlayerIndex && _isLocalTurn && _playableCardIds.Count > 0 && _playableCardIds.Count < count;
        float[] intervals = new float[count - 1];
        float totalIntervals = 0f;

        for (int i = 0; i < count - 1; i++)
        {
            if (doDynamicSpacing && (_playableCardIds.Contains(hand[i].Card.Id) || _playableCardIds.Contains(hand[i + 1].Card.Id)))
                intervals[i] = 1.6f;
            else
                intervals[i] = doDynamicSpacing ? 0.45f : 1.0f;

            totalIntervals += intervals[i];
        }

        float actualStepMultiplier = Mathf.Min(0.075f, 0.9f / totalIntervals);
        float currentT = 0.5f - ((totalIntervals * actualStepMultiplier) / 2f);

        float[] ts = new float[count];
        for (int i = 0; i < count; i++)
        {
            ts[i] = currentT;
            if (i < count - 1) currentT += intervals[i] * actualStepMultiplier;
        }
        return ts;
    }

    private float GetSplineT(int playerIndex, int cardIndex)
    {
        float[] ts = CalculateSplineTs(playerIndex);
        return (cardIndex >= 0 && cardIndex < ts.Length) ? ts[cardIndex] : 0.5f;
    }

    #endregion

    #region Playing Cards (Core Consolidation)

    public void PlayRemoteCard(int playerIndex, Card card, bool flipToFaceUp = true, int cutLevel = 0, bool isCatchingUp = false)
        => PlayCardVisualCore(playerIndex, card, flipToFaceUp, cutLevel, isCatchingUp);

    public void ForcePlayLocalCardVisual(Card card, bool isCatchingUp = false)
        => PlayCardVisualCore(_localPlayerIndex, card, false, 0, isCatchingUp);

    private void PlayCardVisualCore(int playerIndex, Card card, bool flipToFaceUp, int cutLevel, bool isCatchingUp)
    {
        Transform slot = GetTableSlot(playerIndex);
        if (slot == null) return;

        var hand = _handCards[playerIndex];
        int targetIdx = hand.FindLastIndex(cv => cv.Card.Id == card.Id);

        if (targetIdx == -1)
        {
            if (_tableCards.Any(tc => tc.GetComponent<CardView>()?.Card.Id == card.Id))
                return;

            if (playerIndex != _localPlayerIndex && hand.Count > 0)
                targetIdx = hand.Count - 1;
        }

        if (targetIdx == -1) return;

        CardView target = hand[targetIdx];
        hand.RemoveAt(targetIdx);

        if (flipToFaceUp || debugShowAllFaceUp) target.SetFaceUp(true);

        GameObject cardObj = target.gameObject;
        _tableCards.Add(cardObj);
        cardObj.transform.SetAsLastSibling();

        LeanTween.cancel(cardObj);

        var interaction = target.GetComponent<CardInteraction>();
        if (interaction != null)
        {
            interaction.SetPlayable(false);
            interaction.Deselect();
            if (!isCatchingUp)
            {
                interaction.AnimateToTable(slot.position, slot.eulerAngles.z, 0.3f, () => Destroy(interaction));
                goto SkipStandardTween;
            }
            Destroy(interaction);
        }

        if (isCatchingUp)
        {
            cardObj.transform.SetPositionAndRotation(slot.position, Quaternion.Euler(0, 0, slot.eulerAngles.z));
            cardObj.transform.localScale = Vector3.one;
        }
        else
        {
            float moveDur = cutLevel > 0 ? (cutLevel == 1 ? 0.2f : 0.15f) : 0.3f;
            LeanTween.move(cardObj, slot.position, moveDur).setEaseOutQuad();
            LeanTween.rotateZ(cardObj, slot.eulerAngles.z, moveDur).setEaseOutQuad();

            if (cutLevel == 0)
            {
                LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutQuad();
            }
            else
            {
                float targetScale = cutLevel == 1 ? 1.3f : 1.5f;
                LeanTween.scale(cardObj, Vector3.one * targetScale, 0.1f).setEaseOutQuad().setDelay(moveDur).setOnComplete(() =>
                {
                    LeanTween.scale(cardObj, Vector3.one, 0.2f).setEaseOutBounce();
                    UIShakeTest.Instance?.PlayShake(cutLevel == 1 ? 1.0f : (cutLevel == 2 ? 1.5f : 2.0f));
                });
            }
        }

    SkipStandardTween:
        RepositionHand(playerIndex, isCatchingUp);
    }

    private void HandleCardPlayed(CardInteraction interaction)
    {
        if (interaction?.CardView?.Card == null) return;

        Card card = interaction.CardView.Card;

        PlayCardVisualCore(_localPlayerIndex, card, false, 0, false);

        UpdatePlayableState(_localPlayerIndex, null, false);

        FindObjectOfType<HokmGameSession>()?.RequestPlayCard(card.Id);
    }

    public void ApplyLocalCutImpact(Card card, int cutLevel, bool isCatchingUp = false)
    {
        if (cutLevel <= 0 || isCatchingUp) return;

        var targetCard = _tableCards.FirstOrDefault(tc => tc.GetComponent<CardView>()?.Card.Id == card.Id);
        if (targetCard != null)
        {
            float targetScale = cutLevel == 1 ? 1.3f : 1.5f;
            LeanTween.scale(targetCard, Vector3.one * targetScale, 0.1f).setEaseOutQuad().setOnComplete(() =>
                LeanTween.scale(targetCard, Vector3.one, 0.2f).setEaseOutBounce());
        }

        UIShakeTest.Instance?.PlayShake(cutLevel == 1 ? 1.0f : (cutLevel == 2 ? 1.5f : 2.0f));
    }

    #endregion

    #region Table Cleanup & State

    public void CollectCardsToPoint(Vector3 targetPosition, Action onComplete, float delay = 0.5f, bool isCatchingUp = false)
    {
        if (isCatchingUp || _tableCards.Count == 0)
        {
            ClearTableInstant();
            onComplete?.Invoke();
            return;
        }
        StartCoroutine(CollectCardsRoutine(targetPosition, onComplete, delay));
    }

    private IEnumerator CollectCardsRoutine(Vector3 targetPosition, Action onComplete, float delay)
    {
        yield return new WaitForSeconds(delay * 0.7f);

        var validCards = _tableCards.Where(c => c != null && c.gameObject != null).ToList();

        if (validCards.Count == 0)
        {
            ClearTableInstant();
            onComplete?.Invoke();
            yield break;
        }

        Vector3 centerPos = validCards.Aggregate(Vector3.zero, (acc, obj) => acc + obj.transform.position) / validCards.Count;
        float stackDuration = 0.25f;

        foreach (var obj in validCards)
        {
            LeanTween.cancel(obj);

            var interaction = obj.GetComponent<CardInteraction>();
            if (interaction != null) Destroy(interaction);

            obj.transform.SetAsLastSibling();
            LeanTween.move(obj, centerPos, stackDuration).setEaseOutBack();
            LeanTween.rotateZ(obj, UnityEngine.Random.Range(-5f, 5f), stackDuration).setEaseOutBack();
            LeanTween.scale(obj, Vector3.one * 0.8f, stackDuration).setEaseOutBack();
        }

        yield return new WaitForSeconds(stackDuration + 0.1f);

        try { HokmAudioManager.Instance?.PlayTrickEnd(); } catch { }

        float flyDuration = 0.3f;

        foreach (var obj in validCards)
        {
            if (obj == null) continue;
            LeanTween.move(obj, targetPosition, flyDuration).setEaseInBack();
            LeanTween.scale(obj, Vector3.zero, flyDuration).setEaseInBack();
            LeanTween.rotateZ(obj, obj.transform.localEulerAngles.z + UnityEngine.Random.Range(-20f, 20f), flyDuration).setEaseInBack();
        }

        yield return new WaitForSeconds(flyDuration);

        foreach (var obj in validCards)
        {
            if (obj != null)
            {
                LeanTween.cancel(obj);
                _tableCards.Remove(obj);
                Destroy(obj);
            }
        }

        onComplete?.Invoke();
    }

    public void ClearTableCards(float delay = 0.5f, bool isCatchingUp = false)
    {
        if (isCatchingUp) ClearTableInstant();
        else LeanTween.delayedCall(gameObject, delay, ClearTableInstant);
    }

    private void ClearTableInstant()
    {
        foreach (var obj in _tableCards.Where(o => o != null))
        {
            LeanTween.cancel(obj);
            Destroy(obj);
        }
        _tableCards.Clear();
    }

    public void ClearAll()
    {
        _isLocalTurn = false;
        _playableCardIds.Clear();

        // پاکسازی بی‌رحمانه دسته کارت نمایشی در زمان دیسکانکت/ریست
        _dealtCardsCounter = 0;
        if (_dynamicDeckVisual != null)
        {
            LeanTween.cancel(_dynamicDeckVisual.gameObject);
            Destroy(_dynamicDeckVisual.gameObject);
            _dynamicDeckVisual = null;
        }

        for (int i = 0; i < 4; i++)
        {
            foreach (var cv in _handCards[i].Where(c => c != null))
            {
                LeanTween.cancel(cv.gameObject);
                Destroy(cv.gameObject);
            }
            _handCards[i].Clear();
        }
        ClearTableInstant();
    }

    public void UpdatePlayableState(int playerIndex, List<Card> playableCards, bool isMyTurn)
    {
        if (playerIndex != _localPlayerIndex) return;

        _isLocalTurn = isMyTurn;
        _playableCardIds.Clear();

        if (isMyTurn && playableCards != null)
            _playableCardIds.UnionWith(playableCards.Select(c => c.Id));

        foreach (var cv in _handCards[playerIndex].Where(c => c != null))
        {
            bool canPlay = isMyTurn && _playableCardIds.Contains(cv.Card.Id);
            cv.SetPlayable(canPlay);

            var interaction = cv.GetComponent<CardInteraction>();
            if (interaction != null)
            {
                interaction.SetPlayable(canPlay);
                if (!isMyTurn && interaction.IsSelected) interaction.Deselect();
            }
            else
            {
                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.color = canPlay ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
            }
        }
        RepositionHand(playerIndex, false);
    }

    public void ReorderHand(int playerIndex, List<Card> sortedCards, bool isCatchingUp = false)
    {
        if (isCatchingUp && _dynamicDeckVisual != null)
        {
            LeanTween.cancel(_dynamicDeckVisual.gameObject);
            Destroy(_dynamicDeckVisual.gameObject);
            _dynamicDeckVisual = null;
            _dealtCardsCounter = 0;
        }
        // ۱. فیلتر کردن قطعی ارجاعات مرده و نال برای جلوگیری از کرش خطوط بعدی
        var hand = _handCards[playerIndex].Where(cv => cv != null && cv.gameObject != null && cv.Card != null).ToList();

        if (playerIndex == _localPlayerIndex)
        {
            foreach (var inter in hand.Select(cv => cv.GetComponent<CardInteraction>()).Where(i => i != null && i.IsSelected))
                inter.Deselect();
        }

        var sorted = sortedCards.Select(card =>
        {
            // جستجوی امن با چک کردن نال بودن کامپوننت‌ها
            int idx = hand.FindIndex(cv => cv != null && cv.Card != null && cv.Card.Id == card.Id);
            if (idx != -1)
            {
                var cv = hand[idx];
                hand.RemoveAt(idx);
                return cv;
            }

            // جستجوی امن روی میز با استفاده از عملگر null-conditional برای جلوگیری از کرش کچ‌آپ
            var tableObj = _tableCards.FirstOrDefault(tc => tc != null && tc.GetComponent<CardView>()?.Card?.Id == card.Id);
            if (tableObj != null)
            {
                _tableCards.Remove(tableObj);
                var cv = tableObj.GetComponent<CardView>();
                if (playerIndex == _localPlayerIndex && cv.GetComponent<CardInteraction>() == null)
                {
                    var interaction = cv.gameObject.AddComponent<CardInteraction>();
                    interaction.Setup(cv, tableDropZone, canvas);
                    interaction.OnCardPlayed += HandleCardPlayed;
                }
                return cv;
            }

            return null;
        }).Where(cv => cv != null).ToList();

        // ۲. حالا که متد کرش نمی‌کند، این بخش با موفقیت تمام کارت‌های اضافی دست‌های قبل را نابود می‌کند
        foreach (var extraCard in hand.Where(c => c != null && c.gameObject != null))
        {
            LeanTween.cancel(extraCard.gameObject);
            Destroy(extraCard.gameObject);
        }

        _handCards[playerIndex] = sorted;
        RepositionHand(playerIndex, isCatchingUp);
    }

    public void ResetForNewRound(bool isCatchingUp = false)
    {
        _isLocalTurn = false;
        _playableCardIds.Clear();

        foreach (var cv in _handCards[_localPlayerIndex].Where(c => c != null))
        {
            cv.SetPlayable(false);
            var interaction = cv.GetComponent<CardInteraction>();
            if (interaction != null)
            {
                interaction.SetPlayable(false);
                if (interaction.IsSelected) interaction.Deselect();
            }
            else
            {
                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.color = Color.white;
            }
        }
        RepositionHand(_localPlayerIndex, isCatchingUp);
    }

    public CardView RemoveCard(int playerIndex, Card card)
    {
        var hand = _handCards[playerIndex];
        int idx = hand.FindIndex(cv => cv.Card.Id == card.Id);
        if (idx == -1) return null;

        var target = hand[idx];
        hand.RemoveAt(idx);
        return target;
    }

    public CardView GetCardView(int playerIndex, Card card) => _handCards[playerIndex].FirstOrDefault(cv => cv.Card.Id == card.Id);
    public List<CardView> GetHand(int playerIndex) => _handCards[playerIndex];

    #endregion

    #region UI Testing & Debugging

    [Header("=== Debug & Testing ===")]
    [SerializeField] private bool enableTestMode = true;

    public void UI_TestDealCards()
    {
        if (!enableTestMode) return;

        StopAllCoroutines();
        StartCoroutine(TestDealRoutine());
    }

    public void UI_ClearAllCards()
    {
        if (!enableTestMode) return;

        StopAllCoroutines();
        ClearAll();
    }

    private IEnumerator TestDealRoutine()
    {
        ClearAll();
        Initialize(0);

        int dummyCardId = 1;

        for (int p = 0; p < 4; p++)
        {
            List<Card> fakeCards = new List<Card>();
            for (int i = 0; i < 5; i++)
            {
                fakeCards.Add(Card.FromId(dummyCardId));
                dummyCardId = (dummyCardId % 52) + 1;
            }

            bool isFaceUp = (p == 0);
            StartCoroutine(DealCardsToPlayer(p, fakeCards, isFaceUp));

            yield return new WaitForSeconds(dealDuration + (5 * delayBetweenCards));
        }

        Debug.Log("<color=cyan>[CardDealAnimator] Test Deal Complete!</color>");
    }

    #endregion
}