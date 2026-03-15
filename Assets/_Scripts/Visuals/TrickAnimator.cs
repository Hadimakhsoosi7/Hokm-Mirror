using UnityEngine;
using System.Collections;

public class TrickAnimator : MonoBehaviour
{
    [Header("References")]
    public TableArea tableArea;
    public HandLayoutManager handLayout;
    public OpponentDisplay[] opponents;

    [Header("تنظیمات انیمیشن")]
    public float cardToTableDuration = 0.3f;
    public float delayBetweenPlays = 0.6f;
    public float collectDelay = 1.0f;

    /// <summary>
    /// یه دست کامل رو اجرا کن — ۴ بازیکن به ترتیب کارت میذارن
    /// </summary>
    public void PlayTrick(TrickPlay[] plays, int winnerIndex, System.Action onComplete = null)
    {
        StartCoroutine(TrickSequence(plays, winnerIndex, onComplete));
    }

    private IEnumerator TrickSequence(TrickPlay[] plays, int winnerIndex, System.Action onComplete)
    {
        for (int i = 0; i < plays.Length; i++)
        {
            TrickPlay play = plays[i];

            if (play.playerIndex == 0)
                yield return StartCoroutine(PlayMyCard(play));
            else
                yield return StartCoroutine(PlayOpponentCard(play));

            yield return new WaitForSeconds(delayBetweenPlays);
        }

        yield return new WaitForSeconds(collectDelay);

        // جمع کردن کارت‌ها
        bool collected = false;
        tableArea.CollectTrick(winnerIndex, () => collected = true);

        while (!collected)
            yield return null;

        yield return new WaitForSeconds(0.2f);
        onComplete?.Invoke();
    }

    private IEnumerator PlayMyCard(TrickPlay play)
    {
        CardView card = FindCardInHand(play.suit, play.rank);
        if (card == null) yield break;

        handLayout.RemoveCard(card);
        tableArea.PlayCard(0, card);

        yield return new WaitForSeconds(cardToTableDuration);
    }

    private IEnumerator PlayOpponentCard(TrickPlay play)
    {
        int oppIndex = play.playerIndex - 1;

        tableArea.PlayOpponentCard(play.playerIndex, play.suit, play.rank);

        if (oppIndex >= 0 && oppIndex < opponents.Length)
            opponents[oppIndex].RemoveCard();

        yield return new WaitForSeconds(cardToTableDuration);
    }

    private CardView FindCardInHand(string suit, string rank)
    {
        string cardName = $"{suit}_{rank}";
        foreach (var card in handLayout.GetCards())
        {
            if (card.GetCardName() == cardName)
                return card;
        }
        Debug.LogWarning($"TrickAnimator: card '{cardName}' not found in hand");
        return null;
    }
}

[System.Serializable]
public struct TrickPlay
{
    public int playerIndex;
    public string suit;
    public string rank;

    public TrickPlay(int playerIndex, string suit, string rank)
    {
        this.playerIndex = playerIndex;
        this.suit = suit;
        this.rank = rank;
    }
}
