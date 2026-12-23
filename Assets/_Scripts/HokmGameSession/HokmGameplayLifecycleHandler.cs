using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class HokmGameplayLifecycleHandler : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string loginSceneName = "LoginScene";

    [Header("Lifecycle Settings")]
    [SerializeField] private float pauseThreshold = 1.5f;
    [SerializeField, Min(10f)] private float heartbeatSaveInterval = 30f;

    private float lastRealTime;
    private float lastResumeTriggerTime;
    private float lastHeartbeatSaveTime;
    private HokmGameSession gameSession;

    private void Start()
    {
        gameSession = FindObjectOfType<HokmGameSession>();
        lastRealTime = Time.realtimeSinceStartup;
        lastHeartbeatSaveTime = lastRealTime;

        StartCoroutine(HeartbeatRoutine());
    }

    private IEnumerator HeartbeatRoutine()
    {
        while (true)
        {
            bool shouldFlush =
                Time.realtimeSinceStartup - lastHeartbeatSaveTime >= heartbeatSaveInterval;
            WriteHeartbeat(shouldFlush);
            yield return new WaitForSeconds(2f);
        }
    }

    private void WriteHeartbeat(bool flushToDisk)
    {
        PlayerPrefs.SetString(PrefsKeys.LastActiveTime, System.DateTime.UtcNow.ToString("o"));

        if (gameSession != null)
        {
            PlayerPrefs.SetInt(PrefsKeys.LastSessionIdHash, gameSession.IdHash);
        }

        if (!flushToDisk) return;

        PlayerPrefs.Save();
        lastHeartbeatSaveTime = Time.realtimeSinceStartup;
    }

    private void Update()
    {
        float currentRealTime = Time.realtimeSinceStartup;
        float timeDelta = currentRealTime - lastRealTime;

        if (timeDelta > pauseThreshold)
        {
            bool kickEnabled = gameSession != null ? gameSession.enableAfkKick : true;
            float timeout = gameSession != null ? gameSession.afkKickTimeout : 60f;

            if (kickEnabled && timeDelta > timeout)
            {
                GameLog.Log($"<color=red>[Lifecycle] User was AFK for {timeDelta:F1}s (> {timeout}s). Routing to Login.</color>");

                if (gameSession != null)
                {
                    gameSession.Giveup();
                }

                TetraServer.Disconnect(true);
                SceneManager.LoadScene(loginSceneName);
                return;
            }

            GameLog.Log($"<color=cyan>[Lifecycle] Detected Resume via Time Trick! Time jumped by {timeDelta:F2} seconds.</color>");
            HandleResume();
        }

        lastRealTime = currentRealTime;
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            WriteHeartbeat(true);
            return;
        }

        // Application pause is a transport/lifecycle signal, not proof that the
        // player missed a turn. Sending suspend here bypassed the configured
        // consecutive-turn threshold and opened the AFK overlay on the first
        // brief background/pause event. Only the gameplay timer is allowed to
        // mark a player as suspended after the configured number of misses.
        HandleResume();
    }

    private void HandleResume()
    {
        if (Time.realtimeSinceStartup - lastResumeTriggerTime < 1.0f)
            return;

        lastResumeTriggerTime = Time.realtimeSinceStartup;

        StopAllCoroutines();
        StartCoroutine(CheckNetworkOnResumeRoutine());
        StartCoroutine(HeartbeatRoutine());
    }

    private IEnumerator CheckNetworkOnResumeRoutine()
    {
        yield return null;

        // Recover behind the game scene; only fall back to login when there is no live match.
        if (!TetraServer.IsConnected && !InGameReconnect.TryBegin())
        {
            SceneManager.LoadScene(loginSceneName);
        }
        // Do not send an automatic resume packet here. A real AFK suspension
        // must remain active until the player explicitly presses Return, while
        // a short app pause must neither suspend nor reset the miss counter.
    }

    private void OnApplicationQuit()
    {
        WriteHeartbeat(true);
    }
}
