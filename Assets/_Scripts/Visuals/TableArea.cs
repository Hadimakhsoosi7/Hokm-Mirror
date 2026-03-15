using UnityEngine;
using System.Collections.Generic;

public class TableArea : MonoBehaviour
{
    [Header("Card Slots (4 players)")]
    public RectTransform[] slots = new RectTransform[4];
    // slots[0] = Bottom (local player)
    // slots[1] = Right
    // slots[2] = Top (opponent across)
    // slots[3] = Left

    [Header("Settings")]
    public float playAnimDuration = 0.35f;
    public float collectDelay = 0.8f;
    public CardSpriteDatabase spriteDatabase;
    public GameObject cardPrefab;

    private CardView[] playedCards = new CardView[4];
    private int cardsOnTable = 0;

    /// <summary>
    /// Animate a card from hand to its table slot.
    /// </summary>
    public void PlayCard(int playerIndex, CardView card)
    {
        if (playerIndex < 0 || playerIndex > 3) return;

        card.transform.SetParent(this.transform, true);

        RectTransform target = slots[playerIndex];
        Vector2 targetPos = target.anchoredPosition;

        RectTransform rt = card.GetComponent<RectTransform>();
        LeanTween.cancel(card.gameObject);
        LeanTween.move(rt, targetPos, playAnimDuration).setEaseOutQuad();
        LeanTween.rotateZ(card.gameObject, 0f, playAnimDuration).setEaseOutQuad();

        card.ShowFront();

        playedCards[playerIndex] = card;
        cardsOnTable++;

        card.transform.SetAsLastSibling();
    }

    /// <summary>
    /// Instantiate and play an opponent's card onto the table.
    /// </summary>
    public void PlayOpponentCard(int playerIndex, string suit, string rank)
    {
        if (playerIndex < 0 || playerIndex > 3) return;

        GameObject cardObj = Instantiate(cardPrefab, this.transform);
        CardView card = cardObj.GetComponent<CardView>();

        Sprite front = spriteDatabase.GetSprite(suit, rank);
        card.Init(suit, rank, front, spriteDatabase.cardBack);
        card.SetPlayable(false);

        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchoredPosition = GetEdgePosition(playerIndex);

        PlayCard(playerIndex, card);
    }

    /// <summary>
    /// Screen edge position per player (animation origin for opponents).
    /// </summary>
    private Vector2 GetEdgePosition(int playerIndex)
    {
        switch (playerIndex)
        {
            case 0: return new Vector2(0, -400);
            case 1: return new Vector2(400, 0);
            case 2: return new Vector2(0, 400);
            case 3: return new Vector2(-400, 0);
            default: return Vector2.zero;
        }
    }

    /// <summary>
    /// Collect all played cards toward the winner's edge, then destroy them.
    /// </summary>
    public void CollectTrick(int winnerIndex, System.Action onComplete = null)
    {
        Vector2 collectTarget = GetEdgePosition(winnerIndex);

        int completed = 0;
        int total = cardsOnTable;

        for (int i = 0; i < 4; i++)
        {
            if (playedCards[i] == null) continue;

            CardView card = playedCards[i];
            RectTransform rt = card.GetComponent<RectTransform>();

            LeanTween.cancel(card.gameObject);
            LeanTween.move(rt, collectTarget, 0.4f)
                .setEaseInQuad()
                .setDelay(collectDelay)
                .setOnComplete(() =>
                {
                    Destroy(card.gameObject);
                    completed++;
                    if (completed >= total)
                    {
                        onComplete?.Invoke();
                    }
                });
        }

        playedCards = new CardView[4];
        cardsOnTable = 0;
    }

    public bool IsEmpty => cardsOnTable == 0;
    public int CardsOnTable => cardsOnTable;

    public CardView GetPlayedCard(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex > 3) return null;
        return playedCards[playerIndex];
    }

    /// <summary>
    /// Instantly clear the table without animation.
    /// </summary>
    public void ClearTable()
    {
        for (int i = 0; i < 4; i++)
        {
            if (playedCards[i] != null)
            {
                Destroy(playedCards[i].gameObject);
                playedCards[i] = null;
            }
        }
        cardsOnTable = 0;
    }
}
