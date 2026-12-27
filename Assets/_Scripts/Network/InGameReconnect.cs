using System.Collections;
using Tetra;
using Tetra.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Recovers a match after the SDK has given up resuming the socket. Reconnects behind
/// the game scene, then reloads that scene once so the session replays into clean state.
/// </summary>
public class InGameReconnect : MonoBehaviour
{
    private const string GameSceneName = "GameScene - Copy";
    private const string MenuSceneName = "Menu";
    private const string LoginSceneName = "LoginScene";
    private const float GiveUpAfterSeconds = 60f;
    private const float RetryDelaySeconds = 2f;
    // Slightly longer than the SDK's own 13 second connect timeout.
    private const float AttemptTimeoutSeconds = 15f;

    private static InGameReconnect instance;

    private bool running;
    private bool attemptFailed;
    // TetraServer.IsOnline can stay true until the disconnect event reaches the main thread,
    // so only a completed login counts as being back.
    private bool loggedIn;
    private TetraServer.Match pendingMatch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var host = new GameObject(nameof(InGameReconnect));
        DontDestroyOnLoad(host);
        instance = host.AddComponent<InGameReconnect>();
    }

    private void OnEnable()
    {
        TetraServer.OnDisconnect += HandleDisconnect;
        TetraServer.OnLoginToServer += HandleLogin;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        TetraServer.OnDisconnect -= HandleDisconnect;
        TetraServer.OnLoginToServer -= HandleLogin;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleLogin() => loggedIn = true;

    private void HandleDisconnect(DisconnectReason reason)
    {
        attemptFailed = true;
        loggedIn = false;
        if (reason != DisconnectReason.FromClient) TryBegin();
    }

    /// <summary>Returns false when there is no live online match to recover.</summary>
    public static bool TryBegin()
    {
        if (instance == null) return false;
        if (instance.running) return true;
        if (AccountLoginRecoveryUI.IsSwitchingAccount || !TetraServer.HasGameSession || !InGameScene) return false;

        var session = FindObjectOfType<HokmGameSession>();
        if (session == null || session.IsSandboxMode) return false;

        instance.running = true;
        instance.loggedIn = false;
        instance.StartCoroutine(instance.Recover());
        return true;
    }

    /// <summary>
    /// Opens the game scene for a new match. When a finished match is still on screen, its teardown
    /// clears the SDK's current match, so the new one is handed over like after a reconnect.
    /// </summary>
    public static void LoadMatchScene()
    {
        if (instance != null) instance.pendingMatch = TetraServer.GetCurrentSessionMatch();
        SceneManager.LoadScene(GameSceneName);
    }

    private static bool InGameScene => SceneManager.GetActiveScene().name == GameSceneName;

    private IEnumerator Recover()
    {
        int attempts = 0;
        float startedAt = Time.realtimeSinceStartup;
        AnalyticsManager.Track("match_disconnected", new { schema_v = 2, scope = "match" });
        float giveUpAt = Time.realtimeSinceStartup + GiveUpAfterSeconds;

        while (true)
        {
            DetachSession();

            while (!loggedIn)
            {
                if (!InGameScene)
                {
                    // The player left the match while waiting.
                    running = false;
                    yield break;
                }

                if (Time.realtimeSinceStartup >= giveUpAt)
                {
                    // Last resort: the login scene owns the "no internet, retry" UI.
                    running = false;
                    AnalyticsManager.Track("reconnect_failed", new { schema_v = 2, reason = "timeout", attempts,
                        duration = AnalyticsManager.DurationBand(Time.realtimeSinceStartup - startedAt) });
                    SceneManager.LoadScene(LoginSceneName);
                    yield break;
                }

                if (Application.internetReachability != NetworkReachability.NotReachable)
                {
                    attempts++;
                    attemptFailed = false;
                    TetraServer.Connect();
                    float attemptEndsAt = Time.realtimeSinceStartup + AttemptTimeoutSeconds;
                    while (!loggedIn && !attemptFailed && InGameScene &&
                           Time.realtimeSinceStartup < attemptEndsAt)
                        yield return null;
                    if (loggedIn) break;
                }

                float retryAt = Time.realtimeSinceStartup + RetryDelaySeconds;
                while (InGameScene && Time.realtimeSinceStartup < retryAt) yield return null;
            }

            if (!InGameScene)
            {
                running = false;
                yield break;
            }

            if (!TetraServer.HasGameSession)
            {
                // The match ended while this player was offline.
                AnalyticsManager.Track("reconnect_failed", new { schema_v = 2, reason = "session_ended", attempts,
                    duration = AnalyticsManager.DurationBand(Time.realtimeSinceStartup - startedAt) });
                running = false;
                SceneManager.LoadScene(MenuSceneName);
                yield break;
            }

            // The server replays the whole session. Applying that history to the old
            // objects could accept old cards again, so give it a fresh scene.
            pendingMatch = TetraServer.GetCurrentSessionMatch();
            SceneManager.LoadScene(GameSceneName);
            while (pendingMatch != null) yield return null;
            yield return null;

            // GameSessionBase only binds in Start(), so a drop during the load needs another pass.
            if (!InGameScene) { running = false; yield break; }
            if (loggedIn) break;
        }

        AnalyticsManager.Track("match_reconnected", new { schema_v = 2, scope = "match" });
        running = false;
    }

    private static void DetachSession()
    {
        // From here on the SDK buffers session packets instead of feeding the old session.
        TetraServer.UnBuindSession(null);

        var session = FindObjectOfType<HokmGameSession>();
        if (session == null) return;
        // Its card retry and give-up timers must not act on the stale state.
        session.StopAllCoroutines();
        session.enabled = false;
        CardInteraction.CanAllCardsInteract = false;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingMatch == null) return;
        TetraServer.Match source = pendingMatch;
        pendingMatch = null;
        if (scene.name != GameSceneName) return;

        // Destroying the old session replaces the SDK's current match with an empty one.
        // Hand the buffered replay over before the new session binds in Start().
        TetraServer.Match target = TetraServer.GetCurrentSessionMatch();
        if (ReferenceEquals(source, target)) return;
        target.Id = source.Id;
        target.IdHash = source.IdHash;
        target.Config = source.Config;
        target.PacketBuffer.InsertRange(0, source.PacketBuffer);
    }
}
