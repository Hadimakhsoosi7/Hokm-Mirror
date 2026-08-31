using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class AnnouncementUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject newsPanel;

    [Header("Texts")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Image")]
    [SerializeField] private Image bannerImage;

    [Header("Button")]
    [SerializeField] private Button actionButton;
    [SerializeField] private TextMeshProUGUI actionButtonText;

    private static bool hasShownThisSession;

    private void Start()
    {
        newsPanel.SetActive(false);

        if (!hasShownThisSession)
            LoadPanelData();
    }

    private void LoadPanelData()
    {
        AnnouncementManager.FetchAnnouncementConfig(data =>
        {
            if (data == null || !data.isActive)
                return;

            // بدون تصویر پنل نمایش داده نمی‌شود
            if (string.IsNullOrWhiteSpace(data.imageUrl))
            {
                Debug.LogWarning(
                    "[AnnouncementUI] Image URL is empty. Panel will not be shown."
                );

                return;
            }

            titleText.text = data.title;

            if (subtitleText != null)
                subtitleText.text = data.subtitle;

            messageText.text = data.message;

            SetupButton(data);

            StartCoroutine(DownloadImage(data.imageUrl));
        });
    }

    private void SetupButton(AnnouncementData data)
    {
        if (actionButton == null)
            return;

        actionButton.gameObject.SetActive(data.isButtonActive);

        if (!data.isButtonActive)
            return;

        if (actionButtonText != null)
            actionButtonText.text = data.buttonText;

        if (ColorUtility.TryParseHtmlString(
            data.buttonColor,
            out Color buttonColor))
        {
            actionButton.image.color = buttonColor;
        }

        actionButton.onClick.RemoveAllListeners();

        string targetUrl = data.buttonUrl;

        actionButton.onClick.AddListener(() =>
        {
            if (!string.IsNullOrWhiteSpace(targetUrl))
                Application.OpenURL(targetUrl);
        });
    }

    private IEnumerator DownloadImage(string url)
    {
        using (UnityWebRequest request =
               UnityWebRequestTexture.GetTexture(url))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "[AnnouncementUI] Image download failed: " +
                    request.error
                );

                // دانلود ناموفق: پنل نمایش داده نمی‌شود
                yield break;
            }

            Texture2D texture = DownloadHandlerTexture.GetContent(request);

            if (texture == null || texture.width <= 0 || texture.height <= 0)
            {
                Debug.LogError(
                    "[AnnouncementUI] Downloaded image is invalid."
                );

                // تصویر نامعتبر: پنل نمایش داده نمی‌شود
                yield break;
            }

            bannerImage.sprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f)
            );

            // فقط بعد از آماده‌شدن کامل تصویر
            ShowPanel();
        }
    }

    private void ShowPanel()
    {
        newsPanel.SetActive(true);
        hasShownThisSession = true;
    }

    public void ClosePanel()
    {
        newsPanel.SetActive(false);
    }
}