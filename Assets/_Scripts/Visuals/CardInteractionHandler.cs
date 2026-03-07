using CardGame.Core;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Collider))] // Required for 3D physics raycasting in Unity
public class CardInteractionHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public CardData myCardData;

    private int myPlayerIndex = 0; // Assuming Human is always Player 0 locally

    private Vector3 originalPosition;
    private bool isPlayed = false;
    private bool isDragging = false;

    public void Initialize(CardData data, int playerIndex)
    {
        myCardData = data;
        myPlayerIndex = playerIndex;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (isPlayed || isDragging) return;
        AttemptPlayCard();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isPlayed) return;
        isDragging = true;
        originalPosition = transform.position;
        // Optional: Bring card forward slightly during drag
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isPlayed || !isDragging) return;

        // Basic screen-to-world drag logic for 3D cards
        Vector3 mousePos = Input.mousePosition;
        mousePos.z = Camera.main.WorldToScreenPoint(transform.position).z;
        transform.position = Camera.main.ScreenToWorldPoint(mousePos);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (isPlayed || !isDragging) return;
        isDragging = false;

        // If dragged high enough on the Y axis, attempt to play
        if (transform.position.y > originalPosition.y + 1.5f) // Adjust threshold based on your camera
        {
            AttemptPlayCard();
        }
        else
        {
            // Snap back to spline position if not played
            transform.position = originalPosition;
        }
    }

    private void AttemptPlayCard()
    {
        Debug.Log($"[Interaction] Attempting to play card: {myCardData.rank} of {myCardData.suit}");

        bool success = HokmGameManager.Instance.TryPlayHumanCard(myCardData);

        if (success)
        {
            isPlayed = true;
            isDragging = false; 
            this.enabled = false; 
        }
        else
        {
            StartCoroutine(IEInvalidMoveFeedback());
        }
    }


    private IEnumerator IEInvalidMoveFeedback()
    {
        // Snap back if dragged
        transform.position = originalPosition;

        // Visual Shake Animation for invalid move
        float elapsed = 0f;
        float duration = 0.3f;
        float magnitude = 0.1f;
        Vector3 startPos = transform.position;

        while (elapsed < duration)
        {
            float xOffset = Mathf.Sin(elapsed * 50f) * magnitude;
            transform.position = startPos + new Vector3(xOffset, 0, 0);
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = startPos;
    }
}
