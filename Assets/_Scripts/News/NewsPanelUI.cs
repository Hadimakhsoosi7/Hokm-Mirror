using UnityEngine;
using UnityEngine.UI;

public class NewsPanelUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject newsPanel;

    [Header("Buttons")]
    [SerializeField] private Button closeButton;

    public static NewsPanelUI Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }
    }

    public void Open()
    {
        if (newsPanel != null)
        {
            AutoPanelAnimator.OpenPopup(newsPanel);
            AnalyticsManager.Track("content_action", new { schema_v = 2, kind = "news", action = "view" });
        }
    }

    public void Close()
    {
        if (newsPanel != null)
        {
            // بررسی وجود انیماتور برای بستن پنل (مانند پنل پروفایل)
            AutoPanelAnimator animator = newsPanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                AutoPanelAnimator.ClosePopup(newsPanel);
            }
        }
    }
}
