using UnityEngine;
using UnityEngine.UI;
using Hokm;

public class CardView : MonoBehaviour
{
    [SerializeField] private Image cardImage;
    [SerializeField] private Image disabledOverlay;
    [SerializeField] private Image AOImage;
    [SerializeField] private GameObject haloEffect;
    [Tooltip("Optional blue indicator shown while this card's owner has the turn.")]
    [SerializeField] private GameObject turnIndicator;

    private Card _card;
    private CardSpriteData _spriteData;
    private bool _faceUp;
    private bool _turnIndicatorRequested;
    private bool _isPickedUp;

    public Card Card => _card;

    public void Init(Card card, CardSpriteData spriteData, bool faceUp = true)
    {
        _card = card;
        _spriteData = spriteData;
        _faceUp = faceUp;

        ResolveTurnIndicatorIfNeeded();

        cardImage.sprite = _faceUp ? _spriteData.Get(card) : _spriteData.Back;
        if (disabledOverlay != null) disabledOverlay.sprite = cardImage.sprite;
        if (AOImage != null) AOImage.sprite = cardImage.sprite;

        if (haloEffect != null)
            haloEffect.SetActive(false);

        _turnIndicatorRequested = false;
        _isPickedUp = false;
        RefreshTurnIndicator();

        SetPlayable(true);
    }

    public void SetFaceUp(bool faceUp)
    {
        _faceUp = faceUp;
        cardImage.sprite = _faceUp ? _spriteData.Get(_card) : _spriteData.Back;
        if (disabledOverlay != null) disabledOverlay.sprite = cardImage.sprite;
        if (AOImage != null) AOImage.sprite = cardImage.sprite;
    }

    public void SetPlayable(bool playable)
    {
        if (disabledOverlay != null)
            disabledOverlay.gameObject.SetActive(!playable);
    }

    public void SetPickedUp(bool isPickedUp)
    {
        _isPickedUp = isPickedUp;

        if (haloEffect != null)
            haloEffect.SetActive(isPickedUp);

        // A selected/dragged card must not also show the turn light.
        RefreshTurnIndicator();
    }

    /// <summary>
    /// Enables the turn light for this card. The light remains hidden while
    /// the card is selected or being dragged.
    /// </summary>
    public void SetTurnIndicatorActive(bool isActive)
    {
        _turnIndicatorRequested = isActive;
        RefreshTurnIndicator();
    }

    private void RefreshTurnIndicator()
    {
        if (turnIndicator != null)
            turnIndicator.SetActive(_turnIndicatorRequested && !_isPickedUp);
    }

    private void ResolveTurnIndicatorIfNeeded()
    {
        if (turnIndicator != null) return;

        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child == transform) continue;

            string childName = child.name.Replace(" ", string.Empty).ToLowerInvariant();
            if (childName == "turnindicator" ||
                childName == "turnlight" ||
                childName == "bluelight" ||
                childName == "blueturnlight" ||
                childName == "blueturnindicator" ||
                (childName.Contains("blue") &&
                 (childName.Contains("light") || childName.Contains("turn"))))
            {
                turnIndicator = child.gameObject;
                break;
            }
        }
    }
}
