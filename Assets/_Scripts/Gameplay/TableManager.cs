using UnityEngine;
using CardGame.Visuals; // برای دسترسی به کلاس CardView

public enum LocalSeat
{
    Bottom = 0,
    Right = 1,
    Top = 2,
    Left = 3
}

public class TableManager : MonoBehaviour
{
    // ۱. اضافه شدن سینگلتون برای دسترسی راحت از همه کلاس‌ها (مخصوصا PlayerHand)
    public static TableManager Instance { get; private set; }

    [Header("Table Visuals (0:Bottom, 1:Right, 2:Top, 3:Left)")]
    public Transform[] handSplines;
    public Transform[] tableSlots;

    private int myServerIndex;

    private void Awake()
    {
        // راه‌اندازی سینگلتون
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void Initialize(int localServerIndex)
    {
        myServerIndex = localServerIndex;
    }

    public LocalSeat GetLocalSeat(int serverIndex)
    {
        // فرمول استاندارد و صحیح برای پیدا کردن جایگاه بازیکن نسبت به کلاینت فعلی
        int localIndex = (serverIndex - myServerIndex + 4) % 4;
        return (LocalSeat)localIndex;
    }

    public Transform GetSpline(int serverIndex)
    {
        return handSplines[(int)GetLocalSeat(serverIndex)];
    }

    public Transform GetSlot(int serverIndex)
    {
        return tableSlots[(int)GetLocalSeat(serverIndex)];
    }

    // ۲. اضافه شدن متد انتقال کارت به میز (استفاده شده در ExecutePlayCard)
    public void MoveCardToTable(CardView card, int serverIndex)
    {
        if (card == null) return;

        // پیدا کردن اسلات مخصوص این بازیکن روی میز
        Transform targetSlot = GetSlot(serverIndex);

        // تغییر والد کارت (Parent) به اسلات روی میز
        card.transform.SetParent(targetSlot, true);

        // متوقف کردن انیمیشن‌های در حال اجرای احتمالی (مثل مرتب‌سازی تو دست)
        LeanTween.cancel(card.gameObject);

        // انیمیشن حرکت به سمت مرکز اسلات میز
        LeanTween.move(card.gameObject, targetSlot.position, 0.4f).setEase(LeanTweenType.easeOutQuad);

        // چرخش کارت هماهنگ با اسلات میز (مثلاً کارت‌های سمت چپ و راست ۹۰ درجه می‌چرخند)
        LeanTween.rotate(card.gameObject, targetSlot.rotation.eulerAngles, 0.4f).setEase(LeanTweenType.easeOutQuad);

        // تنظیم مقیاس به سایز عادی (در صورتی که در دست تغییر مقیاس داده باشند)
        LeanTween.scale(card.gameObject, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutQuad);
    }

    public void ClearCardsFromTable()
    {
        foreach (Transform slot in tableSlots)
        {
            foreach (Transform child in slot)
            {
                Destroy(child.gameObject);
            }
        }
    }
}
