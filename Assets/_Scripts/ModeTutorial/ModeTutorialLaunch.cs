using Hokm;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Starts a mode tutorial in the real game scene. HokmGameSession sees PendingMode in Start and
/// runs an offline Tetra sandbox instead of binding a server session.
/// </summary>
public static class ModeTutorialLaunch
{
    public const string GameSceneName = "GameScene - Copy";
    public const string MenuSceneName = "Menu";
    public const string DonePrefPrefix = "ModeTutorialDone_";

    public static string PendingMode { get; private set; }
    public static bool IsPending => !string.IsNullOrEmpty(PendingMode);

    private static string savedModeName;
    private static int savedWinsNeeded;

    public static bool HasTutorial(string modeName) => TutorialScripts.Get(modeName) != null;

    public static void Start(string modeName)
    {
        if (!HasTutorial(modeName))
        {
            GameLog.LogWarning($"[ModeTutorial] No tutorial for mode '{modeName}'.");
            return;
        }

        // The session writes the tutorial mode into these prefs; the real ones come back on exit.
        if (!IsPending)
        {
            savedModeName = PlayerPrefs.GetString(HokmMatchConfig.ActiveModePrefKey, string.Empty);
            savedWinsNeeded = PlayerPrefs.GetInt(HokmMatchConfig.ActiveWinsNeededPrefKey, 0);
        }

        PendingMode = modeName;
        UMI.MobileInput.HideSceneInputs(SceneManager.GetActiveScene());
        SceneManager.LoadScene(GameSceneName);
    }

    public static void MarkDone(string modeName)
    {
        PlayerPrefs.SetInt(DonePrefPrefix + modeName, 1);
        PlayerPrefs.Save();
    }

    public static void ExitToMenu()
    {
        if (IsPending)
        {
            PlayerPrefs.SetString(HokmMatchConfig.ActiveModePrefKey, savedModeName ?? string.Empty);
            PlayerPrefs.SetInt(HokmMatchConfig.ActiveWinsNeededPrefKey, savedWinsNeeded);
            PlayerPrefs.Save();
        }

        PendingMode = null;
        SceneManager.LoadScene(MenuSceneName);
    }
}
