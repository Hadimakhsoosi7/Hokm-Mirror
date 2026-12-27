using System;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using UnityEngine;
using UnityEngine.UI;

public sealed class PopularPalacesLeaderboardUI : MonoBehaviour
{
    [Serializable]
    private sealed class PodiumSlot
    {
        public LeaderboardTopRankUI view;
        public GameObject badge;

        public void SetVisible(bool visible)
        {
            view.gameObject.SetActive(visible);
            badge.SetActive(visible);
        }
    }

    [SerializeField] private PodiumSlot[] podium;
    [SerializeField] private UnityEngine.UI.ScrollRect scrollRect;
    [SerializeField] private LeaderboardRowUI rowPrefab;

    [Header("Info Popup")]
    [SerializeField] private Button infoButton;
    [SerializeField] private RectTransform infoPopup;

    private LeaderboardManager manager;
    private volatile bool needsRefresh;
    private volatile bool needsReload;
    private Coroutine resetScrollCoroutine;

    private void Awake()
    {
        SetupInfoPopup();
        if (infoButton != null) infoButton.onClick.AddListener(OpenInfo);
    }

    private void OnDestroy()
    {
        if (infoButton != null) infoButton.onClick.RemoveListener(OpenInfo);
    }

    private void SetupInfoPopup()
    {
        if (infoPopup == null) return;
        infoPopup.gameObject.SetActive(false);
        var text = infoPopup.GetComponentInChildren<RTLTMPro.RTLTextMeshPro>(true);
        if (text != null)
            text.text = "این جدول همیشگی است و قصرها را بر اساس تعداد لایک‌های فعال رتبه‌بندی می‌کند. هر لایک ۱ اسکناس هزینه دارد. برداشتن لایک رایگان است و اسکناس برنمی‌گردد؛ لایک دوباره ۱ اسکناس دیگر هزینه دارد. هر حساب در هر لحظه فقط یک لایک برای هر قصر دارد و جدول ریست نمی‌شود.";
        foreach (var graphic in infoPopup.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

        // Match the normal leaderboard: tapping anywhere closes the info popup.
        var blocker = new GameObject("TapToClose", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)blocker.transform;
        rect.SetParent(infoPopup, false);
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
        if (infoPopup != null) AutoPanelAnimator.OpenPopup(infoPopup.gameObject);
    }

    private void CloseInfo()
    {
        if (infoPopup != null) AutoPanelAnimator.ClosePopup(infoPopup.gameObject);
    }

    public void OpenPanel()
    {
        AnalyticsManager.Track("leaderboard_open");
        if (infoPopup != null) infoPopup.gameObject.SetActive(false);
        AutoPanelAnimator.OpenPopup(gameObject);
        ResetPanel();
        needsReload = false;
        manager?.FetchPalaceLikesLeaderboard();
    }

    private void OnEnable()
    {
        manager = LeaderboardManager.Instance;
        needsReload = true;
        PalaceLikesClient.Changed += MarkForReload;
        if (manager != null)
            manager.OnPalaceLikesLeaderboardUpdated += MarkForRefresh;
    }

    private void OnDisable()
    {
        if (infoPopup != null) infoPopup.gameObject.SetActive(false);
        if (manager != null)
            manager.OnPalaceLikesLeaderboardUpdated -= MarkForRefresh;
        PalaceLikesClient.Changed -= MarkForReload;
        manager = null;
        needsReload = false;
        needsRefresh = false;

        if (resetScrollCoroutine != null) StopCoroutine(resetScrollCoroutine);
        resetScrollCoroutine = null;
    }

    private void MarkForReload() => needsReload = true;

    private void MarkForRefresh()
    {
        needsRefresh = true;
    }

    private void Update()
    {
        if (needsReload) { needsReload = false; manager?.FetchPalaceLikesLeaderboard(); }
        if (!needsRefresh) return;
        needsRefresh = false;
        if (manager != null)
            Render(manager.PalaceLikesRows);
    }

    private void ResetPanel()
    {
        if (scrollRect == null || scrollRect.content == null || rowPrefab == null) return;

        needsRefresh = false;
        foreach (var slot in podium)
            slot.SetVisible(false);

        LeaderboardPinnedRow.Clear(scrollRect, scrollRect.content);

        ResetScrollToTop();
    }

    private void Render(IReadOnlyList<LeaderboardRow> rows)
    {
        ResetPanel();
        if (scrollRect == null || scrollRect.content == null || rowPrefab == null) return;

        var mine = manager.MyPalaceLikesRow;
        LeaderboardRowUI myView = null;
        foreach (var row in rows)
        {
            if (row.Rank < 1) continue;
            string formattedScore = FormatLikes(row.Score);

            if (row.Rank <= podium.Length)
            {
                var slot = podium[row.Rank - 1];
                slot.SetVisible(true);
                slot.view.Setup(row, formattedScore);
            }
            else
            {
                var view = Instantiate(rowPrefab, scrollRect.content);
                view.Setup(row, formattedScore);
                if (row == mine) myView = view;
            }
        }

        LeaderboardPinnedRow.ShowPlayer(scrollRect, rowPrefab.gameObject, mine, myView, rows.Count, FormatLikes);
        ResetScrollToTop();
    }

    private static string FormatLikes(long likes)
    {
        return likes >= 1_000_000
            ? (likes / 1_000_000m).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " M"
            : likes.ToString("N0");
    }

    private void ResetScrollToTop()
    {
        scrollRect.StopMovement();
        scrollRect.verticalNormalizedPosition = 1f;
        if (resetScrollCoroutine != null) StopCoroutine(resetScrollCoroutine);
        resetScrollCoroutine = StartCoroutine(ResetScrollAfterLayout());
    }

    private IEnumerator ResetScrollAfterLayout()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        scrollRect.StopMovement();
        scrollRect.verticalNormalizedPosition = 1f;
        resetScrollCoroutine = null;
    }
}
