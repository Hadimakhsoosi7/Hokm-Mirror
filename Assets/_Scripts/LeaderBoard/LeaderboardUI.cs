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

    [Header("Tab Banners")]
    [SerializeField] private Image tabBannerImage;
    [SerializeField] private Sprite dailyBannerSprite;
    [SerializeField] private Sprite weeklyBannerSprite;
    [SerializeField] private Sprite monthlyBannerSprite;
    [SerializeField] private GameObject dailyBanner;
    [SerializeField] private GameObject weeklyBanner;
    [SerializeField] private GameObject monthlyBanner;
    [SerializeField] private ScrollRect leaderboardScrollRect;
    private Coroutine resetScrollCoroutine;

    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Top 3 Podium UI")]
    [SerializeField] private TextMeshProUGUI podiumTitleText;
    [SerializeField] private LeaderboardTopRankUI rank1Holder;
    [SerializeField] private LeaderboardTopRankUI rank2Holder;
    [SerializeField] private LeaderboardTopRankUI rank3Holder;

    private bool _needsRefresh = false;
    private bool _needsPodiumRefresh = false;
    private string _currentTab = "monthly";

    private System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();

    private void Awake()
    {
        ResolveTabReferences();
        if (openButton != null) openButton.onClick.AddListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        if (monthlyTabBtn != null) monthlyTabBtn.onClick.AddListener(() => SwitchTab("monthly", 0));
        if (weeklyTabBtn != null) weeklyTabBtn.onClick.AddListener(() => SwitchTab("weekly", 1));
        if (dailyTabBtn != null) dailyTabBtn.onClick.AddListener(() => SwitchTab("daily", 2));

        if (panel != null) panel.SetActive(false);
    }

    private void ResolveTabReferences()
    {
        if (leaderboardScrollRect == null && content != null)
            leaderboardScrollRect = content.GetComponentInParent<ScrollRect>(true);
        if (panel == null) return;
        foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
        {
            if (dailyBanner == null && child.name == "LeaderboardBanner_01") dailyBanner = child.gameObject;
            if (weeklyBanner == null && child.name == "LeaderboardBanner_02") weeklyBanner = child.gameObject;
            if (monthlyBanner == null && child.name == "LeaderboardBanner_03") monthlyBanner = child.gameObject;
        }
    }

    private void ResetScrollToTop()
    {
        if (leaderboardScrollRect == null) return;
        leaderboardScrollRect.StopMovement();
        leaderboardScrollRect.verticalNormalizedPosition = 1f;
        if (resetScrollCoroutine != null) StopCoroutine(resetScrollCoroutine);
        if (isActiveAndEnabled)
            resetScrollCoroutine = StartCoroutine(ResetScrollAfterLayout());
    }

    private System.Collections.IEnumerator ResetScrollAfterLayout()
    {
        // Wait for deferred row destruction and the new list's layout to finish.
        yield return null;
        Canvas.ForceUpdateCanvases();
        leaderboardScrollRect.StopMovement();
        leaderboardScrollRect.verticalNormalizedPosition = 1f;
        resetScrollCoroutine = null;
    }

    private void OnDestroy()
    {
        if (openButton != null) openButton.onClick.RemoveListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.RemoveListener(ClosePanel);
    }

    private void OnEnable()
    {
        if (LeaderboardManager.Instance != null)
        {
            LeaderboardManager.Instance.OnLeaderboardUpdated += MarkForRefresh;
            LeaderboardManager.Instance.OnPreviousTop3Updated += MarkForPodiumRefresh;
        }
    }

    private void OnDisable()
    {
        if (resetScrollCoroutine != null) StopCoroutine(resetScrollCoroutine);
        resetScrollCoroutine = null;
        if (LeaderboardManager.Instance != null)
        {
            LeaderboardManager.Instance.OnLeaderboardUpdated -= MarkForRefresh;
            LeaderboardManager.Instance.OnPreviousTop3Updated -= MarkForPodiumRefresh;
        }
    }

    public void OpenPanel()
    {
        if (panel != null) AutoPanelAnimator.OpenPopup(panel);
        SwitchTab("monthly", 0);
    }

    public void ClosePanel()
    {
        if (panel != null)
        {
            AutoPanelAnimator animator = panel.GetComponent<AutoPanelAnimator>();
            if (animator != null) animator.ClosePanel();
            else AutoPanelAnimator.ClosePopup(panel);
        }
    }

    private void SwitchTab(string boardType, int index)
    {
        _currentTab = boardType;
        if (tabBannerImage != null)
        {
            Sprite banner = boardType == "daily" ? dailyBannerSprite :
                boardType == "weekly" ? weeklyBannerSprite : monthlyBannerSprite;
            if (banner != null) tabBannerImage.sprite = banner;
        }
        ResolveTabReferences();
        if (dailyBanner != null) dailyBanner.SetActive(boardType == "daily");
        if (weeklyBanner != null) weeklyBanner.SetActive(boardType == "weekly");
        if (monthlyBanner != null) monthlyBanner.SetActive(boardType == "monthly");
        ResetScrollToTop();

        if (monthlyTabBtn != null) monthlyTabBtn.gameObject.SetActive(index != 0);
        if (weeklyTabBtn != null) weeklyTabBtn.gameObject.SetActive(index != 1);
        if (dailyTabBtn != null) dailyTabBtn.gameObject.SetActive(index != 2);

        // <--- بخش جدید برای تنظیم متن تیتر سکو بر اساس نوع لیدربرد --->
        if (podiumTitleText != null)
        {
            switch (boardType)
            {
                case "daily":
                    podiumTitleText.text = "سلاطین روز گذشته";
                    break;
                case "weekly":
                    podiumTitleText.text = "سلاطین هفته گذشته";
                    break;
                case "monthly":
                    podiumTitleText.text = "سلاطین ماه گذشته";
                    break;
            }
        }
        // <----------------------------------------------------------->

        ResetPodiumAndList();

        // درخواست همزمان لیدربرد الان و لیدربرد دوره گذشته
        LeaderboardManager.Instance.FetchLeaderboard(boardType);
        LeaderboardManager.Instance.FetchPreviousTop3(boardType);
    }

    private void ResetPodiumAndList()
    {
        foreach (Transform child in content) Destroy(child.gameObject);

        if (emptyMessage != null) emptyMessage.SetActive(false);

        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);
    }

    // آپدیت لیست اصلی: نمایش همه بازیکنان دوره فعلی از نفر اول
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
        ResetScrollToTop();
    }

    // آپدیت سکوی افتخار: نمایش 3 نفر برتر دوره گذشته
    private void RefreshPodium()
    {
        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);

        var pastTop3 = LeaderboardManager.Instance.PreviousTop3Rows;

        foreach (var row in pastTop3)
        {
            if (row.Rank == 1 && rank1Holder != null)
            {
                rank1Holder.gameObject.SetActive(true);
                rank1Holder.Setup(row);
            }
            else if (row.Rank == 2 && rank2Holder != null)
            {
                rank2Holder.gameObject.SetActive(true);
                rank2Holder.Setup(row);
            }
            else if (row.Rank == 3 && rank3Holder != null)
            {
                rank3Holder.gameObject.SetActive(true);
                rank3Holder.Setup(row);
            }
        }
    }

    private void MarkForRefresh() { _needsRefresh = true; }
    private void MarkForPodiumRefresh() { _needsPodiumRefresh = true; }

    private void Update()
    {
        if (_needsRefresh)
        {
            _needsRefresh = false;
            RefreshList();
        }

        if (_needsPodiumRefresh)
        {
            _needsPodiumRefresh = false;
            RefreshPodium();
        }

        if (panel != null && panel.activeSelf && timerText != null)
        {
            UpdateTimerUI();
        }
    }

    private void UpdateTimerUI()
    {
        try
        {
            DateTime nowIran = TetraServer.ServerTime_utc.AddMinutes(270);
            TimeSpan timeLeft = TimeSpan.Zero;

            if (_currentTab == "daily")
            {
                // روزانه: بامداد فردا
                DateTime nextDay = nowIran.Date.AddDays(1);
                timeLeft = nextDay - nowIran;
            }
            else if (_currentTab == "weekly")
            {
                // هفتگی: محاسبه روزهای باقی‌مانده تا بامداد شنبه (Saturday)
                int daysUntilReset = ((int)DayOfWeek.Saturday - (int)nowIran.DayOfWeek + 7) % 7;
                if (daysUntilReset == 0) daysUntilReset = 7;

                DateTime nextResetDay = nowIran.Date.AddDays(daysUntilReset);
                timeLeft = nextResetDay - nowIran;
            }
            else if (_currentTab == "monthly")
            {
                // ماهانه: محاسبه روز اول ماه بعدیِ شمسی
                int currentYear = pc.GetYear(nowIran);
                int currentMonth = pc.GetMonth(nowIran);

                int nextMonth = currentMonth + 1;
                int nextYear = currentYear;

                if (nextMonth > 12)
                {
                    nextMonth = 1;
                    nextYear++;
                }

                // 🟢 روش بسیار ایمن‌تر برای ساخت تاریخ شمسی در یونیتی که ارور ToDateTime را دور می‌زند
                DateTime firstOfNextMonth = new DateTime(nextYear, nextMonth, 1, pc);
                timeLeft = firstOfNextMonth - nowIran;
            }

            // جلوگیری از نمایش اعداد منفی در زمان‌هایی که کلاینت لگ دارد
            if (timeLeft.TotalSeconds < 0)
            {
                timeLeft = TimeSpan.Zero;
            }

            // نمایش تایمر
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
        catch (System.Exception ex)
        {
            Debug.LogError("🛑 [Leaderboard Timer Error] " + ex.Message);
        }
    }
}
