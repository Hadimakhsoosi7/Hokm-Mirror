using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Tetra;

public class HokmGameplayLifecycleHandler : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string loginSceneName = "LoginScene";

    private void OnApplicationPause(bool pauseStatus)
    {
        HokmGameSession gameSession = FindObjectOfType<HokmGameSession>();

        if (pauseStatus)
        {
            Debug.Log("<color=yellow>[Lifecycle] Game moved to BACKGROUND. Freezing local state...</color>");

            if (gameSession != null)
            {
                gameSession.SendSuspendState(true);
            }
        }
        else
        {
            Debug.Log("<color=yellow>[Lifecycle] Game moved to FOREGROUND. Checking network status...</color>");
            StartCoroutine(CheckNetworkOnResumeRoutine(gameSession));
        }
    }

    private IEnumerator CheckNetworkOnResumeRoutine(HokmGameSession gameSession)
    {
        yield return null; 

        if (!TetraServer.IsConnected)
        {
            Debug.Log("<color=red>[Lifecycle] Connection lost during pause. Redirecting to Login...</color>");
            SceneManager.LoadScene(loginSceneName);
        }
        else
        {
            Debug.Log("<color=green>[Lifecycle] Connection alive! Continuing game seamlessly.</color>");

            if (gameSession != null)
            {
                gameSession.SendSuspendState(false);
            }
        }
    }
}