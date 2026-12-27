using Tetra;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Free competition tables sheet: slides up from the bottom over a dimmed background.
/// The layout lives in the FreeCompetitionPanel prefab.
/// </summary>
public class FreeCompetitionPanel : MonoBehaviour
{
    [Header("Access")]
    public int requiredLevel = 2;
    public ComingSoonController lockedNotice;

    [Header("References")]
    public RectTransform sheet;
    public CanvasGroup dimBackground;
    public Button[] closeButtons;
    public ModeTutorialPanel tutorialPanel;

    [Header("Animation")]
    public float openDuration = 0.35f;
    public float closeDuration = 0.25f;

    private Vector2 sheetRestPosition;
    private bool isInitialized;
    private bool isClosing;
    private bool isWaitingForConfig;

    // Called by the free competition button in the main menu.
    // Access rules come from the server entity Manager > FreeCompetition (see FreeCompetitionConfig).
    public void OpenFromMenu()
    {
        if (isWaitingForConfig) return;

        FreeCompetitionConfig cached = FreeCompetitionConfig.Cached;
        if (cached != null)
        {
            HandleAccess(cached);
            FreeCompetitionConfig.Fetch(null); // refresh for the next click
            return;
        }

        isWaitingForConfig = true;
        FreeCompetitionConfig.Fetch(config =>
        {
            isWaitingForConfig = false;
            HandleAccess(config);
        });
    }

    private void HandleAccess(FreeCompetitionConfig config)
    {
        int level = config != null && config.requiredLevel > 0 ? config.requiredLevel : requiredLevel;

        if (config != null && !config.isActive && !config.IsAllowedUser(TetraServer.UniqueId))
        {
            AnalyticsManager.Track("table_interaction", new { schema_v = 2, scope = "free_competition", action = "blocked", reason = "disabled", required_level = level });
            ShowNotice(config.disabledTitle, config.disabledMessage, level, () => lockedNotice.ShowComingSoon());
            return;
        }

        if (ProgressManager.CurrentLevel < level)
        {
            AnalyticsManager.Track("table_interaction", new { schema_v = 2, scope = "free_competition", action = "blocked", reason = "level", required_level = level });
            ShowNotice(config?.lockedTitle, config?.lockedMessage, level, () => lockedNotice.CheckFeatureAccess(level));
            return;
        }

        AnalyticsManager.Track("table_interaction", new { schema_v = 2, scope = "free_competition", action = "select" });
        Open();
    }

    // Uses server texts when given ({level} is replaced), otherwise the default notice.
    private void ShowNotice(string title, string message, int level, System.Action fallback)
    {
        if (lockedNotice == null) return;

        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(message))
        {
            fallback();
            return;
        }

        lockedNotice.ShowMessage(
            (title ?? string.Empty).Replace("{level}", level.ToString()),
            (message ?? string.Empty).Replace("{level}", level.ToString()));
    }

    public void Open()
    {
        gameObject.SetActive(true);
        Initialize();
        CancelTweens();
        isClosing = false;

        sheet.anchoredPosition = sheetRestPosition + Vector2.down * sheet.rect.height;
        dimBackground.alpha = 0f;

        LeanTween.move(sheet, sheetRestPosition, openDuration).setEaseOutCubic();
        LeanTween.alphaCanvas(dimBackground, 1f, openDuration).setEaseOutCubic();
        PlaySound("PanelOpen");
    }

    public void Close()
    {
        if (isClosing || !gameObject.activeInHierarchy) return;

        Initialize();
        CancelTweens();
        isClosing = true;

        Vector2 hiddenPosition = sheetRestPosition + Vector2.down * sheet.rect.height;
        LeanTween.alphaCanvas(dimBackground, 0f, closeDuration).setEaseInCubic();
        LeanTween.move(sheet, hiddenPosition, closeDuration).setEaseInCubic()
            .setOnComplete(() => gameObject.SetActive(false));
        PlaySound("PanelClose");
    }

    private void Initialize()
    {
        if (isInitialized) return;
        isInitialized = true;

        sheetRestPosition = sheet.anchoredPosition;

        foreach (Button button in closeButtons)
        {
            if (button != null) button.onClick.AddListener(Close);
        }
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (tutorialPanel != null && tutorialPanel.IsOpen) tutorialPanel.Close();
        else Close();
    }

    private void OnDisable()
    {
        CancelTweens();
        isClosing = false;
    }

    private void CancelTweens()
    {
        LeanTween.cancel(sheet.gameObject);
        LeanTween.cancel(dimBackground.gameObject);
    }

    private static void PlaySound(string soundName)
    {
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlaySound(soundName);
    }
}
