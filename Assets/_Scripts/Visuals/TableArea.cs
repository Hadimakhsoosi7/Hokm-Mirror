using UnityEngine;
using System.Collections.Generic;

public class TableArea : MonoBehaviour
{
    [Header("جایگاه ۴ کارت روی میز")]
    public RectTransform[] slots = new RectTransform[4];
    // slots[0] = بازیکن پایین (خودمون)
    // slots[1] = بازیکن راست
    // slots[2] = بازیکن بالا (روبرو)
    // slots[3] = بازیکن چپ

    [Header("تنظیمات")]
    public float playAnimDuration = 0.35f;
    public float collectDelay = 0.8f;
    public CardSpriteDatabase spriteDatabase;
    public GameObject cardPrefab;

    private CardView[] playedCards = new CardView[4];
    private int cardsOnTable = 0;

    /// <summary>
    /// کارت بازیکن رو با انیمیشن بذار روی میز
    /// </summary>
    public void PlayCard(int playerIndex, CardView card)
    {
        if (playerIndex < 0 || playerIndex > 3) return;

        // کارت رو از parent قبلی جدا کن و بیار زیر TableArea
        card.transform.SetParent(this.transform, true);

        RectTransform target = slots[playerIndex];
        Vector2 targetPos = target.anchoredPosition;

        // انیمیشن حرکت به سمت slot
        RectTransform rt = card.GetComponent<RectTransform>();
        LeanTween.cancel(card.gameObject);
        LeanTween.move(rt, targetPos, playAnimDuration).setEaseOutQuad();
        LeanTween.rotateZ(card.gameObject, 0f, playAnimDuration).setEaseOutQuad();

        // رو کارت رو نشون بده
        card.ShowFront();

        playedCards[playerIndex] = card;
        cardsOnTable++;

        // ترتیب نمایش — آخرین کارت بازی شده روی بقیه
        card.transform.SetAsLastSibling();
    }

    /// <summary>
    /// کارت حریف رو بساز و بذار روی میز (چون کارت حریف تو دست ما نیست)
    /// </summary>
    public void PlayOpponentCard(int playerIndex, string suit, string rank)
    {
        if (playerIndex < 0 || playerIndex > 3) return;

        GameObject cardObj = Instantiate(cardPrefab, this.transform);
        CardView card = cardObj.GetComponent<CardView>();

        Sprite front = spriteDatabase.GetSprite(suit, rank);
        card.Init(suit, rank, front, spriteDatabase.cardBack);
        card.SetPlayable(false);

        // شروع از موقعیت بازیکن مربوطه (لبه صفحه)
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchoredPosition = GetEdgePosition(playerIndex);

        PlayCard(playerIndex, card);
    }

    /// <summary>
    /// موقعیت لبه صفحه برای هر بازیکن (مبدأ انیمیشن حریف)
    /// </summary>
    private Vector2 GetEdgePosition(int playerIndex)
    {
        switch (playerIndex)
        {
            case 0: return new Vector2(0, -400);    // پایین
            case 1: return new Vector2(400, 0);     // راست
            case 2: return new Vector2(0, 400);     // بالا
            case 3: return new Vector2(-400, 0);    // چپ
            default: return Vector2.zero;
        }
    }

    /// <summary>
    /// همه کارت‌های روی میز رو جمع کن به سمت برنده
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

        // ریست
        playedCards = new CardView[4];
        cardsOnTable = 0;
    }

    /// <summary>
    /// میز خالیه؟
    /// </summary>
    public bool IsEmpty => cardsOnTable == 0;

    /// <summary>
    /// چند کارت روی میزه؟
    /// </summary>
    public int CardsOnTable => cardsOnTable;

    /// <summary>
    /// کارت بازی شده توسط یه بازیکن خاص
    /// </summary>
    public CardView GetPlayedCard(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex > 3) return null;
        return playedCards[playerIndex];
    }

    /// <summary>
    /// پاک کردن فوری بدون انیمیشن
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
