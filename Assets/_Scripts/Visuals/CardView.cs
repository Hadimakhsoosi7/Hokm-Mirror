using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;

public class CardView : MonoBehaviour, IPointerClickHandler
{
    [Header("Sprites")]
    public Sprite frontSprite;
    public Sprite backSprite;

    [Header("Settings")]
    public float selectOffsetY = 30f;
    public float animDuration = 0.25f;

    [HideInInspector] public string suit;
    [HideInInspector] public string rank;
    [HideInInspector] public bool isFaceUp = false;
    [HideInInspector] public bool isPlayable = false;

    private Image image;
    private bool isSelected = false;
    private Vector2 originalAnchoredPos;
    private RectTransform rt;
    private Vector2 restPosition;

    public static event Action<CardView> OnCardPlayed;
    public static event Action<CardView> OnCardSelected;

    private void Awake()
    {
        image = GetComponent<Image>();
        rt = GetComponent<RectTransform>();
    }

    private void OnEnable()
    {
        OnCardSelected += HandleOtherCardSelected;
    }

    private void OnDisable()
    {
        OnCardSelected -= HandleOtherCardSelected;
    }

    public void Init(string suit, string rank, Sprite front, Sprite back)
    {
        this.suit = suit;
        this.rank = rank;
        this.frontSprite = front;
        this.backSprite = back;
        ShowBack();
    }

    public void ShowFront()
    {
        isFaceUp = true;
        image.sprite = frontSprite;
    }

    public void ShowBack()
    {
        isFaceUp = false;
        image.sprite = backSprite;
    }

    public void Flip(bool toFaceUp, Action onComplete = null)
    {
        LeanTween.scaleX(gameObject, 0f, animDuration * 0.5f).setOnComplete(() =>
        {
            if (toFaceUp) ShowFront();
            else ShowBack();

            LeanTween.scaleX(gameObject, 1f, animDuration * 0.5f).setOnComplete(() =>
            {
                onComplete?.Invoke();
            });
        });
    }

    public void SetPlayable(bool playable)
    {
        isPlayable = playable;
        image.color = playable ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isPlayable) return;

        if (!isSelected)
            Select();
        else
            PlayCard();
    }

    private void Select()
    {
        OnCardSelected?.Invoke(this);
        isSelected = true;
        originalAnchoredPos = rt.anchoredPosition;

        LeanTween.cancel(gameObject);
        LeanTween.moveY(rt, originalAnchoredPos.y + selectOffsetY, animDuration)
            .setEaseOutBack();
    }

    public void Deselect()
    {
        if (!isSelected) return;
        isSelected = false;

        LeanTween.cancel(gameObject);
        LeanTween.moveY(rt, originalAnchoredPos.y, animDuration)
            .setEaseOutBack();
    }

    private void PlayCard()
    {
        isSelected = false;
        isPlayable = false;
        OnCardPlayed?.Invoke(this);
    }

    private void HandleOtherCardSelected(CardView other)
    {
        if (other != this)
            Deselect();
    }

    public void SetRestPosition(Vector2 pos)
    {
        restPosition = pos;
    }

    public Vector2 GetRestPosition()
    {
        return restPosition;
    }

    public void AnimateTo(Vector2 targetPos, float duration, Action onComplete = null)
    {
        LeanTween.cancel(gameObject);
        LeanTween.move(rt, targetPos, duration)
            .setEaseInOutQuad()
            .setOnComplete(() => onComplete?.Invoke());
    }

    public void AnimateTo(Vector2 targetPos, float targetRotation, float duration, Action onComplete = null)
    {
        LeanTween.cancel(gameObject);
        LeanTween.move(rt, targetPos, duration).setEaseInOutQuad();
        LeanTween.rotateZ(gameObject, targetRotation, duration)
            .setEaseInOutQuad()
            .setOnComplete(() => onComplete?.Invoke());
    }

    public string GetCardName()
    {
        return $"{suit}_{rank}";
    }
}
