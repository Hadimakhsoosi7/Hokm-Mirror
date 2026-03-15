using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class DealAnimator : MonoBehaviour
{
    [Header("References")]
    public HandLayoutManager handLayout;
    public CardSpriteDatabase spriteDatabase;
    public RectTransform deckPosition;

    [Header("Opponents")]
    public OpponentDisplay[] opponents;

    [Header("Animation Settings")]
    public float dealInterval = 0.12f;
    public float cardFlyDuration = 0.3f;
    public float flipDelay = 0.1f;
    public float batchDelay = 0.4f;

    /// <summary>
    /// Deal cards in round-robin order, 4 at a time like real Hokm.
    /// </summary>
    public void DealCards(List<CardData> myCards, int[] opponentCardCounts, System.Action onComplete = null)
    {
        StartCoroutine(DealSequence(myCards, opponentCardCounts, onComplete));
    }

    private IEnumerator DealSequence(List<CardData> myCards, int[] opponentCardCounts, System.Action onComplete)
    {
        int totalMyCards = myCards.Count;
        int myIndex = 0;
        int[] oppIndex = new int[3];

        int maxCards = Mathf.Max(totalMyCards,
            opponentCardCounts.Length > 0 ? opponentCardCounts[0] : 0,
            opponentCardCounts.Length > 1 ? opponentCardCounts[1] : 0,
            opponentCardCounts.Length > 2 ? opponentCardCounts[2] : 0);

        for (int round = 0; round < maxCards; round++)
        {
            // Player 0 — local player
            if (myIndex < totalMyCards)
            {
                DealToPlayer(myCards[myIndex]);
                myIndex++;
                yield return new WaitForSeconds(dealInterval);
            }

            // Player 1 — right
            if (opponents.Length > 0 && oppIndex[0] < opponentCardCounts[0])
            {
                DealToOpponent(0);
                oppIndex[0]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // Player 2 — top (across)
            if (opponents.Length > 1 && oppIndex[1] < opponentCardCounts[1])
            {
                DealToOpponent(1);
                oppIndex[1]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // Player 3 — left
            if (opponents.Length > 2 && oppIndex[2] < opponentCardCounts[2])
            {
                DealToOpponent(2);
                oppIndex[2]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // Short pause every 4 cards
            if ((round + 1) % 4 == 0)
            {
                yield return new WaitForSeconds(batchDelay);
            }
        }

        handLayout.RefreshLayout(true);

        yield return new WaitForSeconds(0.3f);
        onComplete?.Invoke();
    }

    /// <summary>
    /// Deal a card to the local player with flip animation.
    /// </summary>
    private void DealToPlayer(CardData data)
    {
        CardView card = handLayout.AddCard(data.suit, data.rank);
        RectTransform rt = card.GetComponent<RectTransform>();

        Vector2 startPos = deckPosition.anchoredPosition;
        Vector2 endPos = card.GetRestPosition();

        rt.anchoredPosition = startPos;
        rt.localScale = Vector3.one;

        card.ShowBack();

        LeanTween.move(rt, endPos, cardFlyDuration).setEaseOutQuad();

        LeanTween.delayedCall(card.gameObject, cardFlyDuration + flipDelay, () =>
        {
            card.Flip(true, null);
        });
    }

    /// <summary>
    /// Deal a face-down card to an opponent with fly animation.
    /// </summary>
    private void DealToOpponent(int opponentIndex)
    {
        if (opponentIndex >= opponents.Length) return;

        OpponentDisplay opp = opponents[opponentIndex];

        GameObject tempCard = new GameObject("DealTemp", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        tempCard.transform.SetParent(this.transform, false);

        RectTransform rt = tempCard.GetComponent<RectTransform>();
        UnityEngine.UI.Image img = tempCard.GetComponent<UnityEngine.UI.Image>();

        img.sprite = spriteDatabase.cardBack;
        img.preserveAspect = true;
        rt.sizeDelta = new Vector2(80, 120);
        rt.anchoredPosition = deckPosition.anchoredPosition;

        Vector2 targetPos = opp.GetCardTargetPosition();

        LeanTween.move(rt, targetPos, cardFlyDuration)
            .setEaseOutQuad()
            .setOnComplete(() =>
            {
                Destroy(tempCard);
                opp.AddCard();
            });
    }
}

/// <summary>
/// Raw card data for dealing.
/// </summary>
[System.Serializable]
public struct CardData
{
    public string suit;
    public string rank;

    public CardData(string suit, string rank)
    {
        this.suit = suit;
        this.rank = rank;
    }
}
