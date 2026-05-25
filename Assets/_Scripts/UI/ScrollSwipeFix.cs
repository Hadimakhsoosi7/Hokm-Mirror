using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(ScrollRect))]
public class ScrollSwipeFix : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private ScrollRect scrollRect;
    private bool isHorizontalSwipe;

    void Awake()
    {
        // گرفتن رفرنس کامپوننت اسکرول در همین آبجکت
        scrollRect = GetComponent<ScrollRect>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // تشخیص اینکه کاربر انگشتش رو بیشتر به صورت افقی (تغییر تب) کشیده یا عمودی (اسکرول لیست)
        isHorizontalSwipe = Mathf.Abs(eventData.delta.x) > Mathf.Abs(eventData.delta.y);

        if (isHorizontalSwipe)
        {
            // اسکرولر فروشگاه رو موقتاً خاموش می‌کنیم تا جلوی حرکت لیست و لرزش رو بگیره
            scrollRect.enabled = false;

            // رویداد لمس رو مستقیماً به اسکریپت منوی پایین پاس می‌دیم
            if (FooterMenu.Instance != null)
            {
                FooterMenu.Instance.OnBeginDrag(eventData);
            }
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isHorizontalSwipe && FooterMenu.Instance != null)
        {
            FooterMenu.Instance.OnDrag(eventData);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (isHorizontalSwipe && FooterMenu.Instance != null)
        {
            FooterMenu.Instance.OnEndDrag(eventData);

            // بعد از پایان سوایپ، اسکرولر رو دوباره روشن می‌کنیم تا برای لمس‌های بعدی آماده باشه
            scrollRect.enabled = true;
        }
    }
}