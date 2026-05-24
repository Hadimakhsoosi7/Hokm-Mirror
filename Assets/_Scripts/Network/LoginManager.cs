using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;

public class LoginManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Slider progressBar;

    [Tooltip("پنلی که در صورت خطا نمایش داده می‌شود")]
    [SerializeField] private GameObject retryPanel;

    [Header("Terms & Conditions")]
    [SerializeField] private GameObject termsPanel;
    [SerializeField] private Button acceptButton;

    [Header("Settings")]
    [SerializeField] private string menuSceneName = "Menu";
    [SerializeField] private float timeoutDuration = 5f;

    private Coroutine connectionTimeoutCoroutine;

    private void Start()
    {
        // قطع اتصال قبلی (برای زمانی که کاربر از وسط بازی به اینجا برمی‌گردد)
        TetraServer.Disconnect(true);

        if (retryPanel != null) retryPanel.SetActive(false);
        progressBar.value = 0f;

        // بررسی اولین اجرا
        if (PlayerPrefs.GetInt("TermsAccepted", 0) == 0)
        {
            ShowTermsPanel();
        }
        else
        {
            StartGame();
        }
    }

    private void ShowTermsPanel()
    {
        termsPanel.SetActive(true);
        progressBar.gameObject.SetActive(false);
        acceptButton.onClick.AddListener(OnAcceptTerms);
    }

    private void OnAcceptTerms()
    {
        PlayerPrefs.SetInt("TermsAccepted", 1);
        PlayerPrefs.Save();

        termsPanel.SetActive(false);
        progressBar.gameObject.SetActive(true);

        StartGame();
    }

    private void StartGame()
    {
        TetraServer.Wakeup();

        // ثبت رویدادها
        TetraServer.OnConnectToServer += OnServerConnected;
        TetraServer.OnLoginToServer += OnLoginSuccess;

        StartConnectionProcess();
    }

    private void StartConnectionProcess()
    {
        if (retryPanel != null) retryPanel.SetActive(false);
        progressBar.value = 0.1f;

        if (!TetraServer.IsConnected)
        {
            TetraServer.Connect();
        }
        else
        {
            OnServerConnected();
        }

        // شروع تایمر تایم‌اوت
        if (connectionTimeoutCoroutine != null) StopCoroutine(connectionTimeoutCoroutine);
        connectionTimeoutCoroutine = StartCoroutine(ConnectionTimeoutRoutine());
    }

    private IEnumerator ConnectionTimeoutRoutine()
    {
        yield return new WaitForSeconds(timeoutDuration);

        // اگر بعد از 10 ثانیه هنوز متصل نشده بود
        if (!TetraServer.IsConnected)
        {
            Debug.LogError("<color=red>[LoginManager] Connection Timed Out!</color>");
            OnConnectionFailed();
        }
    }

    private void OnServerConnected()
    {
        if (connectionTimeoutCoroutine != null) StopCoroutine(connectionTimeoutCoroutine);

        Debug.Log("<color=yellow>[LoginManager] Socket Connected. Waiting for Login...</color>");
        progressBar.value = 0.3f;
    }

    private void OnLoginSuccess()
    {
        Debug.Log("<color=green>[LoginManager] Login Successful! Loading Menu...</color>");
        progressBar.value = 0.7f;

        StartCoroutine(LoadMenuSceneAsync());
    }

    private void OnConnectionFailed()
    {
        if (connectionTimeoutCoroutine != null) StopCoroutine(connectionTimeoutCoroutine);

        Debug.Log("<color=red>[LoginManager] Connection or Login Failed! Showing Retry Panel.</color>");

        progressBar.value = 0f;
        if (retryPanel != null) retryPanel.SetActive(true);
    }

    public void OnRetryButtonClicked()
    {
        Debug.Log("<color=cyan>[LoginManager] Retrying Connection...</color>");
        StartConnectionProcess();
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