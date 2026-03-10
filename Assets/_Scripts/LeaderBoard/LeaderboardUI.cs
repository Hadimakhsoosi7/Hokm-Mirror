using UnityEngine;
using UnityEngine.UI;
using Tetra;

public class LeaderboardUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Transform content;
    [SerializeField] private GameObject rowPrefab;
    [SerializeField] private GameObject emptyMessage;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    private void Awake()
    {
        if (openButton != null)
            openButton.onClick.AddListener(OpenPanel);

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePanel);

        if (panel != null)
            panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (openButton != null)
            openButton.onClick.RemoveListener(OpenPanel);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePanel);
    }

    private void OnEnable()
    {
        LeaderboardManager.Instance.OnLeaderboardUpdated += RefreshList;
    }

    private void OnDisable()
    {
        if (LeaderboardManager.Instance != null)
            LeaderboardManager.Instance.OnLeaderboardUpdated -= RefreshList;
    }

    public void OpenPanel()
    {
        if (panel != null)
            panel.SetActive(true);

        LeaderboardManager.Instance.FetchLeaderboard();
    }

    public void ClosePanel()
    {
        if (panel != null)
            panel.SetActive(false);
    }

    private void RefreshList()
    {
        foreach (Transform child in content)
            Destroy(child.gameObject);

        var rows = LeaderboardManager.Instance.Rows;

        if (emptyMessage != null)
            emptyMessage.SetActive(rows.Count == 0);

        foreach (var row in rows)
        {
            var obj = Instantiate(rowPrefab, content);
            obj.GetComponent<LeaderboardRowUI>().Setup(row);
        }
    }
}
