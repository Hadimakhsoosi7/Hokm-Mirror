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
    [SerializeField] private GameObject clanRowPrefab; // ClanLeaderbordListItem
    [SerializeField] private GameObject emptyMessage;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Tabs")]
    [SerializeField] private Button monthlyTabBtn;
    [SerializeField] private Button weeklyTabBtn;
    [SerializeField] private Button dailyTabBtn;
    [SerializeField] private Button clanTabBtn;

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

    [Header("Info Popup")]
    [SerializeField] private Button infoButton;     // fallback: "InfoBTN"
    [SerializeField] private GameObject infoPopup;  // fallback: "Info" (has AutoPanelAnimator)
    [SerializeField] private TextMeshProUGUI infoText;

    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Top 3 Podium UI")]
    [SerializeField] private TextMeshProUGUI podiumTitleText;
    [SerializeField] private LeaderboardTopRankUI rank1Holder;
    [SerializeField] private LeaderboardTopRankUI rank2Holder;
    [SerializeField] private LeaderboardTopRankUI rank3Holder;

    private volatile bool _needsRefresh;
    private volatile bool _needsPodiumRefresh;
    private string _currentTab = "monthly";
    private float nextTimerUpdate;
    private const string ClanTab = "clan_weekly";

    private System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();

    private void Awake()
    {
        ResolveTabReferences();
        if (openButton != null) openButton.onClick.AddListener(OpenPanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        if (monthlyTabBtn != null) monthlyTabBtn.onClick.AddListener(() => SwitchTab("monthly", 0));
        if (weeklyTabBtn != null) weeklyTabBtn.onClick.AddListener(() => SwitchTab("weekly", 1));
        if (dailyTabBtn != null) dailyTabBtn.onClick.AddListener(() => SwitchTab("daily", 2));
        if (clanTabBtn != null) clanTabBtn.onClick.AddListener(() => SwitchTab(ClanTab, 3));

        if (infoButton != null) infoButton.onClick.AddListener(OpenInfo);
        SetupInfoPopup();

        if (panel != null) panel.SetActive(false);
    }

    // A transparent full-screen layer under the popup content: any tap closes the popup.
    private void SetupInfoPopup()
    {
        if (infoPopup == null) return;
        if (infoText == null) infoText = infoPopup.GetComponentInChildren<TextMeshProUGUI>(true);
        foreach (var graphic in infoPopup.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

        var blocker = new GameObject("TapToClose", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)blocker.transform;
        rect.SetParent(infoPopup.transform, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(10000f, 10000f);
        var image = blocker.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;
        var button = blocker.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(CloseInfo);
    }

    private void OpenInfo()
    {
        if (infoPopup == null) return;
        if (infoText != null) infoText.text = InfoTextFor(_currentTab);
        AutoPanelAnimator.OpenPopup(infoPopup);
    }

    private void CloseInfo()
    {
        if (infoPopup != null) AutoPanelAnimator.ClosePopup(infoPopup);
    }

    private static string InfoTextFor(string tab)
    {
        switch (tab)
        {
            case "daily":
                return "مجموع کاپ‌های دریافتی در طول امروز";
            case "weekly":
                return "مجموع کاپ‌های دریافتی در طول هفته";
            case ClanTab:
                return "مجموع کاپ‌های دریافتی اعضای اتحاد در طول هفته";
            default:
                return "با شروع ماه جدید، کاپ‌های بالای 3000 تعدیل می‌شوند. بالاترین سطح بازشدهٔ قصر حفظ می‌شود.\n" +
                       "جایزهٔ نفر اول 900، نفر دوم 500، نفر سوم 300 و هر نفر از رتبهٔ چهارم تا دهم 100 اسکناس است.";
        }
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
            // Like the other tabs, the Button lives on the "DarkOverlay" child, which is hidden on the active tab.
            if (infoButton == null && child.name == "InfoBTN") infoButton = child.GetComponent<Button>();
            if (infoPopup == null && child.name == "Info" && child.parent == panel.transform) infoPopup = child.gameObject;
            if (podiumTitleText == null && child.name == "EftekharAfarinanTXT") podiumTitleText = child.GetComponent<TextMeshProUGUI>();
            if (clanTabBtn == null && child.name == "ClanTabBTN") clanTabBtn = child.GetComponentInChildren<Button>(true);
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
            LeaderboardManager.Instance.OnClanLeaderboardUpdated += MarkForRefresh;
            LeaderboardManager.Instance.OnPreviousClanTop3Updated += MarkForPodiumRefresh;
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
            LeaderboardManager.Instance.OnClanLeaderboardUpdated -= MarkForRefresh;
            LeaderboardManager.Instance.OnPreviousClanTop3Updated -= MarkForPodiumRefresh;
        }
    }

    public void OpenPanel()
    {
        AnalyticsManager.Track("leaderboard_open");
        if (infoPopup != null) infoPopup.SetActive(false);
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
        _needsRefresh = _needsPodiumRefresh = false;
        _currentTab = boardType;
        nextTimerUpdate = 0f;
        if (tabBannerImage != null)
        {
            Sprite banner = boardType == "daily" ? dailyBannerSprite :
                boardType == "weekly" || boardType == ClanTab ? weeklyBannerSprite : monthlyBannerSprite;
            if (banner != null) tabBannerImage.sprite = banner;
        }
        ResolveTabReferences();
        if (dailyBanner != null) dailyBanner.SetActive(boardType == "daily");
        if (weeklyBanner != null) weeklyBanner.SetActive(boardType == "weekly" || boardType == ClanTab);
        if (monthlyBanner != null) monthlyBanner.SetActive(boardType == "monthly");
        ResetScrollToTop();

        if (monthlyTabBtn != null) monthlyTabBtn.gameObject.SetActive(index != 0);
        if (weeklyTabBtn != null) weeklyTabBtn.gameObject.SetActive(index != 1);
        if (dailyTabBtn != null) dailyTabBtn.gameObject.SetActive(index != 2);
        if (clanTabBtn != null) clanTabBtn.gameObject.SetActive(index != 3);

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
                case ClanTab:
                    podiumTitleText.text = "اتحاد های برتر";
                    break;
            }
        }
        // <----------------------------------------------------------->

        ResetPodiumAndList();

        if (boardType == ClanTab)
        {
            LeaderboardManager.Instance.FetchClanLeaderboard();
            LeaderboardManager.Instance.FetchPreviousClanTop3();
            return;
        }

        // درخواست همزمان لیدربرد الان و لیدربرد دوره گذشته
        LeaderboardManager.Instance.FetchLeaderboard(boardType);
        LeaderboardManager.Instance.FetchPreviousTop3(boardType);
    }

    private void ResetPodiumAndList()
    {
        LeaderboardPinnedRow.Clear(leaderboardScrollRect, content);

        if (emptyMessage != null) emptyMessage.SetActive(false);

        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);
    }

    // آپدیت لیست اصلی: نمایش همه بازیکنان دوره فعلی از نفر اول
    private void RefreshList()
    {
        LeaderboardPinnedRow.Clear(leaderboardScrollRect, content);

        if (_currentTab == ClanTab)
        {
            RefreshClanList();
            return;
        }

        var rows = LeaderboardManager.Instance.Rows;
        var mine = LeaderboardManager.Instance.MyRow;
        LeaderboardRowUI myView = null;
        if (emptyMessage != null) emptyMessage.SetActive(rows.Count == 0);

        foreach (var row in rows)
        {
            var view = Instantiate(rowPrefab, content).GetComponent<LeaderboardRowUI>();
            view.Setup(row);
            if (row == mine) myView = view;
        }
        LeaderboardPinnedRow.ShowPlayer(leaderboardScrollRect, rowPrefab, mine, myView, rows.Count);
        ResetScrollToTop();
    }

    private void RefreshClanList()
    {
        var manager = LeaderboardManager.Instance;
        var rows = manager.ClanRows;
        var mine = manager.MyClanRow;
        string myClanId = mine != null ? mine.ClanId : null;
        LeaderboardRowUI myView = null;

        if (emptyMessage != null) emptyMessage.SetActive(rows.Count == 0);

        GameObject prefab = clanRowPrefab != null ? clanRowPrefab : rowPrefab;
        foreach (var row in rows)
        {
            bool isMine = !string.IsNullOrEmpty(myClanId) && row.ClanId == myClanId;
            var view = AddClanRow(prefab, row, isMine);
            if (isMine) myView = view;
        }

        if (mine != null)
        {
            bool listed = myView != null;
            if (!listed) myView = AddClanRow(prefab, mine, true);
            LeaderboardPinnedRow.Pin(leaderboardScrollRect, myView, listed);
        }
        ResetScrollToTop();
    }

    private LeaderboardRowUI AddClanRow(GameObject prefab, ClanLeaderboardRow row, bool isMine)
    {
        var obj = Instantiate(prefab, content);
        var ui = obj.GetComponent<LeaderboardRowUI>();
        if (ui != null) ui.SetupClan(row, isMine, LeaderboardManager.Instance.ClanRows.Count);
        return ui;
    }

    // آپدیت سکوی افتخار: نمایش 3 نفر برتر دوره گذشته
    private void RefreshPodium()
    {
        if (rank1Holder != null) rank1Holder.gameObject.SetActive(false);
        if (rank2Holder != null) rank2Holder.gameObject.SetActive(false);
        if (rank3Holder != null) rank3Holder.gameObject.SetActive(false);

        if (_currentTab == ClanTab)
        {
            foreach (var row in LeaderboardManager.Instance.PreviousClanTop3Rows)
            {
                LeaderboardTopRankUI holder = row.Rank == 1 ? rank1Holder : row.Rank == 2 ? rank2Holder : row.Rank == 3 ? rank3Holder : null;
                if (holder == null) continue;
                holder.gameObject.SetActive(true);
                holder.SetupClan(row);
            }
            return;
        }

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

        if (Time.unscaledTime >= nextTimerUpdate && panel != null && panel.activeInHierarchy && timerText != null)
        {
            nextTimerUpdate = Time.unscaledTime + 1f;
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
            else if (_currentTab == "weekly" || _currentTab == ClanTab)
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
