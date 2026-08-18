using UnityEngine;
using TMPro;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class ChatBubbleUI : MonoBehaviour
{
    [Header("UI References - Text")]
    [SerializeField] private GameObject textContainer;
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("UI References - Sticker")]
    [SerializeField] private GameObject stickerContainer;
    [SerializeField] private RawImage stickerRawImage;
    [SerializeField] private UIStickerPlayer stickerPlayer;

    [Header("Settings")]
    [SerializeField] private float displayDuration = 3f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();

        canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    public void ShowMessage(string text)
    {
        if (textContainer != null) textContainer.SetActive(true);
        if (stickerContainer != null) stickerContainer.SetActive(false);

        if (messageText != null) messageText.text = text;

        PlayBubbleAnimation();
    }

    // 🟢 متد آپدیت‌شده برای نمایش استیکر متحرک (جایگزین ShowSticker قبلی)
    public void ShowAnimatedSticker(Texture2D stickerTexture)
    {
        if (textContainer != null) textContainer.SetActive(false);
        if (stickerContainer != null) stickerContainer.SetActive(true);

        if (stickerRawImage != null)
        {
            stickerRawImage.texture = stickerTexture;
            stickerRawImage.uvRect = new Rect(0, 0, 1, 1); // ریست کردن برش به حالت کامل
        }

        if (stickerPlayer != null)
        {
            stickerPlayer.enabled = true; // روشن کردن پلیر
            stickerPlayer.SetupSticker();
        }

        PlayBubbleAnimation();
    }

    // 🟢 متد جدید برای نمایش استیکر ثابت
    public void ShowStaticSticker(Texture2D atlasTexture, Rect uvRect)
    {
        if (textContainer != null) textContainer.SetActive(false);
        if (stickerContainer != null) stickerContainer.SetActive(true);

        if (stickerRawImage != null)
        {
            stickerRawImage.texture = atlasTexture;
            stickerRawImage.uvRect = uvRect; // اعمال مختصات برش از روی عکس اصلی
            stickerRawImage.material = null; // حذف متریال شیدر برای جلوگیری از تداخل
        }

        if (stickerPlayer != null)
        {
            stickerPlayer.enabled = false; // خاموش کردن اسکریپت پلیر
        }

        PlayBubbleAnimation();
    }

    private void PlayBubbleAnimation()
    {
        gameObject.SetActive(true);

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);

        LeanTween.cancel(gameObject);

        rectTransform.localScale = Vector3.one * 0.5f;
        canvasGroup.alpha = 0f;

        LeanTween.alphaCanvas(canvasGroup, 1f, 0.2f);
        LeanTween.scale(rectTransform, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutElastic);

        LeanTween.alphaCanvas(canvasGroup, 0f, 0.3f)
            .setDelay(displayDuration)
            .setEase(LeanTweenType.easeOutCubic)
            .setOnComplete(() => gameObject.SetActive(false));
    }
}