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
        // 🟢 چک کردن نال بودن (برای جلوگیری از ارور در پریفب‌های فقط-متن)
        if (textContainer != null) textContainer.SetActive(true);
        if (stickerContainer != null) stickerContainer.SetActive(false);

        if (messageText != null) messageText.text = text;

        PlayBubbleAnimation();
    }

    public void ShowSticker(Texture2D stickerTexture)
    {
        // 🟢 چک کردن نال بودن (برای جلوگیری از ارور در پریفب‌های فقط-استیکر)
        if (textContainer != null) textContainer.SetActive(false);
        if (stickerContainer != null) stickerContainer.SetActive(true);

        if (stickerRawImage != null) stickerRawImage.texture = stickerTexture;
        if (stickerPlayer != null) stickerPlayer.SetupSticker();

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