using UnityEngine;
using TMPro;

[RequireComponent(typeof(CanvasGroup))]
public class ChatBubbleUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Settings")]
    [SerializeField] private float displayDuration = 3f; // 👈 تایمر قابل تنظیم از اینسپکتور

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();

        // در ابتدا کاملاً مخفی باشد
        canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    public void ShowMessage(string text)
    {
        messageText.text = text;
        gameObject.SetActive(true);

        // متوقف کردن انیمیشن‌های قبلی (برای زمانی که کاربر پشت سر هم پیام می‌دهد)
        LeanTween.cancel(gameObject);

        // ریست کردن مقیاس و شفافیت برای شروع انیمیشن
        rectTransform.localScale = Vector3.one * 0.5f;
        canvasGroup.alpha = 0f;

        // انیمیشن ظاهر شدن روان و فنری
        LeanTween.alphaCanvas(canvasGroup, 1f, 0.2f);
        LeanTween.scale(rectTransform, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutElastic);

        // انیمیشن محو شدن بعد از اتمام تایمر
        LeanTween.alphaCanvas(canvasGroup, 0f, 0.3f)
            .setDelay(displayDuration)
            .setEase(LeanTweenType.easeOutCubic)
            .setOnComplete(() => gameObject.SetActive(false));
    }
}