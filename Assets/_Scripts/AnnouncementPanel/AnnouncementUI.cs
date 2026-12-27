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
    public bool IsLoadingPanel { get; private set; }
    public bool IsStartupResolved { get; private set; }

    private System.Collections.IEnumerator Start()
    {
        if (newsPanel == null) { Debug.LogError("[AnnouncementUI] newsPanel is not assigned.", this); IsStartupResolved = true; yield break; }
        newsPanel.SetActive(false);

        if (hasShownThisSession) { IsStartupResolved = true; yield break; }

        IsLoadingPanel = true;
        bool loaded = false;
        AnnouncementManager.PreloadAnnouncement(this, () => loaded = true);
        float deadline = Time.realtimeSinceStartup + 91f;
        while (!loaded && Time.realtimeSinceStartup < deadline) yield return null;
        IsLoadingPanel = false;
        if (loaded && LoadPanelData()) hasShownThisSession = true;
        IsStartupResolved = true;
    }

    private bool LoadPanelData()
    {
        AnnouncementData data = AnnouncementManager.CachedData;
        Sprite cachedSprite = AnnouncementManager.CachedSprite;

        if (data == null || !data.isActive)
            return false;

        if (cachedSprite == null)
        {
            GameLog.LogWarning("[AnnouncementUI] Sprite is null. Panel will not be shown.");
            return false;
        }

        if (titleText == null || messageText == null || bannerImage == null)
        {
            Debug.LogError("[AnnouncementUI] Required text/image references are missing.", this);
            return false;
        }

        titleText.text = data.title;

        if (subtitleText != null)
            subtitleText.text = data.subtitle;

        messageText.text = data.message;

        SetupButton(data);

        bannerImage.sprite = cachedSprite;

        ShowPanel();
        return true;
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
            {
                AnalyticsManager.Track("content_action", new { schema_v = 2, kind = "announcement", action = "click" });
                Application.OpenURL(targetUrl);
            }
        });
    }

    private void ShowPanel()
    {
        AutoPanelAnimator.OpenPopup(newsPanel);
        AnalyticsManager.Track("content_action", new { schema_v = 2, kind = "announcement", action = "view" });
        GameLog.Log("[AnnouncementUI] Showing panel; activeInHierarchy=" + newsPanel.activeInHierarchy);
    }

    public void ClosePanel()
    {
        AutoPanelAnimator.ClosePopup(newsPanel);
    }
}
