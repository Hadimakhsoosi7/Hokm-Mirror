using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;

public class LeaderboardUI : MonoBehaviour
{
    [Header("Main UI")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Transform content;
    [SerializeField] private GameObject rowPrefab;
    [SerializeField] private GameObject emptyMessage;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Tabs")]
    [SerializeField] private Button monthlyTabBtn;
    [SerializeField] private Button weeklyTabBtn;
    [SerializeField] private Button dailyTabBtn;

    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Top 3 Podium UI")]
    [SerializeField] private LeaderboardTopRankUI rank1Holder;
    [SerializeField] private LeaderboardTopRankUI rank2Holder;
    [SerializeField] private LeaderboardTopRankUI rank3Holder;

    private bool _needsRefresh = false;
    private string _currentTab = "monthly";

    private void Awake()
    {
        if (openButton != null) openButton.onClick.AddListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        if (monthlyTabBtn != null) monthlyTabBtn.onClick.AddListener(() => SwitchTab("monthly", 0));
        if (weeklyTabBtn != null) weeklyTabBtn.onClick.AddListener(() => SwitchTab("weekly", 1));
        if (dailyTabBtn != null) dailyTabBtn.onClick.AddListener(() => SwitchTab("daily", 2));

        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (openButton != null) openButton.onClick.RemoveListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.RemoveListener(ClosePanel);
    }

    private void OnEnable()
    {
        if (LeaderboardManager.Instance != null)
            LeaderboardManager.Instance.OnLeaderboardUpdated += MarkForRefresh;
    }

    private void OnDisable()
    {
        if (LeaderboardManager.Instance != null)
            LeaderboardManager.Instance.OnLeaderboardUpdated -= MarkForRefresh;
    }

    public void OpenPanel()
    {
        if (panel != null) panel.SetActive(true);
        SwitchTab("monthly", 0);
    }

    public void ClosePanel()
    {
        if (panel != null)
        {
            AutoPanelAnimator animator = panel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                panel.SetActive(false);
            }
        }
    }

    private void SwitchTab(string boardType, int index)
    {
        _currentTab = boardType;

        if (monthlyTabBtn != null) monthlyTabBtn.gameObject.SetActive(index != 0);
        if (weeklyTabBtn != null) weeklyTabBtn.gameObject.SetActive(index != 1);
        if (dailyTabBtn != null) dailyTabBtn.gameObject.SetActive(index != 2);

        ResetPodiumAndList();

        LeaderboardManager.Instance.FetchLeaderboard(boardType);
    }

    private void ResetPodiumAndList()
    {
        foreach (Transform child in content) Destroy(child.gameObject);

        if (emptyMessage != null) emptyMessage.SetActive(false);

        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);
    }

    private void RefreshList()
    {
        foreach (Transform child in content) Destroy(child.gameObject);

        var rows = LeaderboardManager.Instance.Rows;

        if (emptyMessage != null) emptyMessage.SetActive(rows.Count == 0);

        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);

        foreach (var row in rows)
        {
            if (row.Rank == 1)
            {
                if (rank1Holder != null)
                {
                    rank1Holder.gameObject.SetActive(true);
                    rank1Holder.Setup(row);
                }
            }
            else if (row.Rank == 2)
            {
                if (rank2Holder != null)
                {
                    rank2Holder.gameObject.SetActive(true);
                    rank2Holder.Setup(row);
                }
            }
            else if (row.Rank == 3)
            {
                if (rank3Holder != null)
                {
                    rank3Holder.gameObject.SetActive(true);
                    rank3Holder.Setup(row);
                }
            }
            else
            {
                var obj = Instantiate(rowPrefab, content);
                obj.GetComponent<LeaderboardRowUI>().Setup(row);
            }
        }
    }

    private void MarkForRefresh()
    {
        _needsRefresh = true;
    }

    private void Update()
    {
        if (_needsRefresh)
        {
            _needsRefresh = false;
            RefreshList();
        }

        if (panel != null && panel.activeSelf && timerText != null)
        {
            UpdateTimerUI();
        }
    }

    private void UpdateTimerUI()
    {
        DateTime now = TetraServer.ServerTime_utc;
        TimeSpan timeLeft = TimeSpan.Zero;

        if (_currentTab == "daily")
        {
            DateTime nextDay = now.Date.AddDays(1);
            timeLeft = nextDay - now;
        }
        else if (_currentTab == "weekly")
        {
            int daysUntilMonday = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
            if (daysUntilMonday == 0) daysUntilMonday = 7;

            DateTime nextMonday = now.Date.AddDays(daysUntilMonday);
            timeLeft = nextMonday - now;
        }
        else if (_currentTab == "monthly")
        {
            DateTime firstOfNextMonth = new DateTime(now.Year, now.Month, 1).AddMonths(1);
            timeLeft = firstOfNextMonth - now;
        }

        if (timeLeft.TotalDays >= 1)
        {
            timerText.text = string.Format("{0}d {1:D2}:{2:D2}:{3:D2}",
                timeLeft.Days, timeLeft.Hours, timeLeft.Minutes, timeLeft.Seconds);
        }
        else
        {
            timerText.text = string.Format("{0:D2}:{1:D2}:{2:D2}",
                timeLeft.Hours, timeLeft.Minutes, timeLeft.Seconds);
        }
    }
}