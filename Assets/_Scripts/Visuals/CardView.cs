using UnityEngine;
using UnityEngine.UI;
using Hokm;

public class CardView : MonoBehaviour
{
    [SerializeField] private Image cardImage;
    [SerializeField] private Image disabledOverlay;
    [SerializeField] private Image AOImage;
    [SerializeField] private GameObject haloEffect;

    private Card _card;
    private CardSpriteData _spriteData;
    private bool _faceUp;

    public Card Card => _card;

    public void Init(Card card, CardSpriteData spriteData, bool faceUp = true)
    {
        _card = card;
        _spriteData = spriteData;
        _faceUp = faceUp;

        cardImage.sprite = _faceUp ? _spriteData.Get(card) : _spriteData.Back;
        if (disabledOverlay != null) disabledOverlay.sprite = cardImage.sprite;
        if (AOImage != null) AOImage.sprite = cardImage.sprite;

        if (haloEffect != null)
            haloEffect.SetActive(false);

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
        if (haloEffect != null)
            haloEffect.SetActive(isPickedUp);
    }
}
