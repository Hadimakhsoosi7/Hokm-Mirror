using System;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform))]
public class CardInteraction : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private float dragUpOffset = 50f;

    [SerializeField] private float selectRiseAmount = 40f;
    [SerializeField] private float selectAnimDuration = 0.15f;
    [SerializeField] private LeanTweenType selectEase = LeanTweenType.easeOutBack;

    [SerializeField] private float dragThreshold = 15f;
    [SerializeField] private float dragScaleMultiplier = 1.1f;
    [SerializeField] private float returnAnimDuration = 0.25f;

    public event Action<CardInteraction> OnCardPlayed;
    public event Action<CardInteraction> OnCardSelected;
    public event Action<CardInteraction> OnCardDeselected;

    private RectTransform _rt;
    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private CardView _cardView;

    private Vector3 _originalLocalPos;
    private Vector3 _selectedLocalPos;
    private Quaternion _originalLocalRotation; // تغییر جدید: متغیری برای ذخیره روتیشن اولیه
    private int _originalSiblingIndex;

    private bool _isSelected;
    private bool _isDragging;
    private bool _isPlayable;
    private bool _isInspectable;
    private bool _isInteractable;

    private Vector2 _dragStartScreenPos;
    private Vector3 _dragStartLocalPos;
    private RectTransform _dropZone;
    private bool _dragConfirmed;
    private static CardInteraction _currentSelected;

    private int? _trackedPointerId = null;
    public static bool CanAllCardsInteract = true;
    /// <summary>Several cards can be lifted at once; a tap toggles, a button plays and there is no drag (Liars).</summary>
    public static bool MultiSelect;

    public CardView CardView => _cardView;
    public bool IsSelected => _isSelected;
    public bool IsPlayable => _isPlayable;

    public void Setup(CardView cardView, RectTransform dropZone, Canvas canvas)
    {
        _cardView = cardView;
        _dropZone = dropZone;
        _canvas = canvas;
        _rt = GetComponent<RectTransform>();

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        _originalLocalPos = _rt.localPosition;
        _originalLocalRotation = _rt.localRotation; // تغییر جدید: مقداردهی اولیه روتیشن
        _selectedLocalPos = _originalLocalPos + Vector3.up * selectRiseAmount;
        _originalSiblingIndex = _rt.GetSiblingIndex();

        _isSelected = false;
        _isDragging = false;
        _isPlayable = false;
        _isInspectable = false;
        _isInteractable = true;
    }

    public void UpdateRestPosition(Vector3 newLocalPos)
    {
        UpdateRestPose(newLocalPos, _rt.localRotation, true);
    }

    public void UpdateRestPose(Vector3 newLocalPos, Quaternion newLocalRotation, bool applyImmediately)
    {
        _originalLocalPos = newLocalPos;
        _selectedLocalPos = _originalLocalPos + Vector3.up * selectRiseAmount;

        if (!_isDragging)
        {
            _originalSiblingIndex = _rt.GetSiblingIndex();
            _originalLocalRotation = newLocalRotation;
        }

        if (applyImmediately && !_isSelected && !_isDragging)
        {
            _rt.localPosition = _originalLocalPos;
            _rt.localRotation = _originalLocalRotation;
        }
    }

    public void SetPlayable(bool playable)
    {
        SetInteractionState(playable, false);
    }

    public void SetInteractionState(bool playable, bool inspectable)
    {
        _isPlayable = playable;
        _isInspectable = inspectable;
        _isInteractable = playable || inspectable;

        // Disabled cards may visually overlap a playable neighbour, but they
        // should never consume that neighbour's pointer raycast.
        if (_canvasGroup != null)
            _canvasGroup.blocksRaycasts = _isInteractable;

        var img = GetComponent<UnityEngine.UI.Image>();
        if (img != null)
            img.color = _isInteractable ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);

        if (!_isInteractable && (_isSelected || _isDragging))
            ResetToRest(false);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!CanInteract()) return;

        if (_trackedPointerId.HasValue) return;

        _trackedPointerId = eventData.pointerId;
        _dragStartScreenPos = eventData.position;
        _dragConfirmed = false;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_trackedPointerId != eventData.pointerId) return;

        _trackedPointerId = null;

        if (_dragConfirmed)
        {
            EndDragRoutine(eventData);
        }
        else if (CanInteract())
        {
            float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);
            if (dist <= dragThreshold)
            {
                if (MultiSelect)
                {
                    if (_isSelected) Deselect();
                    else Select();
                }
                else if (_isSelected) PlayCard();
                else Select();
            }
        }
    }

    private void Select()
    {
        if (!MultiSelect && _currentSelected != null && _currentSelected != this)
            _currentSelected.Deselect();

        _isSelected = true;
        _currentSelected = this;

        _cardView.SetPickedUp(true);

        LeanTween.cancel(gameObject);
        LeanTween.moveLocal(gameObject, _selectedLocalPos, selectAnimDuration)
            .setEase(selectEase);

        OnCardSelected?.Invoke(this);
    }

    public void Deselect()
    {
        if (!_isSelected) return;

        _isSelected = false;
        if (_currentSelected == this)
            _currentSelected = null;

        _cardView.SetPickedUp(false);

        LeanTween.cancel(gameObject);
        LeanTween.moveLocal(gameObject, _originalLocalPos, selectAnimDuration)
            .setEase(LeanTweenType.easeOutQuad);

        OnCardDeselected?.Invoke(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanInteract()) return;
        if (_trackedPointerId != eventData.pointerId) return;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (MultiSelect) return;
        if (!CanInteract()) return;
        if (_trackedPointerId != eventData.pointerId) return;

        float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);

        if (!_dragConfirmed)
        {
            if (dist < dragThreshold) return;

            _dragConfirmed = true;
            _isDragging = true;

            _cardView.SetPickedUp(true);

            _dragStartLocalPos = _isSelected ? _selectedLocalPos : _originalLocalPos;

            _originalSiblingIndex = _rt.GetSiblingIndex();

            _rt.SetAsLastSibling();
            LeanTween.cancel(gameObject);
            LeanTween.scale(gameObject, Vector3.one * dragScaleMultiplier, 0.1f);

            // تغییر جدید: صاف کردن روتیشن کارت وقتی که برداشته میشه
            LeanTween.rotateLocal(gameObject, Vector3.zero, 0.1f);

            _canvasGroup.blocksRaycasts = false;
        }

        Vector3 worldPointerPos;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
            _canvas.transform as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out worldPointerPos))
        {
            _rt.position = worldPointerPos + _rt.up * dragUpOffset;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_dragConfirmed)
        {
            EndDragRoutine(eventData);
        }
    }

    private void EndDragRoutine(PointerEventData eventData)
    {
        if (!_dragConfirmed) return;

        _trackedPointerId = null;
        _isDragging = false;
        _dragConfirmed = false;
        _canvasGroup.blocksRaycasts = true;

        if (CanInteract() && IsOverDropZone(eventData))
        {
            PlayCard();
        }
        else
        {
            ReturnToHand();
        }
    }

    private bool IsOverDropZone(PointerEventData eventData)
    {
        if (_dropZone == null) return false;

        Vector2 localPoint;
        bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _dropZone, eventData.position, eventData.pressEventCamera, out localPoint);

        return inside && _dropZone.rect.Contains(localPoint);
    }

    private void PlayCard()
    {
        // Inspect-only cards can be selected and dragged while it is the
        // opponent's turn, but they must never be submitted as a play.
        if (!_isPlayable || !CanAllCardsInteract)
        {
            ResetToRest(false);
            return;
        }

        _isSelected = false;
        if (_currentSelected == this)
            _currentSelected = null;

        _isInteractable = false;

        _cardView.SetPickedUp(false);

        LeanTween.cancel(gameObject);

        OnCardPlayed?.Invoke(this);
    }

    public void AnimateToTable(Vector3 worldTargetPos, float targetRotationZ, float duration = 0.3f, Action onComplete = null)
    {
        LeanTween.cancel(gameObject);
        LeanTween.scale(gameObject, Vector3.one, 0.1f);

        Transform parent = _rt.parent;
        Vector3 localTarget = parent.InverseTransformPoint(worldTargetPos);

        LeanTween.moveLocal(gameObject, localTarget, duration)
            .setEase(LeanTweenType.easeInOutQuad)
            .setOnComplete(() => onComplete?.Invoke());

        LeanTween.rotateZ(gameObject, targetRotationZ, duration)
            .setEase(LeanTweenType.easeInOutQuad);
    }

    private void ReturnToHand()
    {
        Vector3 target = _isSelected ? _selectedLocalPos : _originalLocalPos;

        LeanTween.cancel(gameObject);
        LeanTween.scale(gameObject, Vector3.one, 0.1f);
        LeanTween.moveLocal(gameObject, target, returnAnimDuration)
            .setEase(LeanTweenType.easeOutQuad)
            .setOnComplete(() =>
            {
                if (!_isSelected)
                {
                    _rt.SetSiblingIndex(_originalSiblingIndex);
                    _cardView.SetPickedUp(false);
                }
            });

        LeanTween.rotateLocal(gameObject, _originalLocalRotation.eulerAngles, returnAnimDuration)
            .setEase(LeanTweenType.easeOutQuad);
    }

    private void OnDestroy()
    {
        if (_currentSelected == this)
            _currentSelected = null;
    }

    public static void DeselectCurrent()
    {
        if (_currentSelected != null)
            _currentSelected.Deselect();
    }

    private bool CanInteract()
    {
        return _isInteractable &&
               // Inspect-only cards remain selectable while it is the
               // opponent's turn. PlayCard() still enforces the global turn
               // gate, so inspecting can never submit a card.
               (_isInspectable || CanAllCardsInteract);
    }

    private void ResetToRest(bool animate)
    {
        _trackedPointerId = null;
        _dragConfirmed = false;
        _isDragging = false;
        _isSelected = false;

        if (_currentSelected == this)
            _currentSelected = null;

        if (_canvasGroup != null)
            _canvasGroup.blocksRaycasts = _isInteractable;

        _cardView?.SetPickedUp(false);
        LeanTween.cancel(gameObject);
        _rt.SetSiblingIndex(_originalSiblingIndex);

        if (!animate)
        {
            _rt.localPosition = _originalLocalPos;
            _rt.localRotation = _originalLocalRotation;
            _rt.localScale = Vector3.one;
            return;
        }

        LeanTween.moveLocal(gameObject, _originalLocalPos, returnAnimDuration)
            .setEase(LeanTweenType.easeOutCubic);
        LeanTween.rotateLocal(gameObject, _originalLocalRotation.eulerAngles, returnAnimDuration)
            .setEase(LeanTweenType.easeOutCubic);
        LeanTween.scale(gameObject, Vector3.one, returnAnimDuration)
            .setEase(LeanTweenType.easeOutCubic);
    }
}
