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
    [SerializeField] private string gameSceneName = "GameScene - Copy"; // 👈 صحنه بازی رو اینجا تعریف کردیم
    [SerializeField] private float timeoutDuration = 5f;

    private Coroutine connectionTimeoutCoroutine;
    private bool isConnecting = false; // برای جلوگیری از اجرای چندباره خطا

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
        TetraServer.OnDisconnect += OnTetraDisconnected; // 👈 ثبت ایونت قطعی برای فِیل شدن سریع‌تر

        StartConnectionProcess();
    }

    private void StartConnectionProcess()
    {
        isConnecting = true;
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

        // اگر بعد از ۵ ثانیه هنوز متصل نشده بود
        if (!TetraServer.IsConnected && isConnecting)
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
        isConnecting = false;
        Debug.Log("<color=green>[LoginManager] Login Successful!</color>");
        progressBar.value = 0.7f;

        try
        {
            ShopManager.RecoverPendingPurchases();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[LoginManager] Error recovering purchases: {e.Message}");
        }

        if (TetraServer.HasGameSession)
        {
            Debug.Log("<color=green>[LoginManager] Active session found! Loading Game Scene...</color>");
            StartCoroutine(LoadSceneAsync(gameSceneName));
        }
        else
        {
            Debug.Log("<color=green>[LoginManager] No active session. Loading Menu...</color>");
            StartCoroutine(LoadSceneAsync(menuSceneName));
        }
    }

    private void OnTetraDisconnected(Tetra.Core.DisconnectReason reason)
    {
        // اگر وسط پروسه لاگین سرور ارتباط رو قطع کرد، فوراً پنل خطا رو نشون بده
        if (isConnecting)
        {
            Debug.LogError($"<color=red>[LoginManager] Disconnected by server. Reason: {reason}</color>");
            OnConnectionFailed();
        }
    }

    private void OnConnectionFailed()
    {
        isConnecting = false;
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

    // 👈 این متد رو داینامیک کردم تا نام صحنه رو به عنوان ورودی بگیره
    private IEnumerator LoadSceneAsync(string targetScene)
    {
        AsyncOperation operation = SceneManager.LoadSceneAsync(targetScene);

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
        TetraServer.OnDisconnect -= OnTetraDisconnected;
    }
}