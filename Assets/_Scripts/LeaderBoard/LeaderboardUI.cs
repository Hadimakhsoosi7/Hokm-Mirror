/*using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using Tetra;

public class LeaderboardUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Transform rowContainer;
    [SerializeField] private GameObject rowPrefab;

    [Header("Tabs")]
    [SerializeField] private Button globalTabButton;
    [SerializeField] private Button weeklyTabButton;
    [SerializeField] private Button dailyTabButton;

    [Header("Buttons")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button refreshButton;

    [Header("Player Info")]
    [SerializeField] private TextMeshProUGUI playerRankText;
    [SerializeField] private TextMeshProUGUI playerScoreText;
    [SerializeField] private TextMeshProUGUI resetTimerText;

    private string currentTab = "Global";
    private List<GameObject> activeRows = new List<GameObject>();

    private void Start()
    {
        closeButton.onClick.AddListener(Close);
        refreshButton.onClick.AddListener(RefreshCurrent);

        globalTabButton.onClick.AddListener(() => SwitchTab("Global"));
        weeklyTabButton.onClick.AddListener(() => SwitchTab("Weekly"));
        dailyTabButton.onClick.AddListener(() => SwitchTab("Daily"));

        LeaderboardManager.Instance.OnLeaderboardLoaded += OnLeaderboardLoaded;

        panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (LeaderboardManager.Instance != null)
            LeaderboardManager.Instance.OnLeaderboardLoaded -= OnLeaderboardLoaded;
    }

    public void Open()
    {
        panel.SetActive(true);
        LeaderboardManager.Instance.FetchAll(() => SwitchTab(currentTab));
    }

    public void Close()
    {
        panel.SetActive(false);
    }

    private void SwitchTab(string tab)
    {
        currentTab = tab;

        globalTabButton.interactable = tab != "Global";
        weeklyTabButton.interactable = tab != "Weekly";
        dailyTabButton.interactable = tab != "Daily";

        PopulateRows();
        UpdatePlayerInfo();

        if (tab != "Global")
            InvokeRepeating(nameof(UpdateResetTimer), 0f, 1f);
        else
            CancelInvoke(nameof(UpdateResetTimer));
    }

    private void OnLeaderboardLoaded(string leaderboardName)
    {
        if (leaderboardName == currentTab)
        {
            PopulateRows();
            UpdatePlayerInfo();
        }
    }

    private void RefreshCurrent()
    {
        switch (currentTab)
        {
            case "Global": LeaderboardManager.Instance.FetchGlobal(); break;
            case "Weekly": LeaderboardManager.Instance.FetchWeekly(); break;
            case "Daily": LeaderboardManager.Instance.FetchDaily(); break;
        }
    }

    private void PopulateRows()
    {
        // پاک کردن ردیف‌های قبلی
        foreach (var row in activeRows)
            Destroy(row);
        activeRows.Clear();

        var result = GetCurrentResult();
        if (result == null || !result.Status) return;

        string myAccountId = TetraServer.AccountId;

        // نمایش ردیف‌ها
        foreach (var row in result.TopAndNear)
        {
            GameObject rowObj = Instantiate(rowPrefab, rowContainer);
            var rowUI = rowObj.GetComponent<LeaderboardRowUI>();

            bool isMe = row.Info?.AccountId == myAccountId;
            rowUI.Setup(row, isMe);

            activeRows.Add(rowObj);
        }
    }

    private void UpdatePlayerInfo()
    {
        var result = GetCurrentResult();
        if (result == null || !result.Status) return;

        string myAccountId = TetraServer.AccountId;
        var myRow = result.TopAndNear.Find(r => r.Info?.AccountId == myAccountId);

        if (myRow != null)
        {
            playerRankText.text = $"رتبه شما: {myRow.Rank}";
            playerScoreText.text = $"امتیاز: {myRow.Score:N0}";
        }
        else
        {
            int trophy = LeaderboardManager.Instance.GetCurrentTrophy();
            playerRankText.text = "رتبه: -";
            playerScoreText.text = $"امتیاز: {trophy}";
        }
    }

    private void UpdateResetTimer()
    {
        var result = GetCurrentResult();
        if (result == null || resetTimerText == null) return;

        var timeLeft = result.ResetAfter;
        if (timeLeft.TotalSeconds > 0)
        {
            resetTimerText.text = $"ریست: {timeLeft.Hours:D2}:{timeLeft.Minutes:D2}:{timeLeft.Seconds:D2}";
        }
        else
        {
            resetTimerText.text = "در حال ریست...";
            RefreshCurrent();
        }
    }

    private TetraServer.Leaderboard.Result GetCurrentResult()
    {
        return currentTab switch
        {
            "Global" => LeaderboardManager.Instance.GlobalResult,
            "Weekly" => LeaderboardManager.Instance.WeeklyResult,
            "Daily" => LeaderboardManager.Instance.DailyResult,
            _ => null
        };
    }
}
*/