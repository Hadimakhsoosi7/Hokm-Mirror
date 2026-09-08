using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Text;

public class LoginManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Slider progressBar;

    [Tooltip("Panel displayed in case of an error")]
    [SerializeField] private GameObject retryPanel;

    [Header("Terms & Conditions")]
    [SerializeField] private GameObject termsPanel;
    [SerializeField] private Button acceptButton;

    [Header("Settings")]
    [SerializeField] private string menuSceneName = "Menu";
    [SerializeField] private string gameSceneName = "GameScene - Copy";
    [SerializeField] private float timeoutDuration = 5f;

    private Coroutine connectionTimeoutCoroutine;
    private bool isConnecting = false;

    private UpdateManager updateManager;

    private void Start()
    {
        updateManager = FindObjectOfType<UpdateManager>();
        TetraServer.Disconnect(true);

        if (retryPanel != null) retryPanel.SetActive(false);
        progressBar.value = 0f;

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
        TetraServer.OnConnectToServer += OnServerConnected;
        TetraServer.OnLoginToServer += OnLoginSuccess;
        TetraServer.OnDisconnect += OnTetraDisconnected;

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

        if (connectionTimeoutCoroutine != null) StopCoroutine(connectionTimeoutCoroutine);
        connectionTimeoutCoroutine = StartCoroutine(ConnectionTimeoutRoutine());
    }

    private IEnumerator ConnectionTimeoutRoutine()
    {
        float remainingTime = Mathf.Max(10f, timeoutDuration);
        while (isConnecting && remainingTime > 0f)
        {
            remainingTime -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (isConnecting)
        {
            Debug.LogError("<color=red>[LoginManager] Connection/Login timed out!</color>");
            OnConnectionFailed();
        }
    }

    private void OnServerConnected()
    {
        if (!isConnecting) return;

        Debug.Log("<color=yellow>[LoginManager] Socket Connected. Waiting for Login...</color>");
        progressBar.value = 0.3f;
    }

    private void OnLoginSuccess()
    {
        isConnecting = false;
        if (connectionTimeoutCoroutine != null)
        {
            StopCoroutine(connectionTimeoutCoroutine);
            connectionTimeoutCoroutine = null;
        }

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
            string lastActiveStr = PlayerPrefs.GetString("LastActiveTime", "");
            if (!string.IsNullOrEmpty(lastActiveStr))
            {
                System.DateTime lastActive;
                if (System.DateTime.TryParse(lastActiveStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out lastActive))
                {
                    double secondsAway = (System.DateTime.UtcNow - lastActive).TotalSeconds;

                    if (secondsAway > 60)
                    {
                        Debug.Log($"<color=red>[LoginManager] User was away for {secondsAway:F1}s! Sending Giveup packet from Login...</color>");

                        ForceGiveUpFromLogin();

                        PlayerPrefs.DeleteKey("LastActiveTime");
                        PlayerPrefs.Save();

                        TetraServer.HasGameSession = false;

                        StartCoroutine(LoadSceneAsync(menuSceneName));
                        return;
                    }
                }
            }

            PlayerPrefs.DeleteKey("LastActiveTime");
            PlayerPrefs.Save();

            Debug.Log("<color=green>[LoginManager] Active session found! Loading Game Scene...</color>");
            StartCoroutine(LoadSceneAsync(gameSceneName));
        }
        else
        {
            PlayerPrefs.DeleteKey("LastActiveTime");
            PlayerPrefs.Save();

            if (updateManager != null && updateManager.optionalUpdatePanel.activeSelf)
            {
                Debug.Log("[LoginManager] Optional update panel is open. Waiting for user choice.");
                return;
            }

            Debug.Log("<color=green>[LoginManager] No active session. Loading Menu...</color>");
            StartCoroutine(PreloadAndLoadMenu());
        }
    }

    private IEnumerator PreloadAndLoadMenu()
    {
        bool isAnnouncementPreloadDone = false;
        bool isSpecialOfferPreloadDone = false;

        AnnouncementManager.PreloadAnnouncement(this, () =>
        {
            isAnnouncementPreloadDone = true;
        });

        SpecialOfferManager.PreloadSpecialOffer(this, () =>
        {
            isSpecialOfferPreloadDone = true;
        });

        float timeout = 5f;
        while ((!isAnnouncementPreloadDone || !isSpecialOfferPreloadDone) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        StartCoroutine(LoadSceneAsync(menuSceneName));
    }

    private void ForceGiveUpFromLogin()
    {
        int idHash = PlayerPrefs.GetInt("LastSessionIdHash", 0);
        if (idHash == 0) return;

        try
        {
            JObject packet = new JObject();
            packet["Type"] = "Giveup";
            byte[] jsonBytes = Encoding.UTF8.GetBytes(packet.ToString());

            using (MemoryStream detStream = new MemoryStream())
            {
                using (BinaryWriter detWriter = new BinaryWriter(detStream))
                {
                    detWriter.Write((byte)2);
                    detWriter.Write(jsonBytes.Length);
                    detWriter.Write(jsonBytes);
                }
                byte[] detBytes = detStream.ToArray();

                using (MemoryStream rawStream = new MemoryStream())
                {
                    using (BinaryWriter rawWriter = new BinaryWriter(rawStream))
                    {
                        rawWriter.Write((byte)10);
                        rawWriter.Write(idHash);
                        rawWriter.Write(detBytes.Length);
                        rawWriter.Write(detBytes);

                        TetraServer.Send(rawStream.ToArray(), false, true);
                    }
                }
            }

            Debug.Log("<color=magenta>[LoginManager] Successfully forged and sent Giveup packet directly to Tetra server!</color>");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[LoginManager] Failed to send manual Giveup packet: {e.Message}");
        }
    }

    private void OnTetraDisconnected(Tetra.Core.DisconnectReason reason)
    {
        if (isConnecting)
        {
            Debug.LogError($"<color=red>[LoginManager] Disconnected by server. Reason: {reason}</color>");
            OnConnectionFailed();
        }
    }

    private void OnConnectionFailed()
    {
        isConnecting = false;
        if (connectionTimeoutCoroutine != null)
        {
            StopCoroutine(connectionTimeoutCoroutine);
            connectionTimeoutCoroutine = null;
        }

        Debug.Log("<color=red>[LoginManager] Connection or Login Failed! Showing Retry Panel.</color>");

        progressBar.value = 0f;
        if (retryPanel != null) retryPanel.SetActive(true);
    }

    public void OnRetryButtonClicked()
    {
        Debug.Log("<color=cyan>[LoginManager] Retrying Connection...</color>");
        StartConnectionProcess();
    }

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
