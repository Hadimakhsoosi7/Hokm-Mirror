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
    private int _originalSiblingIndex;

    private bool _isSelected;
    private bool _isDragging;
    private bool _isPlayable;
    private bool _isInteractable;

    private Vector2 _dragStartScreenPos;
    private Vector3 _dragStartLocalPos;
    private RectTransform _dropZone;
    private bool _dragConfirmed;
    private static CardInteraction _currentSelected;

    private int? _trackedPointerId = null;
    public static bool CanAllCardsInteract = true;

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
        _selectedLocalPos = _originalLocalPos + Vector3.up * selectRiseAmount;
        _originalSiblingIndex = _rt.GetSiblingIndex();

        _isSelected = false;
        _isDragging = false;
        _isInteractable = true;
    }

    public void UpdateRestPosition(Vector3 newLocalPos)
    {
        _originalLocalPos = newLocalPos;
        _selectedLocalPos = _originalLocalPos + Vector3.up * selectRiseAmount;

        if (!_isDragging)
        {
            _originalSiblingIndex = _rt.GetSiblingIndex();
        }

        if (!_isSelected && !_isDragging)
            _rt.localPosition = _originalLocalPos;
    }

    public void SetPlayable(bool playable)
    {
        _isPlayable = playable;
        _isInteractable = playable;

        var img = GetComponent<UnityEngine.UI.Image>();
        if (img != null)
            img.color = playable ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!CanInteract()) return;

        // اگر انگشت دیگه‌ای روی کارت هست، این لمس رو ایگنور کن
        if (_trackedPointerId.HasValue) return;

        _trackedPointerId = eventData.pointerId;
        _dragStartScreenPos = eventData.position;
        _dragConfirmed = false;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // حتما چک می‌کنیم که این همون انگشت اصلی باشه
        if (_trackedPointerId != eventData.pointerId) return;

        // چه بتونیم تعامل کنیم چه نه، انگشت برداشته شده و باید قفل باز بشه!
        _trackedPointerId = null;

        if (_dragConfirmed)
        {
            // اگر کاربر در حال کشیدن کارت بود و ولش کرد
            EndDragRoutine(eventData);
        }
        else if (CanInteract())
        {
            // اگر فقط یک کلیک ساده بود
            float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);
            if (dist <= dragThreshold)
            {
                if (_isSelected) PlayCard();
                else Select();
            }
        }
    }

    private void Select()
    {
        if (_currentSelected != null && _currentSelected != this)
            _currentSelected.Deselect();

        _isSelected = true;
        _currentSelected = this;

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
        if (!CanInteract()) return;
        if (_trackedPointerId != eventData.pointerId) return;

        float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);

        if (!_dragConfirmed)
        {
            if (dist < dragThreshold) return;

            _dragConfirmed = true;
            _isDragging = true;
            _dragStartLocalPos = _isSelected ? _selectedLocalPos : _originalLocalPos;

            _originalSiblingIndex = _rt.GetSiblingIndex();

            _rt.SetAsLastSibling();
            LeanTween.cancel(gameObject);
            LeanTween.scale(gameObject, Vector3.one * dragScaleMultiplier, 0.1f);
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
        // در صورت باگ سیستم چند-لمسی یونیتی، اگر درگ تایید شده بود ولی OnPointerUp نتونست ببندتش، اینجا کار رو تموم می‌کنیم
        if (_dragConfirmed)
        {
            EndDragRoutine(eventData);
        }
    }

    // متد جدید برای اطمینان از بسته شدن تمام استیت‌های درگ
    private void EndDragRoutine(PointerEventData eventData)
    {
        if (!_dragConfirmed) return;

        _trackedPointerId = null; // تضمین باز شدن قفل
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
        _isSelected = false;
        if (_currentSelected == this)
            _currentSelected = null;

        _isInteractable = false;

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
                    _rt.SetSiblingIndex(_originalSiblingIndex);
            });
    }

    private void OnDestroy()
    {
        if (_currentSelected == this)
            _currentSelected = null;

        LeanTween.cancel(gameObject);
    }

    public static void DeselectCurrent()
    {
        if (_currentSelected != null)
            _currentSelected.Deselect();
    }

    private bool CanInteract()
    {
        return _isInteractable && CanAllCardsInteract;
    }
}