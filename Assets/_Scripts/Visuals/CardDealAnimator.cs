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

    [Header("=== Playable Card Spacing ===")]
    [Tooltip("Hands at or below this size keep their normal spacing.")]
    [SerializeField, Min(1)] private int playableSpacingMinHandSize = 8;
    [Tooltip("Maximum extra weight given to gaps between adjacent playable cards.")]
    [SerializeField, Range(1f, 2f)] private float playableGapMultiplier = 1.65f;
    [Tooltip("Extra breathing room where a playable group meets a disabled card.")]
    [SerializeField, Range(1f, 2f)] private float playableBoundaryGapMultiplier = 1.45f;
    [SerializeField, Min(0.05f)] private float playableSpacingAnimDuration = 0.32f;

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
    private HokmGameSession _session;
    private Coroutine _collectCardsCoroutine;
    private int _presentationGeneration;
    private bool _catchUpVisualMode;

    private void Awake()
    {
        for (int i = 0; i < 4; i++) _handCards[i] = new List<CardView>();
    }

    private void OnEnable()
    {
        BindToSession();
    }

    private void Start()
    {
        BindToSession();
    }

    private void Update()
    {
        if (_session == null)
        {
            BindToSession();
            return;
        }

        if (_session.IsCatchingUp)
        {
            BeginCatchUpVisualMode();
        }
        else if (_dynamicDeckVisual != null &&
                 (_session.CurrentPhase == GamePhase.Playing ||
                  _session.CurrentPhase == GamePhase.RoundOver ||
                  _session.CurrentPhase == GamePhase.MatchOver))
        {
            // Safety net for a presentation that began before/during catch-up.
            // Once dealing has authoritatively ended, no deck-back may remain.
            RemoveDynamicDeckVisual();
        }
    }

    private void OnDisable()
    {
        UnbindFromSession();
        InvalidatePendingPresentation();
    }

    public void Initialize(int localPlayerIndex)
    {
        _localPlayerIndex = localPlayerIndex;
        if (_session == null) BindToSession();
    }

    private void BindToSession()
    {
        HokmGameSession resolvedSession = FindFirstObjectByType<HokmGameSession>();
        if (resolvedSession == _session) return;

        UnbindFromSession();
        _session = resolvedSession;

        if (_session != null)
        {
            _session.OnCatchupCompletedEvent += HandleCatchUpCompleted;
            _session.OnDealAllDone += HandleDealAllDone;
            _session.OnTurnChanged += HandleTurnChanged;
            _localPlayerIndex = _session.MyPlayerIndex;
        }
    }

    private void UnbindFromSession()
    {
        if (_session != null)
        {
            _session.OnCatchupCompletedEvent -= HandleCatchUpCompleted;
            _session.OnDealAllDone -= HandleDealAllDone;
            _session.OnTurnChanged -= HandleTurnChanged;
        }

        _session = null;
    }

    private void BeginCatchUpVisualMode()
    {
        if (_catchUpVisualMode) return;

        _catchUpVisualMode = true;
        InvalidatePendingPresentation();
        RemoveDynamicDeckVisual();
        ClearTableInstant();
    }

    private void HandleCatchUpCompleted()
    {
        _catchUpVisualMode = false;
        // Liars hands are not in session.Players; LiarsTableUI rebuilds them.
        if (_session != null && _session.IsLiarsMode) return;
        RebuildFromAuthoritativeState();
    }

    private void HandleDealAllDone()
    {
        // The old 52-card presentation counter is intentionally not the source
        // of truth here. Catch-up may rebuild the first five cards and leave
        // only 47 animated cards, so that counter can never reach 52.
        RemoveDynamicDeckVisual();
    }

    private void HandleTurnChanged(int activePlayerIndex)
    {
        ApplyTurnIndicatorState(activePlayerIndex);
    }

    private int GetActiveTurnPlayerIndex()
    {
        if (_session == null ||
            (_session.CurrentPhase != GamePhase.Playing && _session.CurrentPhase != GamePhase.LiarsPlaying))
            return -1;

        int activePlayerIndex = _session.CurrentTurnIndex;
        return activePlayerIndex >= 0 && activePlayerIndex < _handCards.Length
            ? activePlayerIndex
            : -1;
    }

    /// <summary>
    /// Shows the optional blue light on every card owned by the player whose
    /// turn it is, and hides it from every other hand.
    /// </summary>
    private void ApplyTurnIndicatorState(int activePlayerIndex)
    {
        for (int playerIndex = 0; playerIndex < _handCards.Length; playerIndex++)
        {
            bool isActiveHand = playerIndex == activePlayerIndex;
            foreach (CardView cardView in _handCards[playerIndex])
            {
                if (cardView != null)
                    cardView.SetTurnIndicatorActive(isActiveHand);
            }
        }
    }

    private void InvalidatePendingPresentation()
    {
        unchecked
        {
            _presentationGeneration++;
            if (_presentationGeneration <= 0) _presentationGeneration = 1;
        }

        LeanTween.cancel(gameObject);

        if (_collectCardsCoroutine != null)
        {
            StopCoroutine(_collectCardsCoroutine);
            _collectCardsCoroutine = null;
        }

        if (_dynamicDeckVisual != null)
        {
            LeanTween.cancel(_dynamicDeckVisual.gameObject);
        }

        for (int playerIndex = 0; playerIndex < _handCards.Length; playerIndex++)
        {
            foreach (CardView cardView in _handCards[playerIndex])
            {
                if (cardView != null) LeanTween.cancel(cardView.gameObject);
            }
        }

        foreach (GameObject tableCard in _tableCards)
        {
            if (tableCard != null) LeanTween.cancel(tableCard);
        }
    }

    private bool IsPresentationCurrent(int generation)
    {
        return generation == _presentationGeneration;
    }

    private void RemoveDynamicDeckVisual()
    {
        if (_dynamicDeckVisual == null) return;

        LeanTween.cancel(_dynamicDeckVisual.gameObject);
        _dynamicDeckVisual.gameObject.SetActive(false);
        Destroy(_dynamicDeckVisual.gameObject);
        _dynamicDeckVisual = null;
        _dealtCardsCounter = 0;
    }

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

        EvaluateFanWorldAtAngle(playerIndex, currentAngle, out worldPos, out worldRotZ);
    }

    private void EvaluateFanWorldAtAngle(int playerIndex, float angle, out Vector3 worldPos, out float worldRotZ)
    {
        int seat = ToSeatIndex(playerIndex);
        Transform center = handCenters[seat];

        // Get the dynamically scaled radius for the current resolution
        float currentFanRadius = GetResponsiveFanRadius();

        float x = Mathf.Sin(angle * Mathf.Deg2Rad) * currentFanRadius;
        float y = Mathf.Cos(angle * Mathf.Deg2Rad) * currentFanRadius - currentFanRadius;
        Vector3 localPos = new Vector3(x, y, 0);

        worldPos = center.TransformPoint(localPos);
        worldRotZ = center.eulerAngles.z - angle;
    }

    private float[] BuildFanAngles(List<CardView> hand, bool expandPlayableGaps)
    {
        int totalCards = hand.Count;
        float[] angles = new float[totalCards];
        if (totalCards <= 1) return angles;

        float stepAngle = Mathf.Min(cardSpacingAngle, maxFanAngle / (totalCards - 1));
        float totalAngle = stepAngle * (totalCards - 1);
        float startAngle = -totalAngle * 0.5f;

        for (int i = 0; i < totalCards; i++)
            angles[i] = startAngle + (i * stepAngle);

        if (!expandPlayableGaps || totalCards < playableSpacingMinHandSize)
            return angles;

        // The effect ramps in after seven cards. All angles are normalized back
        // into the original span, so the two outer cards never move.
        float crowding = Mathf.InverseLerp(
            playableSpacingMinHandSize - 1f,
            playableSpacingMinHandSize + 2f,
            totalCards);
        float expandedGapWeight = Mathf.Lerp(1f, playableGapMultiplier, crowding);
        float boundaryGapWeight = Mathf.Lerp(1f, playableBoundaryGapMultiplier, crowding);
        float totalWeight = 0f;

        for (int i = 0; i < totalCards - 1; i++)
            totalWeight += GetGapWeight(hand[i], hand[i + 1], expandedGapWeight, boundaryGapWeight);

        float accumulatedWeight = 0f;

        angles[0] = startAngle;
        for (int i = 1; i < totalCards; i++)
        {
            accumulatedWeight += GetGapWeight(
                hand[i - 1],
                hand[i],
                expandedGapWeight,
                boundaryGapWeight);
            angles[i] = startAngle + (totalAngle * accumulatedWeight / totalWeight);
        }

        // Avoid even tiny floating-point drift on the right edge of the fan.
        angles[totalCards - 1] = startAngle + totalAngle;
        return angles;
    }

    private float GetGapWeight(
        CardView leftCard,
        CardView rightCard,
        float expandedGapWeight,
        float boundaryGapWeight)
    {
        bool leftPlayable = IsPlayable(leftCard);
        bool rightPlayable = IsPlayable(rightCard);

        if (leftPlayable && rightPlayable) return expandedGapWeight;
        if (leftPlayable != rightPlayable) return boundaryGapWeight;
        return 1f;
    }

    private bool IsPlayable(CardView cardView)
    {
        return cardView != null &&
               cardView.Card != null &&
               _playableCardIds.Contains(cardView.Card.Id);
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

        if (isCatchingUp) BeginCatchUpVisualMode();

        int seat = ToSeatIndex(playerIndex);
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        bool isLocalPlayer = (playerIndex == _localPlayerIndex);

        if (isCatchingUp)
        {
            RemoveDynamicDeckVisual();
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
                rt.localScale = Vector3.one * 0.5f;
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

        int totalCards = _handCards[playerIndex].Count;

        for (int i = 0; i < totalCards; i++)
        {
            CardView cv = _handCards[playerIndex][i];
            bool isNewCard = newlySpawnedCards.Contains(cv);

            if (isNewCard && (faceUp || debugShowAllFaceUp))
                cv.SetFaceUp(true);

            EvaluateFanWorld(playerIndex, i, totalCards, out var worldTarget, out var targetRot);

            if (isCatchingUp)
            {
                cv.transform.SetPositionAndRotation(worldTarget, Quaternion.Euler(0, 0, targetRot));
                cv.transform.localScale = Vector3.one;
            }
            else
            {
                LeanTween.cancel(cv.gameObject);

                if (isNewCard)
                {
                    int newCardIndex = newlySpawnedCards.IndexOf(cv);
                    float delay = newCardIndex * delayBetweenCards;

                    LeanTween.move(cv.gameObject, worldTarget, dealDuration).setDelay(delay).setEase(dealEase);
                    LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setDelay(delay).setEase(dealEase);
                    LeanTween.scale(cv.gameObject, Vector3.one, dealDuration).setDelay(delay).setEase(LeanTweenType.easeOutBack); // افکت پرش نرم

                    LeanTween.delayedCall(cv.gameObject, delay, () => HokmAudioManager.Instance?.PlayCardDeal());
                }
                else
                {
                    LeanTween.move(cv.gameObject, worldTarget, dealDuration).setEase(LeanTweenType.easeOutQuart);
                    LeanTween.rotateZ(cv.gameObject, targetRot, dealDuration).setEase(LeanTweenType.easeOutQuart);
                }
            }
        }

        if (!isCatchingUp)
        {
            _dealtCardsCounter += cards.Count;

            if (_dealtCardsCounter >= 52)
            {
                _dealtCardsCounter = 0;
                if (_dynamicDeckVisual != null)
                {
                    RemoveDynamicDeckVisual();
                }
            }

            float totalWaitTime = (newlySpawnedCards.Count * delayBetweenCards) + dealDuration;
            yield return new WaitForSeconds(totalWaitTime);
        }
    }

    public void RepositionHand(int playerIndex, bool isCatchingUp = false)
    {
        List<CardView> hand = _handCards[playerIndex];
        int totalCards = hand.Count;

        bool shouldExpandPlayableGaps = playerIndex == _localPlayerIndex &&
                                        _isLocalTurn &&
                                        _playableCardIds.Count > 1 &&
                                        _playableCardIds.Count < hand.Count;
        float animDuration = isCatchingUp
            ? 0f
            : shouldExpandPlayableGaps ? playableSpacingAnimDuration : 0.24f;
        float[] fanAngles = BuildFanAngles(hand, shouldExpandPlayableGaps);

        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i] == null) continue;

            GameObject cardObj = hand[i].gameObject;
            LeanTween.cancel(cardObj);

            cardObj.transform.SetSiblingIndex(i);

            Vector3 worldTarget;
            float targetRot;
            if (totalCards <= 1)
                EvaluateFanWorld(playerIndex, i, totalCards, out worldTarget, out targetRot);
            else
                EvaluateFanWorldAtAngle(playerIndex, fanAngles[i], out worldTarget, out targetRot);

            CardInteraction interaction = null;
            if (playerIndex == _localPlayerIndex)
            {
                interaction = hand[i].GetComponent<CardInteraction>();
                if (interaction != null)
                {
                    Transform parent = cardObj.transform.parent;
                    Vector3 localTarget = parent.InverseTransformPoint(worldTarget);
                    Quaternion localRotation = Quaternion.Inverse(parent.rotation) * Quaternion.Euler(0f, 0f, targetRot);
                    interaction.UpdateRestPose(localTarget, localRotation, isCatchingUp);
                }
            }

            if (isCatchingUp)
            {
                cardObj.transform.SetPositionAndRotation(worldTarget, Quaternion.Euler(0, 0, targetRot));
                cardObj.transform.localScale = Vector3.one;
            }
            else
            {
                LeanTween.move(cardObj, worldTarget, animDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.rotateZ(cardObj, targetRot, animDuration).setEase(LeanTweenType.easeInOutCubic);
                LeanTween.scale(cardObj, Vector3.one, animDuration).setEase(LeanTweenType.easeInOutCubic);
            }
        }
    }
    #endregion

    #region Playing Cards (Core Consolidation)

    /// <summary>Raised when a cutting card hits the table, with the player who played it.</summary>
    public event Action<int> OnCutImpact;

    public void PlayRemoteCard(int playerIndex, Card card, bool flipToFaceUp = true, int cutLevel = 0, bool isCatchingUp = false)
        => PlayCardVisualCore(playerIndex, card, flipToFaceUp, cutLevel, isCatchingUp);

    public void ForcePlayLocalCardVisual(Card card, bool isCatchingUp = false)
        => PlayCardVisualCore(_localPlayerIndex, card, false, 0, isCatchingUp);

    /// <summary>Liars: throws a card face down to the player's table slot, shifted by slotOffset.</summary>
    public void PlayCardFaceDown(int playerIndex, Card card, Vector3 slotOffset, bool isCatchingUp = false)
    {
        CardView view = GetCardView(playerIndex, card);
        if (view != null) view.SetFaceUp(false);
        PlayCardVisualCore(playerIndex, card, false, 0, isCatchingUp, slotOffset);
    }

    /// <summary>Raised instead of RequestPlayCard when a local card is dropped in Liars mode.</summary>
    public event Action<Card> OnLiarsCardDropped;

    /// <summary>Removes the deck pile left after a deal that is not 52 cards.</summary>
    public void FinishDeal() => RemoveDynamicDeckVisual();

    private void PlayCardVisualCore(int playerIndex, Card card, bool flipToFaceUp, int cutLevel, bool isCatchingUp,
        Vector3 slotOffset = default)
    {
        if (isCatchingUp) BeginCatchUpVisualMode();

        int presentationGeneration = _presentationGeneration;
        Transform slot = GetTableSlot(playerIndex);
        if (slot == null) return;
        Vector3 slotPosition = slot.position + slotOffset;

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
        // The played card is leaving the hand, so its turn light must stay off
        // even if the interaction below clears the selected state.
        target.SetTurnIndicatorActive(false);

        bool isLocal = playerIndex == _localPlayerIndex;
        bool shouldBeFaceUp = flipToFaceUp || debugShowAllFaceUp;

        if (shouldBeFaceUp && (isLocal || isCatchingUp))
        {
            target.SetFaceUp(true);
        }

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
            cardObj.transform.SetPositionAndRotation(slotPosition, Quaternion.Euler(0, 0, slot.eulerAngles.z));
            cardObj.transform.localScale = Vector3.one;
            cardObj.transform.localRotation = Quaternion.Euler(0, 0, slot.eulerAngles.z);
        }
        else
        {
            if (cutLevel == 0)
            {
                // ==========================================
                // === حالت عادی (حرکت مستقیم و تمیز) ===
                // ==========================================
                float moveDur = 0.4f;

                if (isLocal)
                {
                    LeanTween.move(cardObj, slotPosition, moveDur).setEaseOutQuart();
                    LeanTween.rotateZ(cardObj, slot.eulerAngles.z, moveDur).setEaseOutQuart();
                    LeanTween.scale(cardObj, Vector3.one, moveDur).setEaseOutQuart();
                }
                else
                {
                    LeanTween.move(cardObj, slotPosition, moveDur).setEaseOutQuad();
                    LeanTween.rotateZ(cardObj, slot.eulerAngles.z, moveDur).setEaseOutQuad();
                    LeanTween.scale(cardObj, Vector3.one, moveDur).setEaseOutQuad();

                    if (shouldBeFaceUp)
                    {
                        float flipHalfDuration = 0.08f;
                        LeanTween.rotateY(cardObj, 90f, flipHalfDuration).setEaseInQuad().setOnComplete(() => {
                            if (!IsPresentationCurrent(presentationGeneration) || target == null || cardObj == null) return;
                            target.SetFaceUp(true);
                            LeanTween.rotateY(cardObj, 0f, flipHalfDuration).setEaseOutQuad();
                        });
                    }
                }
            }
            else
            {
                // ==========================================
                // === حالت برش (ارتفاع گرفتن + فشار هوا + کوبیدن) ===
                // ==========================================
                float cutMoveDur = 0.28f; // کمی زمان بیشتر برای دیده شدن افکت ارتفاع

                if (!isLocal && shouldBeFaceUp)
                {
                    float flipHalfDuration = 0.08f;
                    LeanTween.rotateY(cardObj, 90f, flipHalfDuration).setEaseInQuad().setOnComplete(() => {
                        if (!IsPresentationCurrent(presentationGeneration) || target == null || cardObj == null) return;
                        target.SetFaceUp(true);
                        LeanTween.rotateY(cardObj, 0f, flipHalfDuration).setEaseOutQuad();
                    });
                }

                // ۱. افکت ارتفاع: ۴۰ درصد زمان اول بزرگ می‌شود، ۶۰ درصد زمان دوم محکم روی میز کوبیده می‌شود
                float targetScale = cutLevel == 1 ? 1.35f : 1.6f;
                LeanTween.scale(cardObj, Vector3.one * targetScale, cutMoveDur * 0.4f).setEaseOutQuad().setOnComplete(() => {
                    LeanTween.scale(cardObj, Vector3.one, cutMoveDur * 0.6f).setEaseInCubic();
                });

                LeanTween.rotateZ(cardObj, slot.eulerAngles.z, cutMoveDur).setEase(LeanTweenType.easeInCubic);

                // ۲. حرکت اصلی: شتاب گرفتن در انتهای مسیر (کوبیده شدن)
                LeanTween.move(cardObj, slotPosition, cutMoveDur).setEase(LeanTweenType.easeInCubic).setOnComplete(() =>
                {
                    if (!IsPresentationCurrent(presentationGeneration) || cardObj == null) return;

                    // لرزش دوربین دقیقا در لحظه اصابت فیزیکی
                    UIShakeTest.Instance?.PlayShake(cutLevel == 1 ? 0.8f : 1.2f);
                    OnCutImpact?.Invoke(playerIndex);

                    // پرش ریز خود کارت بعد از ضربه
                    LeanTween.scale(cardObj, Vector3.one * 1.05f, 0.05f).setLoopPingPong(1);
                });

                // ۳. تریک طلایی (فشار هوا): اجرای شوک روی سایر کارت‌ها ۰.۰۷ ثانیه "قبل" از برخورد
                float preImpactTime = 0.07f;
                LeanTween.delayedCall(cardObj, cutMoveDur - preImpactTime, () =>
                {
                    if (!IsPresentationCurrent(presentationGeneration) || cardObj == null) return;

                    foreach (var tableCard in _tableCards)
                    {
                        if (tableCard == null || tableCard == cardObj) continue;
                        LeanTween.cancel(tableCard);

                        Vector3 originalPos = tableCard.transform.position;
                        float originalRot = tableCard.transform.eulerAngles.z;

                        float shockTime = 0.08f;
                        float settleTime = 0.35f;

                        Vector2 randomKick = UnityEngine.Random.insideUnitCircle * (cutLevel == 1 ? 12f : 18f);
                        Vector3 kickPos = originalPos + new Vector3(randomKick.x, randomKick.y, 0);
                        float kickRot = originalRot + UnityEngine.Random.Range(-10f, 10f);

                        LeanTween.move(tableCard, kickPos, shockTime).setEaseOutQuad().setOnComplete(() => {
                            LeanTween.move(tableCard, originalPos, settleTime).setEaseOutBack();
                        });
                        LeanTween.rotateZ(tableCard, kickRot, shockTime).setEaseOutQuad().setOnComplete(() => {
                            LeanTween.rotateZ(tableCard, originalRot, settleTime).setEaseOutBack();
                        });
                        LeanTween.scale(tableCard, Vector3.one * 1.08f, shockTime).setEaseOutQuad().setOnComplete(() => {
                            LeanTween.scale(tableCard, Vector3.one, settleTime).setEaseOutBack();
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

        if (_session != null && _session.IsLiarsMode)
        {
            OnLiarsCardDropped?.Invoke(card);
            return;
        }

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
        if (isCatchingUp) BeginCatchUpVisualMode();

        if (isCatchingUp || _tableCards.Count == 0)
        {
            if (_collectCardsCoroutine != null)
            {
                StopCoroutine(_collectCardsCoroutine);
                _collectCardsCoroutine = null;
            }

            ClearTableInstant();
            onComplete?.Invoke();
            return;
        }

        if (_collectCardsCoroutine != null)
        {
            StopCoroutine(_collectCardsCoroutine);
            _collectCardsCoroutine = null;
        }

        int presentationGeneration = _presentationGeneration;
        List<GameObject> cardsToCollect = _tableCards
            .Where(cardObject => cardObject != null)
            .ToList();

        _collectCardsCoroutine = StartCoroutine(
            CollectCardsRoutine(
                targetPosition,
                onComplete,
                delay,
                presentationGeneration,
                cardsToCollect));
    }

    private IEnumerator CollectCardsRoutine(
        Vector3 targetPosition,
        Action onComplete,
        float delay,
        int presentationGeneration,
        List<GameObject> cardsToCollect)
    {
        // ۱. مکث اولیه بیشتر شد (ضریب 0.5 حذف شد) تا کارت چهارم کاملاً روی میز بنشیند و کوبیده شود
        yield return new WaitForSeconds(delay);

        if (!IsPresentationCurrent(presentationGeneration)) yield break;

        var validCards = cardsToCollect
            .Where(cardObject => cardObject != null)
            .ToList();

        if (validCards.Count == 0)
        {
            _collectCardsCoroutine = null;
            onComplete?.Invoke();
            yield break;
        }

        Vector3 centerPos = validCards.Aggregate(Vector3.zero, (acc, obj) => acc + obj.transform.position) / validCards.Count;

        List<GameObject> orderedCards = new List<GameObject>(validCards);

        // تنظیم Z-Order برای نمایش درست (اولین کارتِ بازی شده، روی بقیه قرار می‌گیرد)
        for (int i = orderedCards.Count - 1; i >= 0; i--)
        {
            if (orderedCards[i] != null)
            {
                orderedCards[i].transform.SetAsLastSibling();
            }
        }

        float stackDuration = 0.25f;
        float sequenceDelay = 0.06f;

        // ۲. جمع شدن کارت‌ها در هوا (اسکیل 1.25)
        for (int i = 0; i < orderedCards.Count; i++)
        {
            GameObject obj = orderedCards[i];
            float currentDelay = i * sequenceDelay;

            LeanTween.cancel(obj);
            var interaction = obj.GetComponent<CardInteraction>();
            if (interaction != null) Destroy(interaction);

            LeanTween.move(obj, centerPos, stackDuration).setDelay(currentDelay).setEase(LeanTweenType.easeInOutSine);
            LeanTween.rotateZ(obj, UnityEngine.Random.Range(-5f, 5f), stackDuration).setDelay(currentDelay).setEaseOutBack();
            LeanTween.scale(obj, Vector3.one * 1.25f, stackDuration).setDelay(currentDelay).setEase(LeanTweenType.easeOutQuad);

            CardView cv = obj.GetComponent<CardView>();
            if (cv != null)
            {
                float flipHalf = stackDuration / 2f;
                LeanTween.rotateY(obj, 90f, flipHalf).setDelay(currentDelay).setEaseInQuad().setOnComplete(() =>
                {
                    if (!IsPresentationCurrent(presentationGeneration)) return;
                    if (cv != null) cv.SetFaceUp(false);
                    if (obj != null) LeanTween.rotateY(obj, 0f, flipHalf).setEaseOutQuad();
                });
            }
        }

        // ۳. حذف مکث اضافی با محاسبه دقیقِ ثانیه‌ای که انیمیشن آخرین کارت تمام می‌شود
        float totalStackWait = 0f;
        if (orderedCards.Count > 0)
        {
            // زمان شروع آخرین کارت + مدت زمان انیمیشن آن (بدون هیچ بافر اضافه‌ای)
            totalStackWait = ((orderedCards.Count - 1) * sequenceDelay) + stackDuration;
        }

        yield return new WaitForSeconds(totalStackWait);

        if (!IsPresentationCurrent(presentationGeneration)) yield break;

        // =========================================================================
        // ۴. پرواز سریع و بدون وقفه به سمت برنده
        // =========================================================================

        try { HokmAudioManager.Instance?.PlayTrickEnd(); } catch { }

        float flyDuration = 0.25f;

        foreach (var obj in validCards)
        {
            if (obj == null) continue;

            LeanTween.move(obj, targetPosition, flyDuration).setEaseInBack();
            LeanTween.scale(obj, Vector3.zero, flyDuration).setEaseInBack();
            LeanTween.rotateZ(obj, obj.transform.localEulerAngles.z + UnityEngine.Random.Range(-20f, 20f), flyDuration).setEaseInBack();
        }

        yield return new WaitForSeconds(flyDuration);

        if (!IsPresentationCurrent(presentationGeneration)) yield break;

        foreach (var obj in validCards)
        {
            if (obj != null)
            {
                LeanTween.cancel(obj);
                _tableCards.Remove(obj);
                Destroy(obj);
            }
        }

        _collectCardsCoroutine = null;
        onComplete?.Invoke();
    }

    public void ClearTableCards(float delay = 0.5f, bool isCatchingUp = false)
    {
        if (isCatchingUp)
        {
            BeginCatchUpVisualMode();

            if (_collectCardsCoroutine != null)
            {
                StopCoroutine(_collectCardsCoroutine);
                _collectCardsCoroutine = null;
            }

            ClearTableInstant();
            return;
        }

        int presentationGeneration = _presentationGeneration;
        LeanTween.delayedCall(gameObject, delay, () =>
        {
            if (IsPresentationCurrent(presentationGeneration)) ClearTableInstant();
        });
    }

    private void ClearTableInstant()
    {
        foreach (var obj in _tableCards.Where(o => o != null))
        {
            LeanTween.cancel(obj);
            obj.SetActive(false);
            Destroy(obj);
        }
        _tableCards.Clear();
    }

    public void ClearAll()
    {
        InvalidatePendingPresentation();
        _isLocalTurn = false;
        _playableCardIds.Clear();
        ApplyTurnIndicatorState(-1);
        _dealtCardsCounter = 0;
        RemoveDynamicDeckVisual();

        for (int i = 0; i < 4; i++)
        {
            foreach (var cv in _handCards[i].Where(c => c != null))
            {
                LeanTween.cancel(cv.gameObject);
                cv.gameObject.SetActive(false);
                Destroy(cv.gameObject);
            }
            _handCards[i].Clear();
        }
        ClearTableInstant();
    }

    private void RebuildFromAuthoritativeState()
    {
        if (_session == null ||
            _session.Players == null ||
            cardPrefab == null ||
            cardSpriteData == null ||
            deckSpawnPoint == null)
        {
            return;
        }

        int localPlayerIndex = _session.MyPlayerIndex;
        if (localPlayerIndex < 0 || localPlayerIndex >= _handCards.Length) return;

        _localPlayerIndex = localPlayerIndex;
        ClearAll();

        bool isLocalTurn =
            _session.CurrentPhase == GamePhase.Playing &&
            _session.CurrentTurnIndex == localPlayerIndex;

        HashSet<int> playableCardIds = isLocalTurn
            ? new HashSet<int>(
                _session
                    .GetPlayableCardsForPlayer(localPlayerIndex)
                    .Where(card => card != null)
                    .Select(card => card.Id))
            : new HashSet<int>();

        _isLocalTurn = isLocalTurn;
        _playableCardIds.UnionWith(playableCardIds);

        int playerCount = Mathf.Min(_handCards.Length, _session.Players.Length);
        for (int playerIndex = 0; playerIndex < playerCount; playerIndex++)
        {
            Player player = _session.Players[playerIndex];
            if (player == null || player.Hand == null) continue;

            bool isLocalPlayer = playerIndex == localPlayerIndex;
            for (int cardIndex = 0; cardIndex < player.Hand.Count; cardIndex++)
            {
                Card card = player.Hand[cardIndex];
                if (card == null) continue;

                EvaluateFanWorld(
                    playerIndex,
                    cardIndex,
                    player.Hand.Count,
                    out Vector3 worldPosition,
                    out float worldRotationZ);

                CardView cardView = CreateSnapshotCard(
                    card,
                    isLocalPlayer || debugShowAllFaceUp,
                    worldPosition,
                    worldRotationZ);

                if (cardView == null) continue;

                _handCards[playerIndex].Add(cardView);

                if (isLocalPlayer)
                {
                    CardInteraction interaction = cardView.GetComponent<CardInteraction>();
                    if (interaction == null)
                    {
                        interaction = cardView.gameObject.AddComponent<CardInteraction>();
                    }

                    interaction.Setup(cardView, tableDropZone, canvas);
                    interaction.OnCardPlayed += HandleCardPlayed;
                    interaction.UpdateRestPosition(
                        cardView.transform.parent.InverseTransformPoint(worldPosition));

                    bool canPlay = isLocalTurn && playableCardIds.Contains(card.Id);
                    bool showAsDisabled = isLocalTurn && !canPlay;
                    cardView.SetPlayable(!showAsDisabled);
                    interaction.SetInteractionState(canPlay, !isLocalTurn);
                }
                else
                {
                    CardInteraction interaction = cardView.GetComponent<CardInteraction>();
                    if (interaction != null)
                    {
                        interaction.enabled = false;
                        Destroy(interaction);
                    }
                }
            }
        }

        if (_session.CurrentTrick?.PlayedCards != null)
        {
            foreach (TrickManager.PlayedCard playedCard in _session.CurrentTrick.PlayedCards)
            {
                if (playedCard.Card == null) continue;

                Transform slot = GetTableSlot(playedCard.PlayerIndex);
                if (slot == null) continue;

                CardView tableCard = CreateSnapshotCard(
                    playedCard.Card,
                    true,
                    slot.position,
                    slot.eulerAngles.z);

                if (tableCard == null) continue;

                CardInteraction interaction = tableCard.GetComponent<CardInteraction>();
                if (interaction != null)
                {
                    interaction.enabled = false;
                    Destroy(interaction);
                }

                tableCard.transform.SetAsLastSibling();
                _tableCards.Add(tableCard.gameObject);
            }
        }

        _dealtCardsCounter = 0;
        ApplyTurnIndicatorState(GetActiveTurnPlayerIndex());
    }

    private CardView CreateSnapshotCard(
        Card card,
        bool faceUp,
        Vector3 worldPosition,
        float worldRotationZ)
    {
        Transform parent = cardParent != null ? cardParent : deckSpawnPoint.parent;
        if (parent == null || card == null) return null;

        CardView cardView = Instantiate(cardPrefab, parent);
        if (cardView.GetComponent<CanvasGroup>() == null)
        {
            cardView.gameObject.AddComponent<CanvasGroup>();
        }

        RectTransform rectTransform = cardView.GetComponent<RectTransform>();
        ResetAnchorsForAnimation(rectTransform);
        rectTransform.SetPositionAndRotation(
            worldPosition,
            Quaternion.Euler(0f, 0f, worldRotationZ));
        rectTransform.localScale = Vector3.one;

        cardView.Init(card, cardSpriteData, faceUp);
        return cardView;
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
                interaction.SetInteractionState(canPlay, !isMyTurn);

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

        // Keep the indicator in sync even when this callback is the first
        // presentation update after a reconnect/catch-up.
        ApplyTurnIndicatorState(GetActiveTurnPlayerIndex());
    }

    public void ReorderHand(int playerIndex, List<Card> sortedCards, bool isCatchingUp = false)
    {
        if (isCatchingUp) BeginCatchUpVisualMode();

        if (isCatchingUp && _dynamicDeckVisual != null)
        {
            RemoveDynamicDeckVisual();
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
            extraCard.gameObject.SetActive(false);
            Destroy(extraCard.gameObject);
        }

        _handCards[playerIndex] = sorted;
        RepositionHand(playerIndex, isCatchingUp);
    }

    public void ResetForNewRound(bool isCatchingUp = false)
    {
        _isLocalTurn = false;
        _playableCardIds.Clear();
        ApplyTurnIndicatorState(-1);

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
