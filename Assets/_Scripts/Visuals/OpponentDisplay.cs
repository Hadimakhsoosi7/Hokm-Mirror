using UnityEngine;

/// <summary>
/// Displays an opponent's avatar and card count.
/// </summary>
public class OpponentDisplay : MonoBehaviour
{
    [Header("References")]
    public RectTransform cardTarget;
    public TMPro.TextMeshProUGUI cardCountText;
    public UnityEngine.UI.Image avatarImage;

    private int cardCount = 0;

    public void AddCard()
    {
        cardCount++;
        UpdateUI();
    }

    public void RemoveCard()
    {
        cardCount = Mathf.Max(0, cardCount - 1);
        UpdateUI();
    }

    public void SetCardCount(int count)
    {
        cardCount = count;
        UpdateUI();
    }

    public void ResetCards()
    {
        cardCount = 0;
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (cardCountText != null)
            cardCountText.text = cardCount.ToString();
    }

    public Vector2 GetCardTargetPosition()
    {
        return cardTarget != null ? cardTarget.anchoredPosition : Vector2.zero;
    }

    public int CardCount => cardCount;
}
