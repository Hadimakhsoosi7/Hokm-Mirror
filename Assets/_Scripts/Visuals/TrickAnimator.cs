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
    public float scorePopDuration = 0.5f;

    [Header("UI امتیاز")]
    public TMPro.TextMeshProUGUI[] scoreTexts;  // امتیاز ۴ بازیکن (تعداد دست برده)
    public GameObject scorePopPrefab;           // پاپ‌آپ +۱ وقتی دست میبری

    private int[] tricksCaptured = new int[4];

    /// <summary>
    /// یه دست کامل رو اجرا کن — ۴ بازیکن به ترتیب کارت میذارن
    /// </summary>
    public void PlayTrick(TrickPlay[] plays, int winnerIndex, System.Action onComplete = null)
    {
        StartCoroutine(TrickSequence(plays, winnerIndex, onComplete));
    }

    private IEnumerator TrickSequence(TrickPlay[] plays, int winnerIndex, System.Action onComplete)
    {
        // هر بازیکن به ترتیب کارتش رو بازی میکنه
        for (int i = 0; i < plays.Length; i++)
        {
            TrickPlay play = plays[i];

            if (play.playerIndex == 0)
            {
                // کارت خودمون — از دست حذف کن و بذار روی میز
                yield return StartCoroutine(PlayMyCard(play));
            }
            else
            {
                // کارت حریف
                yield return StartCoroutine(PlayOpponentCard(play));
            }

            yield return new WaitForSeconds(delayBetweenPlays);
        }

        // مکث قبل از جمع کردن
        yield return new WaitForSeconds(collectDelay);

        // امتیاز برنده
        tricksCaptured[winnerIndex]++;
        UpdateScoreUI(winnerIndex);
        ShowScorePop(winnerIndex);

        // جمع کردن کارت‌ها
        bool collected = false;
        tableArea.CollectTrick(winnerIndex, () => collected = true);

        // صبر کن تا جمع بشه
        while (!collected)
            yield return null;

        yield return new WaitForSeconds(0.2f);
        onComplete?.Invoke();
    }

    /// <summary>
    /// کارت خودمون رو بازی کن
    /// </summary>
    private IEnumerator PlayMyCard(TrickPlay play)
    {
        // پیدا کن تو دست
        CardView card = FindCardInHand(play.suit, play.rank);
        if (card == null) yield break;

        // از دست حذف کن
        handLayout.RemoveCard(card);

        // بذار روی میز
        tableArea.PlayCard(0, card);

        yield return new WaitForSeconds(cardToTableDuration);
    }

    /// <summary>
    /// کارت حریف رو بازی کن
    /// </summary>
    private IEnumerator PlayOpponentCard(TrickPlay play)
    {
        int oppIndex = play.playerIndex - 1; // 1→0, 2→1, 3→2

        // کارت حریف رو بساز و بذار روی میز
        tableArea.PlayOpponentCard(play.playerIndex, play.suit, play.rank);

        // تعداد کارت حریف رو کم کن
        if (oppIndex >= 0 && oppIndex < opponents.Length)
        {
            opponents[oppIndex].RemoveCard();
        }

        yield return new WaitForSeconds(cardToTableDuration);
    }

    /// <summary>
    /// کارت رو تو دست پیدا کن
    /// </summary>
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

    /// <summary>
    /// آپدیت UI امتیاز
    /// </summary>
    private void UpdateScoreUI(int playerIndex)
    {
        if (playerIndex < scoreTexts.Length && scoreTexts[playerIndex] != null)
        {
            scoreTexts[playerIndex].text = tricksCaptured[playerIndex].ToString();
        }
    }

    /// <summary>
    /// پاپ‌آپ +۱ بالای سر برنده
    /// </summary>
    private void ShowScorePop(int playerIndex)
    {
        if (scorePopPrefab == null) return;

        Vector2 popPos = GetPlayerPopPosition(playerIndex);

        GameObject pop = Instantiate(scorePopPrefab, this.transform);
        RectTransform rt = pop.GetComponent<RectTransform>();
        rt.anchoredPosition = popPos;

        // انیمیشن بالا رفتن و محو شدن
        CanvasGroup cg = pop.GetComponent<CanvasGroup>();
        if (cg == null) cg = pop.AddComponent<CanvasGroup>();

        LeanTween.moveY(rt, popPos.y + 60f, scorePopDuration).setEaseOutQuad();
        LeanTween.alphaCanvas(cg, 0f, scorePopDuration)
            .setEaseInQuad()
            .setOnComplete(() => Destroy(pop));
    }

    private Vector2 GetPlayerPopPosition(int playerIndex)
    {
        switch (playerIndex)
        {
            case 0: return new Vector2(0, -200);
            case 1: return new Vector2(300, 0);
            case 2: return new Vector2(0, 200);
            case 3: return new Vector2(-300, 0);
            default: return Vector2.zero;
        }
    }

    /// <summary>
    /// ریست امتیازها برای دور جدید
    /// </summary>
    public void ResetTricks()
    {
        tricksCaptured = new int[4];
        for (int i = 0; i < scoreTexts.Length; i++)
        {
            if (scoreTexts[i] != null)
                scoreTexts[i].text = "0";
        }
    }

    /// <summary>
    /// تعداد دست‌های برده شده
    /// </summary>
    public int GetTricksCaptured(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex > 3) return 0;
        return tricksCaptured[playerIndex];
    }
}

/// <summary>
/// داده یه بازی تو یه دست
/// </summary>
[System.Serializable]
public struct TrickPlay
{
    public int playerIndex;     // 0=خودمون, 1=راست, 2=روبرو, 3=چپ
    public string suit;
    public string rank;

    public TrickPlay(int playerIndex, string suit, string rank)
    {
        this.playerIndex = playerIndex;
        this.suit = suit;
        this.rank = rank;
    }
}
