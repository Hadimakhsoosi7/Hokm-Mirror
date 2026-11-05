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

    // Called by the free competition button in the main menu.
    public void OpenFromMenu()
    {
        if (ProgressManager.CurrentLevel < requiredLevel)
        {
            if (lockedNotice != null) lockedNotice.CheckFeatureAccess(requiredLevel);
            return;
        }

        Open();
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
