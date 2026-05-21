using UnityEngine;
using TMPro;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class ChatBubbleUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Settings")]
    [SerializeField] private float displayDuration = 3f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();

        // چون تو ادیتور روشنشون کردیم، یونیتی الان سایزشون رو حساب کرده.
        // حالا اینجا خودمون شفافیت رو صفر می‌کنیم و خاموشش می‌کنیم تا وقتش برسه.
        canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    public void ShowMessage(string text)
    {
        messageText.text = text;
        gameObject.SetActive(true);

        // آپدیت کردن اجباری سایز بوم (Canvas) برای اطمینان 100 درصدی
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);

        // متوقف کردن انیمیشن‌های قبلی
        LeanTween.cancel(gameObject);

        // ریست کردن مقیاس و شفافیت برای شروع انیمیشن
        rectTransform.localScale = Vector3.one * 0.5f;
        canvasGroup.alpha = 0f;

        // انیمیشن ظاهر شدن روان و فنری
        LeanTween.alphaCanvas(canvasGroup, 1f, 0.2f);
        LeanTween.scale(rectTransform, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutElastic);

        // انیمیشن محو شدن
        LeanTween.alphaCanvas(canvasGroup, 0f, 0.3f)
            .setDelay(displayDuration)
            .setEase(LeanTweenType.easeOutCubic)
            .setOnComplete(() => gameObject.SetActive(false));
    }
}