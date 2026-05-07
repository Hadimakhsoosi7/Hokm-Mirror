using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using RTLTMPro; // اگر برای کلمه "پایان رقابت" از فونت فارسی استفاده می‌کنی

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
    [SerializeField] private Button globalTabBtn;
    [SerializeField] private Button weeklyTabBtn;
    [SerializeField] private Button dailyTabBtn;

    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText; // متن نمایش تایمر

    private bool _needsRefresh = false;
    private string _currentTab = "global"; // ذخیره تب فعلی برای محاسبه تایمر

    private void Awake()
    {
        if (openButton != null) openButton.onClick.AddListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        if (globalTabBtn != null) globalTabBtn.onClick.AddListener(() => SwitchTab("global", 0));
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
        SwitchTab("global", 0);
    }

    public void ClosePanel()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void SwitchTab(string boardType, int index)
    {
        _currentTab = boardType; // تب فعلی را ذخیره می‌کنیم

        if (globalTabBtn != null) globalTabBtn.gameObject.SetActive(index != 0);
        if (weeklyTabBtn != null) weeklyTabBtn.gameObject.SetActive(index != 1);
        if (dailyTabBtn != null) dailyTabBtn.gameObject.SetActive(index != 2);

        foreach (Transform child in content) Destroy(child.gameObject);
        if (emptyMessage != null) emptyMessage.SetActive(false);

        // برای تب گلوبال تایمر را مخفی یا خط تیره می‌کنیم
        if (timerText != null)
        {
            if (_currentTab == "global")
                timerText.text = "رقابت دائمی";
        }

        LeaderboardManager.Instance.FetchLeaderboard(boardType);
    }

    private void RefreshList()
    {
        foreach (Transform child in content) Destroy(child.gameObject);

        var rows = LeaderboardManager.Instance.Rows;

        if (emptyMessage != null) emptyMessage.SetActive(rows.Count == 0);

        foreach (var row in rows)
        {
            var obj = Instantiate(rowPrefab, content);
            obj.GetComponent<LeaderboardRowUI>().Setup(row);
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

        // آپدیت کردن تایمر در هر فریم (اگر پنل باز باشد)
        if (panel != null && panel.activeSelf && timerText != null && _currentTab != "global")
        {
            UpdateTimerUI();
        }
    }

    // ======================== محاسبه زمان باقیمانده ========================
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