using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class DealAnimator : MonoBehaviour
{
    [Header("References")]
    public HandLayoutManager handLayout;
    public CardSpriteDatabase spriteDatabase;
    public RectTransform deckPosition;          // موقعیت دسته کارت (مبدأ پخش)

    [Header("نمایش حریفان")]
    public OpponentDisplay[] opponents;         // ۳ تا حریف

    [Header("تنظیمات انیمیشن")]
    public float dealInterval = 0.12f;          // فاصله زمانی بین هر کارت
    public float cardFlyDuration = 0.3f;        // مدت پرواز هر کارت
    public float flipDelay = 0.1f;              // تأخیر قبل از flip کارت خودمون
    public float batchDelay = 0.4f;             // تأخیر بین هر دسته ۴ تایی

    /// <summary>
    /// پخش کارت‌ها — ۴ تا ۴ تا مثل حکم واقعی
    /// </summary>
    public void DealCards(List<CardData> myCards, int[] opponentCardCounts, System.Action onComplete = null)
    {
        StartCoroutine(DealSequence(myCards, opponentCardCounts, onComplete));
    }

    private IEnumerator DealSequence(List<CardData> myCards, int[] opponentCardCounts, System.Action onComplete)
    {
        // حکم واقعی: ۴-۴-۵ یا ۵-۴-۴
        // ساده‌تر: یکی یکی پخش کن بین ۴ بازیکن
        int totalMyCards = myCards.Count;
        int myIndex = 0;
        int[] oppIndex = new int[3]; // شمارنده کارت هر حریف

        // تعداد کل دورها
        int maxCards = Mathf.Max(totalMyCards,
            opponentCardCounts.Length > 0 ? opponentCardCounts[0] : 0,
            opponentCardCounts.Length > 1 ? opponentCardCounts[1] : 0,
            opponentCardCounts.Length > 2 ? opponentCardCounts[2] : 0);

        for (int round = 0; round < maxCards; round++)
        {
            // بازیکن ۰ — خودمون
            if (myIndex < totalMyCards)
            {
                DealToPlayer(myCards[myIndex]);
                myIndex++;
                yield return new WaitForSeconds(dealInterval);
            }

            // بازیکن ۱ — راست
            if (opponents.Length > 0 && oppIndex[0] < opponentCardCounts[0])
            {
                DealToOpponent(0);
                oppIndex[0]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // بازیکن ۲ — روبرو
            if (opponents.Length > 1 && oppIndex[1] < opponentCardCounts[1])
            {
                DealToOpponent(1);
                oppIndex[1]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // بازیکن ۳ — چپ
            if (opponents.Length > 2 && oppIndex[2] < opponentCardCounts[2])
            {
                DealToOpponent(2);
                oppIndex[2]++;
                yield return new WaitForSeconds(dealInterval);
            }

            // هر ۴ کارت یه مکث کوچیک
            if ((round + 1) % 4 == 0)
            {
                yield return new WaitForSeconds(batchDelay);
            }
        }

        // چیدمان نهایی دست
        handLayout.RefreshLayout(true);

        yield return new WaitForSeconds(0.3f);
        onComplete?.Invoke();
    }

    /// <summary>
    /// پخش یه کارت به دست خودمون — با flip
    /// </summary>
    private void DealToPlayer(CardData data)
    {
        CardView card = handLayout.AddCard(data.suit, data.rank);
        RectTransform rt = card.GetComponent<RectTransform>();

        // شروع از موقعیت دسته
        Vector2 startPos = deckPosition.anchoredPosition;
        Vector2 endPos = card.GetRestPosition();

        rt.anchoredPosition = startPos;
        rt.localScale = Vector3.one;

        // اول پشت کارت
        card.ShowBack();

        // پرواز به سمت دست
        LeanTween.move(rt, endPos, cardFlyDuration).setEaseOutQuad();

        // بعد از رسیدن، flip کن
        LeanTween.delayedCall(card.gameObject, cardFlyDuration + flipDelay, () =>
        {
            card.Flip(true, null);
        });
    }

    /// <summary>
    /// پخش یه کارت به حریف — فقط پشت کارت پرواز میکنه
    /// </summary>
    private void DealToOpponent(int opponentIndex)
    {
        if (opponentIndex >= opponents.Length) return;

        OpponentDisplay opp = opponents[opponentIndex];

        // یه کارت موقت بساز برای انیمیشن
        GameObject tempCard = new GameObject("DealTemp", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        tempCard.transform.SetParent(this.transform, false);

        RectTransform rt = tempCard.GetComponent<RectTransform>();
        UnityEngine.UI.Image img = tempCard.GetComponent<UnityEngine.UI.Image>();

        img.sprite = spriteDatabase.cardBack;
        img.preserveAspect = true;
        rt.sizeDelta = new Vector2(80, 120);
        rt.anchoredPosition = deckPosition.anchoredPosition;

        // پرواز به سمت حریف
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
/// داده خام یه کارت برای پخش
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

/// <summary>
/// نمایش حریف — آواتار + تعداد کارت
/// </summary>
public class OpponentDisplay : MonoBehaviour
{
    public RectTransform cardTarget;            // نقطه‌ای که کارت‌ها بهش پرواز میکنن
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
        return cardTarget.anchoredPosition;
    }

    public int CardCount => cardCount;
}
