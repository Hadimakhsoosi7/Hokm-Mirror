using Tetra;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Opens the win screen in Play Mode without a match; run it again to replay.</summary>
public static class WinScreenTestMenu
{
    private const string MenuPath = "Tools/Hokm/Test Win Screen";
    private const string GameScenePath = "Assets/_Scenes/GameScene - Copy.unity";
    private const string PendingKey = "Hokm.WinScreenTest.Pending";
    private const float SettleSeconds = 0.5f;

    private static MatchRematch rematch;

    [MenuItem(MenuPath)]
    public static void Open()
    {
        if (EditorApplication.isPlaying)
        {
            Show();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(GameScenePath);
        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(PendingKey);
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            EditorApplication.update += ShowWhenSettled;
        };
    }

    // The UI manager hides the result panels in Start, so wait for it first.
    private static void ShowWhenSettled()
    {
        if (EditorApplication.isPlaying && Time.timeSinceLevelLoad < SettleSeconds) return;
        EditorApplication.update -= ShowWhenSettled;
        if (EditorApplication.isPlaying) Show();
    }

    private static void Show()
    {
        var ui = Object.FindFirstObjectByType<HokmUIManager>(FindObjectsInactive.Include);
        if (ui == null || ui.winPanel == null)
        {
            Debug.LogWarning("[WinScreenTest] Stop Play Mode and run the menu again; it opens the game scene itself.");
            return;
        }
        if (TetraServer.HasGameSession)
        {
            Debug.LogWarning("[WinScreenTest] A real match is running; the test is disabled.");
            return;
        }
        // Without a server the manager keeps reopening the reconnecting panel over the result.
        ui.enabled = false;
        if (ui.reconnectingPanel != null) ui.reconnectingPanel.SetActive(false);
        if (ui.losePanel != null) ui.losePanel.SetActive(false);

        if (rematch == null) rematch = MatchRematch.Create(ui, null);
        MatchResultButtons.Arrange(ui.winPanel, true, rematch);
        WinConfetti.Attach(ui.winPanel);
        ui.winPanel.SetActive(false);
        ui.winPanel.SetActive(true);
        HokmAudioManager.Instance?.PlayWin();
    }
}
