using Hokm;
using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Card Interaction Handler
/// حالت 1: تاچ اول = سلکت (کارت میره بالا) → تاچ دوم = بازی کارت
/// حالت 2: درگ اند دراپ روی میز = بازی کارت
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class CardInteraction : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Selection Settings")]
    [SerializeField] private float selectRiseAmount = 40f;
    [SerializeField] private float selectAnimDuration = 0.15f;
    [SerializeField] private LeanTweenType selectEase = LeanTweenType.easeOutBack;

    [Header("Drag Settings")]
    [SerializeField] private float dragThreshold = 15f;
    [SerializeField] private float dragScaleMultiplier = 1.1f;
    [SerializeField] private float returnAnimDuration = 0.25f;

    // Events
    public event Action<CardInteraction> OnCardPlayed;
    public event Action<CardInteraction> OnCardSelected;
    public event Action<CardInteraction> OnCardDeselected;

    // State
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

    // Drag
    private Vector2 _dragStartScreenPos;
    private Vector3 _dragStartLocalPos;
    private RectTransform _dropZone;
    private bool _dragConfirmed;
    // Deselect: اگه جای دیگه کلیک بشه
    private static CardInteraction _currentSelected;

    public CardView CardView => _cardView;
    public bool IsSelected => _isSelected;
    public bool IsPlayable => _isPlayable;

    public void Setup(CardView cardView, RectTransform dropZone, Canvas canvas)
    {
        _cardView = cardView;
        _dropZone = dropZone;
        _canvas = canvas;
        _rt = GetComponent<RectTransform>();

        // CanvasGroup برای drag — اگه نداره اضافه کن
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

    /// <summary>
    /// بعد از reposition دست، موقعیت اصلی رو آپدیت کن
    /// </summary>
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

        // ظاهر کارت
        var img = GetComponent<UnityEngine.UI.Image>();
        if (img != null)
            img.color = playable ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
    }

    // ─────────────────────────────────────────────
    //  حالت 1: تاچ / کلیک
    // ─────────────────────────────────────────────

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!CanInteract()) return; // لایه حفاظتی نوبت

        _dragStartScreenPos = eventData.position;
        _dragConfirmed = false;
    }


    public void OnPointerUp(PointerEventData eventData)
    {
        if (!CanInteract()) return; // لایه حفاظتی نوبت

        if (_dragConfirmed) return;

        // این یه کلیک/تاچ ساده‌ست
        _isDragging = false;

        float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);
        if (dist > dragThreshold) return;

        if (_isSelected)
        {
            PlayCard();
        }
        else
        {
            Select();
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

    // ─────────────────────────────────────────────
    //  حالت 2: درگ اند دراپ
    // ─────────────────────────────────────────────

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanInteract()) return;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanInteract()) return;

        float dist = Vector2.Distance(_dragStartScreenPos, eventData.position);

        // تا وقتی threshold رد نشده، درگ شروع نکن
        if (!_dragConfirmed)
        {
            if (dist < dragThreshold) return;

            // الان درگ واقعی شروع شد
            _dragConfirmed = true;
            _isDragging = true;
            _dragStartLocalPos = _isSelected ? _selectedLocalPos : _originalLocalPos;

            // 👈 تغییر مهم: ایندکس را اینجا و با آخرین تغییرات ذخیره می‌کنیم
            _originalSiblingIndex = _rt.GetSiblingIndex();

            _rt.SetAsLastSibling(); // کارت میاد روی همه
            LeanTween.cancel(gameObject);
            LeanTween.scale(gameObject, Vector3.one * dragScaleMultiplier, 0.1f);
            _canvasGroup.blocksRaycasts = false;
        }

        // حرکت کارت
        Vector2 delta = eventData.delta;
        if (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            delta /= _canvas.scaleFactor;

        _rt.anchoredPosition += delta;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        // اگه درگ واقعی نبوده، کاری نکن
        if (!_dragConfirmed) return;

        _isDragging = false;
        _dragConfirmed = false;
        _canvasGroup.blocksRaycasts = true;

        if (IsOverDropZone(eventData))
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

    // ─────────────────────────────────────────────
    //  بازی کارت
    // ─────────────────────────────────────────────

    private void PlayCard()
    {
        _isSelected = false;
        if (_currentSelected == this)
            _currentSelected = null;

        _isInteractable = false;

        OnCardPlayed?.Invoke(this);
    }

    /// <summary>
    /// انیمیشن بازی کارت — از بیرون صدا بزن بعد از OnCardPlayed
    /// </summary>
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

    // ─────────────────────────────────────────────
    //  Cleanup
    // ─────────────────────────────────────────────

    private void OnDestroy()
    {
        if (_currentSelected == this)
            _currentSelected = null;

        LeanTween.cancel(gameObject);
    }

    /// <summary>
    /// اگه جایی خارج از کارت‌ها کلیک بشه، کارت فعلی دی‌سلکت بشه
    /// این رو روی یه panel پشت کارت‌ها بذار
    /// </summary>
    public static void DeselectCurrent()
    {
        if (_currentSelected != null)
            _currentSelected.Deselect();
    }

    private bool CanInteract()
    {
        // استفاده از کستینگ برای دسترسی به متغیرهای حکم (اگر پروپرتی Instance را اصلاح نکرده‌ای)
        var session = HokmGameSession.Instance as HokmGameSession;

        if (session == null) return false;

        // فقط اگر فاز بازی "Playing" باشد و نوبت من باشد، اجازه تعامل بده
        return session.MyPlayerIndex == session.CurrentTurnIndex &&
               session.CurrentPhase == GamePhase.Playing &&
               _isInteractable;
    }
}
