using TMPro;
using UnityEngine;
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

    public bool IsPanelVisible => newsPanel != null && newsPanel.activeInHierarchy;

    private void Start()
    {
        newsPanel.SetActive(false);

        if (!hasShownThisSession)
        {
            hasShownThisSession = true;
            LoadPanelData();
        }
    }

    private void LoadPanelData()
    {
        AnnouncementData data = AnnouncementManager.CachedData;
        Sprite cachedSprite = AnnouncementManager.CachedSprite;

        if (data == null || !data.isActive)
            return;

        if (cachedSprite == null)
        {
            Debug.LogWarning("[AnnouncementUI] Sprite is null. Panel will not be shown.");
            return;
        }

        titleText.text = data.title;

        if (subtitleText != null)
            subtitleText.text = data.subtitle;

        messageText.text = data.message;

        SetupButton(data);

        bannerImage.sprite = cachedSprite;

        ShowPanel();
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

        if (ColorUtility.TryParseHtmlString(data.buttonColor, out Color buttonColor))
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

    private void ShowPanel()
    {
        newsPanel.SetActive(true);
    }

    public void ClosePanel()
    {
        newsPanel.SetActive(false);
    }
}
