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

    private float lastRealTime;
    private float lastResumeTriggerTime;
    private HokmGameSession gameSession;

    private void Start()
    {
        gameSession = FindObjectOfType<HokmGameSession>();
        lastRealTime = Time.realtimeSinceStartup;

        StartCoroutine(HeartbeatRoutine());
    }

    private IEnumerator HeartbeatRoutine()
    {
        while (true)
        {
            PlayerPrefs.SetString("LastActiveTime", System.DateTime.UtcNow.ToString("o"));

            if (gameSession != null)
            {
                PlayerPrefs.SetInt("LastSessionIdHash", gameSession.IdHash);
            }

            PlayerPrefs.Save();
            yield return new WaitForSeconds(2f);
        }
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
                Debug.Log($"<color=red>[Lifecycle] User was AFK for {timeDelta:F1}s (> {timeout}s). Routing to Login.</color>");

                if (gameSession != null)
                {
                    gameSession.Giveup();
                }

                TetraServer.Disconnect(true);
                SceneManager.LoadScene(loginSceneName);
                return;
            }

            Debug.Log($"<color=cyan>[Lifecycle] Detected Resume via Time Trick! Time jumped by {timeDelta:F2} seconds.</color>");
            HandleResume();
        }

        lastRealTime = currentRealTime;
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            if (gameSession != null) gameSession.SendSuspendState(true);
        }
        else
        {
            HandleResume();
        }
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

        if (!TetraServer.IsConnected)
        {
            SceneManager.LoadScene(loginSceneName);
        }
        else
        {
            if (gameSession != null)
            {
                gameSession.SendSuspendState(false);
            }
        }
    }

    private void OnApplicationQuit()
    {
        PlayerPrefs.SetString("LastActiveTime", System.DateTime.UtcNow.ToString("o"));
        if (gameSession != null)
        {
            PlayerPrefs.SetInt("LastSessionIdHash", gameSession.IdHash);
        }
        PlayerPrefs.Save();
    }
}