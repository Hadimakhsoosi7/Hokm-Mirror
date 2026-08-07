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
    [SerializeField] private RectTransform tableDropZone;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Transform[] tableSlots = new Transform[4];
    [SerializeField] private RectTransform anchorReference;

    [Header("=== Animation Settings ===")]
    [SerializeField] private float dealDuration = 0.3f;
    [SerializeField] private float delayBetweenCards = 0.1f;
    [SerializeField] private LeanTweenType dealEase = LeanTweenType.easeOutQuad;

    [Header("=== Radial Fan Settings ===")]
    [SerializeField] private Transform[] handCenters = new Transform[4];
    [SerializeField] private float fanRadius = 800f; // Base radius used at Reference Resolution
    [SerializeField] private float cardSpacingAngle = 6f;
    [SerializeField] private float maxFanAngle = 90f;

    [Header("=== Responsiveness Settings ===")]
    [Tooltip("Match this to your Canvas Scaler reference resolution (X or Y depending on your match settings)")]
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private bool scaleByHeight = true; // Use Height ratio if Match=1, Width ratio if Match=0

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

    /// <summary>
    /// Calculates a scaled fan radius based on the current canvas dimensions.
    /// </summary>
    private float GetResponsiveFanRadius()
    {
        if (canvas == null) return fanRadius;

        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        if (canvasRect == null) return fanRadius;

        // Calculate scale ratio depending on landscape/portrait setup or Canvas Scaler matching
        if (scaleByHeight)
        {
            return fanRadius * (canvasRect.rect.height / referenceResolution.y);
        }
        else
        {
            return fanRadius * (canvasRect.rect.width / referenceResolution.x);
        }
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

    private void EvaluateFanWorld(int playerIndex, int cardIndex, int totalCards, out Vector3 worldPos, out float worldRotZ)
    {
        int seat = ToSeatIndex(playerIndex);
        Transform center = handCenters[seat];

        if (totalCards <= 1)
        {
            worldPos = center.position;
            worldRotZ = center.eulerAngles.z;
            return;
        }

        float stepAngle = Mathf.Min(cardSpacingAngle, maxFanAngle / (totalCards - 1));
        float totalAngle = stepAngle * (totalCards - 1);
        float startAngle = -totalAngle / 2f;

        float currentAngle = startAngle + (cardIndex * stepAngle);

        // Get the dynamically scaled radius for the current resolution
        float currentFanRadius = GetResponsiveFanRadius();

        float x = Mathf.Sin(currentAngle * Mathf.Deg2Rad) * currentFanRadius;
        float y = Mathf.Cos(currentAngle * Mathf.Deg2Rad) * currentFanRadius - currentFanRadius;
        Vector3 localPos = new Vector3(x, y, 0);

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
        if (cards == null || cards.Count == 0 || deckSpawnPoint == null) yield break;

        int seat = ToSeatIndex(playerIndex);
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

        float currentFanRadius = GetResponsiveFanRadius();

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            GameObject cardObj = hand[i].gameObject;
            LeanTween.cancel(cardObj);

            cardObj.transform.SetSiblingIndex(i);

            EvaluateFanWorld(playerIndex, i, totalCards, out var worldTarget, out var targetRot);

            if (shouldPopUp && _playableCardIds.Contains(hand[i].Card.Id))
            {
                Vector3 upDirection = Quaternion.Euler(0, 0, targetRot) * Vector3.up;
                float popUpAmount = currentFanRadius * 0.05f;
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

            Destroy(interaction);
        }

        if (isCatchingUp)
        {
            cardObj.transform.SetPositionAndRotation(slot.position, Quaternion.Euler(0, 0, slot.eulerAngles.z));
            cardObj.transform.localScale = Vector3.one;
        }
        else
        {
            if (cutLevel == 0)
            {
                // حالت عادی: حرکت نرم و استاندارد
                float moveDur = 0.3f;
                LeanTween.move(cardObj, slot.position, moveDur).setEaseOutCubic();
                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, moveDur).setEaseOutCubic();
                LeanTween.scale(cardObj, Vector3.one, moveDur).setEaseOutCubic();
            }
            else
            {
                // حالت برش (Cut): حس وزن، ارتفاع گرفتن و کوبیده شدن روی میز
                float liftDuration = 0.15f; // زمان بالا آمدن کارت
                float slamDuration = 0.1f;  // زمان کوبیده شدن (بسیار سریع)

                // بر اساس سطح برش، کارت رو بزرگتر می‌کنیم تا حس خطر بیشتری بده
                float targetScale = cutLevel == 1 ? 1.4f : 1.7f;
                float extraSpin = cutLevel == 1 ? 15f : 25f;

                // نقطه میانی برای ایجاد مکث در هوا
                Vector3 midPoint = Vector3.Lerp(cardObj.transform.position, slot.position, 0.4f);

                // فاز دوم: کوبیدن کارت روی میز با شتاب بالا (Impact)
                LeanTween.move(cardObj, slot.position, slamDuration).setEaseInExpo();
                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, slamDuration).setEaseInExpo();
                LeanTween.scale(cardObj, Vector3.one, slamDuration).setEaseInExpo().setOnComplete(() =>
                {
                    // بازخورد فیزیکی کارت اصلی و دوربین
                    UIShakeTest.Instance?.PlayShake(cutLevel == 1 ? 1.0f : (cutLevel == 2 ? 1.5f : 2.0f));
                    LeanTween.scale(cardObj, Vector3.one * 1.05f, 0.05f).setLoopPingPong(1);

                    // افکت شوک (Shockwave) روی کارت‌های میز
                    foreach (var tableCard in _tableCards)
                    {
                        if (tableCard == null || tableCard == cardObj) continue;

                        // متوقف کردن انیمیشن‌های احتمالی قبلی روی این کارت‌ها
                        LeanTween.cancel(tableCard);

                        Vector3 originalPos = tableCard.transform.position;
                        float originalRot = tableCard.transform.eulerAngles.z;

                        float shockTime = 0.05f;  // زمان بسیار کوتاه برای پرتاب شدن
                        float settleTime = 0.25f; // زمان برگشتن روی میز با حالت فنری

                        // یک جهت پرتاب رندوم اما ریز (پخش شدن روی میز) + کمی حرکت به سمت بالا (Y)
                        Vector2 randomKick = UnityEngine.Random.insideUnitCircle * 20f;
                        Vector3 kickPos = originalPos + new Vector3(randomKick.x, randomKick.y + 15f, 0);

                        // چرخش نامنظم
                        float kickRot = originalRot + UnityEngine.Random.Range(-15f, 15f);

                        // پرش سریع (Position)
                        LeanTween.move(tableCard, kickPos, shockTime).setEaseOutExpo().setOnComplete(() => {
                            LeanTween.move(tableCard, originalPos, settleTime).setEaseOutBounce();
                        });

                        // چرخش سریع (Rotation)
                        LeanTween.rotateZ(tableCard, kickRot, shockTime).setEaseOutExpo().setOnComplete(() => {
                            LeanTween.rotateZ(tableCard, originalRot, settleTime).setEaseOutBounce();
                        });

                        // بزرگ شدن سریع (القای حس ارتفاع گرفتن از میز)
                        LeanTween.scale(tableCard, Vector3.one * 1.15f, shockTime).setEaseOutExpo().setOnComplete(() => {
                            LeanTween.scale(tableCard, Vector3.one, settleTime).setEaseOutBounce();
                        });
                    }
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

        FindObjectOfType<HokmGameSession>()?.RequestPlayCard(card.Id);

        UpdatePlayableState(_localPlayerIndex, null, false);
    }

    /*public void ApplyLocalCutImpact(Card card, int cutLevel, bool isCatchingUp = false)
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
    }*/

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
            cv.SetFaceUp(false); // Quick fix if required, preserved logic from context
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

    public void UI_TestGiveCardForCut()
    {
        if (!enableTestMode) return;

        // پاک کردن میز قبلی برای اینکه شلوغ نشه
        ClearTableInstant();

        // چیدن کارت موقت برای ۳ بازیکن دیگر روی میز
        for (int i = 1; i < 4; i++)
        {
            Transform slot = GetTableSlot(i);
            if (slot != null)
            {
                Card dummyTableCard = Card.FromId(UnityEngine.Random.Range(1, 14));
                Transform p = cardParent != null ? cardParent : deckSpawnPoint.parent;

                CardView tableCv = Instantiate(cardPrefab, p);
                if (tableCv.GetComponent<CanvasGroup>() == null) tableCv.gameObject.AddComponent<CanvasGroup>();

                RectTransform tableRt = tableCv.GetComponent<RectTransform>();
                ResetAnchorsForAnimation(tableRt);

                // قرار دادن کارت مستقیماً در جایگاه حریف روی میز
                tableRt.position = slot.position;
                tableRt.rotation = Quaternion.Euler(0, 0, slot.eulerAngles.z);
                tableRt.localScale = Vector3.one;

                tableCv.Init(dummyTableCard, cardSpriteData, true);
                _tableCards.Add(tableCv.gameObject);
            }
        }

        // دادن یک کارت به بازیکن لوکال برای اجرای برش
        Card dummyCard = Card.FromId(UnityEngine.Random.Range(1, 14));
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;

        CardView cv = Instantiate(cardPrefab, parent);
        if (cv.GetComponent<CanvasGroup>() == null) cv.gameObject.AddComponent<CanvasGroup>();

        RectTransform rt = cv.GetComponent<RectTransform>();
        ResetAnchorsForAnimation(rt);

        rt.position = handCenters[0] != null ? handCenters[0].position : deckSpawnPoint.position;
        rt.localScale = Vector3.one;

        cv.Init(dummyCard, cardSpriteData, true);
        _handCards[_localPlayerIndex].Add(cv);

        var interaction = cv.gameObject.GetComponent<CardInteraction>();
        if (interaction == null) interaction = cv.gameObject.AddComponent<CardInteraction>();

        interaction.Setup(cv, tableDropZone, canvas);

        interaction.OnCardPlayed += (inter) =>
        {
            PlayCardVisualCore(_localPlayerIndex, inter.CardView.Card, true, 1, false);
        };

        _isLocalTurn = true;
        _playableCardIds.Add(dummyCard.Id);
        cv.SetPlayable(true);
        interaction.SetPlayable(true);

        RepositionHand(_localPlayerIndex, false);
    }

    private IEnumerator TestDealRoutine()
    {
        ClearAll();
        Initialize(0);

        int dummyCardId = 1;

        for (int p = 0; p < 4; p++)
        {
            List<Card> fakeCards = new List<Card>();

            for (int i = 0; i < 13; i++)
            {
                fakeCards.Add(Card.FromId(dummyCardId));
                dummyCardId = (dummyCardId % 52) + 1;
            }

            bool isFaceUp = (p == 0);
            StartCoroutine(DealCardsToPlayer(p, fakeCards, isFaceUp));
            yield return new WaitForSeconds(dealDuration + (fakeCards.Count * delayBetweenCards));
        }

        Debug.Log("<color=cyan>[CardDealAnimator] Test Deal Complete with 13 Cards!</color>");
    }

    #endregion
}