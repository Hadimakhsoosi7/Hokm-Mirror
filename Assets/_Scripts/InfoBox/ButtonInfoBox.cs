using UnityEngine;
using UnityEngine.EventSystems;

public class ButtonInfoBox : MonoBehaviour, IPointerClickHandler, IDeselectHandler
{
    [Header("Info Box Settings")]
    public GameObject infoBox;

    private void Start()
    {
        if (infoBox != null)
        {
            infoBox.SetActive(false);
            infoBox.transform.localScale = Vector3.zero; // مقیاس اولیه برای انیمیشن
        }
    }

    // 🟢 متد باز شدن با انیمیشن
    private void OpenInfoBox()
    {
        if (infoBox == null) return;

        LeanTween.cancel(infoBox); // اگر انیمیشن قبلی در حال اجراست متوقفش کن
        infoBox.SetActive(true);
        infoBox.transform.localScale = Vector3.zero;

        // انیمیشن نرم بزرگ شدن (easeOutBack افکت فنری جذابی میده)
        LeanTween.scale(infoBox, Vector3.one, 0.25f).setEase(LeanTweenType.easeOutBack);
    }

    // 🟢 متد بسته شدن با انیمیشن
    private void CloseInfoBox()
    {
        if (infoBox == null || !infoBox.activeSelf) return;

        LeanTween.cancel(infoBox);

        // انیمیشن نرم کوچک شدن
        LeanTween.scale(infoBox, Vector3.zero, 0.15f).setEase(LeanTweenType.easeInBack).setOnComplete(() =>
        {
            infoBox.SetActive(false);
        });
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (infoBox != null)
        {
            if (infoBox.activeSelf)
            {
                // اگر باز بود، ببندش و از حالت انتخاب خارج شو
                CloseInfoBox();
                EventSystem.current.SetSelectedGameObject(null);
            }
            else
            {
                // اگر بسته بود، بازش کن و این آبجکت رو به عنوان فوکوس تنظیم کن
                OpenInfoBox();
                EventSystem.current.SetSelectedGameObject(this.gameObject);
            }
        }
    }

    public void OnDeselect(BaseEventData eventData)
    {
        // وقتی جای دیگه‌ای کلیک بشه، این متد خودکار اجرا میشه و باکس بسته میشه
        CloseInfoBox();
    }
}