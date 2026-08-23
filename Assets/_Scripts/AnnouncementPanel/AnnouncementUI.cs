using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro; 

public class AnnouncementUI : MonoBehaviour
{
    [Header("UI Elements")]
    public GameObject newsPanel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI messageText;
    public Image bannerImage;

    private static bool hasShownThisSession = false;

    void Start()
    {
        newsPanel.SetActive(false);

        if (!hasShownThisSession)
        {
            LoadPanelData();
        }
    }

    private void LoadPanelData()
    {
        AnnouncementManager.FetchAnnouncementConfig((panelData) =>
        {
            if (panelData != null && panelData.isActive)
            {
                titleText.text = panelData.title;
                messageText.text = panelData.message;

                if (!string.IsNullOrEmpty(panelData.imageUrl))
                {
                    StartCoroutine(DownloadImage(panelData.imageUrl));
                }

                newsPanel.SetActive(true);

                hasShownThisSession = true;
            }
        });
    }

    IEnumerator DownloadImage(string url)
    {
        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                bannerImage.sprite = sprite;
            }
            else
            {
                Debug.LogError("[AnnouncementUI] Error downloading image: " + request.error);
            }
        }
    }

    public void ClosePanel()
    {
        newsPanel.SetActive(false);
    }
}