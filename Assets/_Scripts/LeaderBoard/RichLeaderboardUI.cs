using System;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using UnityEngine;

public sealed class RichLeaderboardUI : MonoBehaviour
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

    private LeaderboardManager manager;
    private volatile bool needsRefresh;
    private Coroutine resetScrollCoroutine;

    public void OpenPanel()
    {
        AutoPanelAnimator.OpenPopup(gameObject);
        ResetPanel();
        manager?.FetchRichLeaderboard();
    }

    private void OnEnable()
    {
        manager = LeaderboardManager.Instance;
        if (manager != null)
            manager.OnRichLeaderboardUpdated += MarkForRefresh;
    }

    private void OnDisable()
    {
        if (manager != null)
            manager.OnRichLeaderboardUpdated -= MarkForRefresh;
        manager = null;
        needsRefresh = false;

        if (resetScrollCoroutine != null) StopCoroutine(resetScrollCoroutine);
        resetScrollCoroutine = null;
    }

    private void MarkForRefresh()
    {
        needsRefresh = true;
    }

    private void Update()
    {
        if (!needsRefresh) return;
        needsRefresh = false;
        if (manager != null)
            Render(manager.RichRows);
    }

    private void ResetPanel()
    {
        if (scrollRect == null || scrollRect.content == null || rowPrefab == null) return;

        needsRefresh = false;
        foreach (var slot in podium)
            slot.SetVisible(false);

        foreach (Transform child in scrollRect.content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        ResetScrollToTop();
    }

    private void Render(IReadOnlyList<LeaderboardRow> rows)
    {
        if (scrollRect == null || scrollRect.content == null || rowPrefab == null) return;

        foreach (var row in rows)
        {
            if (row.Rank < 1) continue;
            string formattedScore = FormatConsumedCoins(row.Score);

            if (row.Rank <= podium.Length)
            {
                var slot = podium[row.Rank - 1];
                slot.SetVisible(true);
                slot.view.Setup(row, formattedScore);
            }
            else
            {
                Instantiate(rowPrefab, scrollRect.content).Setup(row, formattedScore);
            }
        }

        ResetScrollToTop();
    }

    private static string FormatConsumedCoins(long coins)
    {
        return coins >= 1_000_000
            ? (coins / 1_000_000m).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " M"
            : coins.ToString("N0");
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
