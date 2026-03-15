using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;

public class LoginManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Slider progressBar;

    [Header("Settings")]
    [SerializeField] private string menuSceneName = "MenuScene 1";

    private void Start()
    {
        progressBar.value = 0f;

        TetraServer.Wakeup();

        TetraServer.OnConnectToServer += OnServerConnected;
        TetraServer.OnLoginToServer += OnLoginSuccess;

        if (!TetraServer.IsConnected)
        {
            TetraServer.Connect();
        }
    }

    private void OnServerConnected()
    {
        Debug.Log("<color=yellow>Socket Connected. Waiting for Login...</color>");
        progressBar.value = 0.3f;
    }

    private void OnLoginSuccess()
    {
        Debug.Log("<color=green>Login Successful! Loading Menu...</color>");
        progressBar.value = 0.7f;

        StartCoroutine(LoadMenuSceneAsync());
    }

    private IEnumerator LoadMenuSceneAsync()
    {
        AsyncOperation operation = SceneManager.LoadSceneAsync(menuSceneName);

        while (!operation.isDone)
        {
            float loadProgress = Mathf.Clamp01(operation.progress / 0.9f);

            progressBar.value = 0.7f + (loadProgress * 0.3f);

            yield return null;
        }
    }

    private void OnDestroy()
    {
        TetraServer.OnConnectToServer -= OnServerConnected;
        TetraServer.OnLoginToServer -= OnLoginSuccess;
    }
}
