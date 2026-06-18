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
    //[SerializeField] private SplineContainer[] handSplines;
    [SerializeField] private RectTransform tableDropZone;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Transform[] tableSlots = new Transform[4];
    [SerializeField] private RectTransform anchorReference;

    [Header("=== Animation Settings ===")]
    [SerializeField] private float dealDuration = 0.3f;
    [SerializeField] private float delayBetweenCards = 0.1f;
    [SerializeField] private LeanTweenType dealEase = LeanTweenType.easeOutQuad;

    // این متغیرها را جایگزین کن:
    [Header("=== Radial Fan Settings ===")]
    [SerializeField] private Transform[] handCenters = new Transform[4]; // مرکز دست هر بازیکن (می‌تواند همان آبجکت‌های قبلی اسپلاین باشد)
    [SerializeField] private float fanRadius = 800f; // شعاع دایره (هرچه بیشتر، قوس صاف‌تر)
    [SerializeField] private float cardSpacingAngle = 6f; // فاصله زاویه‌ای بین هر کارت
    [SerializeField] private float maxFanAngle = 90f; // حداکثر بازشدگی دست (برای جلوگیری از دایره شدن کامل وقتی ۱۳ کارت داریم)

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

    private void EvaluateFanWorld(int playerIndex, int cardIndex, int totalCards, out Vector3 worldPos, out float worldRotZ)
    {
        int seat = ToSeatIndex(playerIndex);
        Transform center = handCenters[seat];

        // اگر فقط یک کارت داریم، دقیقاً در مرکز قرار می‌گیرد
        if (totalCards <= 1)
        {
            worldPos = center.position;
            worldRotZ = center.eulerAngles.z;
            return;
        }

        // محاسبه زاویه‌ها برای ایجاد شکل بادبزن
        float stepAngle = Mathf.Min(cardSpacingAngle, maxFanAngle / (totalCards - 1));
        float totalAngle = stepAngle * (totalCards - 1);
        float startAngle = -totalAngle / 2f;

        float currentAngle = startAngle + (cardIndex * stepAngle);

        // محاسبه موقعیت محلی روی محیط دایره (بدون تغییر انکر کارت‌ها)
        float x = Mathf.Sin(currentAngle * Mathf.Deg2Rad) * fanRadius;
        float y = Mathf.Cos(currentAngle * Mathf.Deg2Rad) * fanRadius - fanRadius;
        Vector3 localPos = new Vector3(x, y, 0);

        // تبدیل به فضای جهانی با توجه به موقعیت و چرخش بازیکن (پایین، بالا، چپ، راست)
        worldPos = center.TransformPoint(localPos);
        worldRotZ = center.eulerAngles.z - currentAngle;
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
        // حذف handSplines از شرط
        if (cards == null || cards.Count == 0 || deckSpawnPoint == null) yield break;

        int seat = ToSeatIndex(playerIndex);
        // خط مربوط به SplineContainer کاملاً حذف شد
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);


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

            bool isVeryLastCardOfDeck = (!isCatchingUp && _dealtCardsCounter + i + 1 == 52);

            if (isVeryLastCardOfDeck && _dynamicDeckVisual != null)
            {

                cv = _dynamicDeckVisual;
                _dynamicDeckVisual = null;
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

        for (int i = 0; i < newlySpawnedCards.Count; i++)
        {
            CardView cv = newlySpawnedCards[i];

            if (faceUp || debugShowAllFaceUp)
                cv.SetFaceUp(true);

            int indexOfCard = _handCards[playerIndex].IndexOf(cv);
            int totalCards = _handCards[playerIndex].Count;

            EvaluateFanWorld(playerIndex, indexOfCard, totalCards, out var worldTarget, out var targetRot);
            Vector3 localTarget = parent.InverseTransformPoint(worldTarget);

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

            _dealtCardsCounter += cards.Count;

            if (_dealtCardsCounter >= 52)
            {
                _dealtCardsCounter = 0;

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
        List<CardView> hand = _handCards[playerIndex];
        float animDuration = isCatchingUp ? 0f : 0.25f;
        int totalCards = hand.Count;

        bool shouldPopUp = playerIndex == _localPlayerIndex &&
                           _isLocalTurn &&
                           _playableCardIds.Count > 0 &&
                           _playableCardIds.Count < hand.Count;

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            GameObject cardObj = hand[i].gameObject;
            LeanTween.cancel(cardObj);

            cardObj.transform.SetSiblingIndex(i);

            EvaluateFanWorld(playerIndex, i, totalCards, out var worldTarget, out var targetRot);

            if (shouldPopUp && _playableCardIds.Contains(hand[i].Card.Id))
            {
                // استفاده از درصدی از شعاع به جای عدد ثابت (Responsive PopUp)
                Vector3 upDirection = Quaternion.Euler(0, 0, targetRot) * Vector3.up;
                float popUpAmount = fanRadius * 0.05f; // ۵ درصد از شعاع بادبزن
                worldTarget += upDirection * popUpAmount;
            }

            if (isCatchingUp)
            {
                cardObj.transform.SetPositionAndRotation(worldTarget, Quaternion.Euler(0, 0, targetRot));
                cardObj.transform.localScale = Vector3.one;
            }
            else
            {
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

            bool showAsDisabled = isMyTurn && !_playableCardIds.Contains(cv.Card.Id);

            cv.SetPlayable(!showAsDisabled);

            var interaction = cv.GetComponent<CardInteraction>();
            if (interaction != null)
            {
                interaction.SetPlayable(canPlay);

                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                    img.color = showAsDisabled ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;

                if (!isMyTurn && interaction.IsSelected) interaction.Deselect();
            }
            else
            {
                var img = cv.GetComponent<UnityEngine.UI.Image>();
                if (img != null)
                    img.color = showAsDisabled ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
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
        var hand = _handCards[playerIndex].Where(cv => cv != null && cv.gameObject != null && cv.Card != null).ToList();

        if (playerIndex == _localPlayerIndex)
        {
            foreach (var inter in hand.Select(cv => cv.GetComponent<CardInteraction>()).Where(i => i != null && i.IsSelected))
                inter.Deselect();
        }

        var sorted = sortedCards.Select(card =>
        {
            int idx = hand.FindIndex(cv => cv != null && cv.Card != null && cv.Card.Id == card.Id);
            if (idx != -1)
            {
                var cv = hand[idx];
                hand.RemoveAt(idx);
                return cv;
            }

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

            // ۱. تعداد کارت‌ها را از ۵ به ۱۳ تغییر می‌دهیم
            for (int i = 0; i < 13; i++)
            {
                fakeCards.Add(Card.FromId(dummyCardId));
                dummyCardId = (dummyCardId % 52) + 1;
            }

            bool isFaceUp = (p == 0);
            StartCoroutine(DealCardsToPlayer(p, fakeCards, isFaceUp));

            // ۲. زمان انتظار برای بازیکن بعدی را بر اساس تعداد کارت‌ها (fakeCards.Count) داینامیک می‌کنیم
            yield return new WaitForSeconds(dealDuration + (fakeCards.Count * delayBetweenCards));
        }

        Debug.Log("<color=cyan>[CardDealAnimator] Test Deal Complete with 13 Cards!</color>");
    }

    #endregion
}