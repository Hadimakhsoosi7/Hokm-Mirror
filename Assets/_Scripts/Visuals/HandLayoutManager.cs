using UnityEngine;
using UnityEngine.Splines;
using System.Collections.Generic;

public class HandLayoutManager : MonoBehaviour
{
    [Header("References")]
    public SplineContainer splineContainer;
    public GameObject cardPrefab;
    public CardSpriteDatabase spriteDatabase;
    public Transform handParent;

    [Header("Layout Settings")]
    public float cardSpacing = 0.08f;   // Normalized spacing between cards on the spline
    public float maxRotation = 15f;     // Maximum rotation for edge cards
    public float animDuration = 0.3f;

    private List<CardView> cardsInHand = new List<CardView>();
    private Spline spline;

    private void Awake()
    {
        spline = splineContainer.Spline;
    }

    /// <summary>
    /// Create a card and add it to the hand.
    /// </summary>
    public CardView AddCard(string suit, string rank)
    {
        GameObject cardObj = Instantiate(cardPrefab, handParent);
        CardView card = cardObj.GetComponent<CardView>();

        Sprite front = spriteDatabase.GetSprite(suit, rank);
        card.Init(suit, rank, front, spriteDatabase.cardBack);

        cardsInHand.Add(card);
        RefreshLayout(true);

        return card;
    }

    /// <summary>
    /// Remove a card from the hand (when it is played).
    /// </summary>
    public void RemoveCard(CardView card)
    {
        if (cardsInHand.Remove(card))
        {
            RefreshLayout(true);
        }
    }

    /// <summary>
    /// Clear all cards from the hand.
    /// </summary>
    public void ClearHand()
    {
        foreach (var card in cardsInHand)
        {
            if (card != null)
                Destroy(card.gameObject);
        }
        cardsInHand.Clear();
    }

    /// <summary>
    /// Fan layout along the Spline.
    /// </summary>
    public void RefreshLayout(bool animate)
    {
        int count = cardsInHand.Count;
        if (count == 0) return;

        // Calculate total width on the spline
        float totalWidth = (count - 1) * cardSpacing;
        float startT = 0.5f - totalWidth * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : startT + i * cardSpacing;
            t = Mathf.Clamp01(t);

            // Position and direction on the spline
            Vector3 worldPos = splineContainer.EvaluatePosition(t);
            Vector3 tangent = splineContainer.EvaluateTangent(t);

            // Convert to local position relative to parent
            Vector2 localPos = handParent.InverseTransformPoint(worldPos);

            // Rotation based on position on the spline
            float normalizedPos = count == 1 ? 0f : (float)i / (count - 1) * 2f - 1f; // -1 to 1
            float rotation = -normalizedPos * maxRotation;

            // Sibling order — center cards on top
            int siblingIndex = i;
            cardsInHand[i].transform.SetSiblingIndex(siblingIndex);

            RectTransform rt = cardsInHand[i].GetComponent<RectTransform>();

            if (animate)
            {
                LeanTween.cancel(cardsInHand[i].gameObject);
                LeanTween.move(rt, localPos, animDuration).setEaseOutQuad();
                LeanTween.rotateZ(cardsInHand[i].gameObject, rotation, animDuration).setEaseOutQuad();
            }
            else
            {
                rt.anchoredPosition = localPos;
                rt.localEulerAngles = new Vector3(0, 0, rotation);
            }

            cardsInHand[i].SetRestPosition(localPos);
        }
    }

    /// <summary>
    /// Get the list of cards in hand.
    /// </summary>
    public List<CardView> GetCards()
    {
        return cardsInHand;
    }

    /// <summary>
    /// Number of cards in hand.
    /// </summary>
    public int CardCount => cardsInHand.Count;

    /// <summary>
    /// Set which cards are playable.
    /// </summary>
    public void SetPlayableCards(List<string> playableCardNames)
    {
        foreach (var card in cardsInHand)
        {
            bool canPlay = playableCardNames.Contains(card.GetCardName());
            card.SetPlayable(canPlay);
        }
    }

    /// <summary>
    /// Disable all cards (make them unplayable).
    /// </summary>
    public void DisableAllCards()
    {
        foreach (var card in cardsInHand)
        {
            card.SetPlayable(false);
            card.Deselect();
        }
    }
}
