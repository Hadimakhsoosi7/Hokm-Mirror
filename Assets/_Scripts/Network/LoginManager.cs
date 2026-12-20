using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Text;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using RTLTMPro;

public class LoginManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Slider progressBar;
    [SerializeField] private RTLTextMeshPro uniqueIdText;

    [Tooltip("Panel displayed in case of an error")]
    [SerializeField] private GameObject retryPanel;

    [Header("Restricted Account")]
    [SerializeField] private GameObject bannedPanel;
    [SerializeField] private RTLTextMeshPro banMessageText;
    [SerializeField] private RTLTextMeshPro banTimeText;

    [Header("Terms & Conditions")]
    [SerializeField] private GameObject termsPanel;
    [SerializeField] private Button acceptButton;

    [Header("Settings")]
    [SerializeField] private string menuSceneName = "Menu";
    [SerializeField] private string gameSceneName = "GameScene - Copy";
    [SerializeField] private float timeoutDuration = 5f;

    private Coroutine connectionTimeoutCoroutine;
    private bool isConnecting = false;
    private bool isBanned;
    private DateTimeOffset? banEndsAt;
    private string banDurationLabel;
    private float nextBanTimeRefresh;
    private Tetra.Core.GameConnection loginResponseConnection;

    private UpdateManager updateManager;

    private void Start()
    {
        updateManager = FindObjectOfType<UpdateManager>();
        TetraServer.Disconnect(true);
        RefreshUniqueIdText();

        if (retryPanel != null) retryPanel.SetActive(false);
        if (bannedPanel != null) bannedPanel.SetActive(false);
        progressBar.value = 0f;

        if (PlayerPrefs.GetInt(PrefsKeys.TermsAccepted, 0) == 0)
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
        PlayerPrefs.SetInt(PrefsKeys.TermsAccepted, 1);
        PlayerPrefs.Save();
        AnalyticsManager.InitializeAppMetrica(isUpdate: false);

        termsPanel.SetActive(false);
        progressBar.gameObject.SetActive(true);

        StartGame();
    }

    private void StartGame()
    {
        TetraServer.Wakeup();
        TetraServer.OnConnectToServer += OnServerConnected;
        TetraServer.OnLoginToServer += OnLoginSuccess;
        TetraServer.OnLimitedAccount += OnLimitedAccount;
        TetraServer.OnDisconnect += OnTetraDisconnected;

        StartConnectionProcess();
    }

    private void StartConnectionProcess()
    {
        isBanned = false;
        banEndsAt = null;
        banDurationLabel = null;
        isConnecting = true;
        AnalyticsManager.Track("login_attempt");
        if (retryPanel != null) retryPanel.SetActive(false);
        if (bannedPanel != null) bannedPanel.SetActive(false);
        progressBar.value = 0.1f;

        if (!TetraServer.IsConnected)
        {
            TetraServer.Connect();
        }
        else
        {
            OnServerConnected();
        }

        BindLoginResponseListener();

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

        GameLog.Log("<color=yellow>[LoginManager] Socket Connected. Waiting for Login...</color>");
        progressBar.value = 0.3f;
    }

    private void OnLoginSuccess()
    {
        isConnecting = false;
        RefreshUniqueIdText();
        if (connectionTimeoutCoroutine != null)
        {
            StopCoroutine(connectionTimeoutCoroutine);
            connectionTimeoutCoroutine = null;
        }

        GameLog.Log("<color=green>[LoginManager] Login Successful!</color>");
        AnalyticsManager.ReportSuccessfulLogin();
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
            string lastActiveStr = PlayerPrefs.GetString(PrefsKeys.LastActiveTime, "");
            if (!string.IsNullOrEmpty(lastActiveStr))
            {
                System.DateTime lastActive;
                if (System.DateTime.TryParse(lastActiveStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out lastActive))
                {
                    double secondsAway = (System.DateTime.UtcNow - lastActive).TotalSeconds;

                    if (secondsAway > 60)
                    {
                        GameLog.Log($"<color=red>[LoginManager] User was away for {secondsAway:F1}s! Sending Giveup packet from Login...</color>");

                        ForceGiveUpFromLogin();

                        PlayerPrefs.DeleteKey(PrefsKeys.LastActiveTime);
                        PlayerPrefs.Save();

                        TetraServer.HasGameSession = false;

                        StartCoroutine(LoadSceneAsync(menuSceneName));
                        return;
                    }
                }
            }

            PlayerPrefs.DeleteKey(PrefsKeys.LastActiveTime);
            PlayerPrefs.Save();

            GameLog.Log("<color=green>[LoginManager] Active session found! Loading Game Scene...</color>");
            StartCoroutine(LoadSceneAsync(gameSceneName));
        }
        else
        {
            PlayerPrefs.DeleteKey(PrefsKeys.LastActiveTime);
            PlayerPrefs.Save();

            if (updateManager != null && updateManager.optionalUpdatePanel.activeSelf)
            {
                GameLog.Log("[LoginManager] Optional update panel is open. Waiting for user choice.");
                return;
            }

            GameLog.Log("<color=green>[LoginManager] No active session. Loading Menu...</color>");
            StartCoroutine(PreloadAndLoadMenu());
        }
    }

    private void OnLimitedAccount()
    {
        AnalyticsManager.Track("login_restricted");
        isConnecting = false;
        RefreshUniqueIdText();
        isBanned = true;
        if (connectionTimeoutCoroutine != null)
        {
            StopCoroutine(connectionTimeoutCoroutine);
            connectionTimeoutCoroutine = null;
        }

        if (banMessageText != null)
            banMessageText.text = "حساب شما محدود شده است";
        if (retryPanel != null) retryPanel.SetActive(false);
        if (bannedPanel != null) bannedPanel.SetActive(true);
        progressBar.value = 0f;
        RefreshBanTime();
    }

    private void BindLoginResponseListener()
    {
        Tetra.Core.GameConnection connection = null;
        foreach (TetraServer server in Resources.FindObjectsOfTypeAll<TetraServer>())
        {
            if (server.gameObject.name == "TETRA")
            {
                connection = server.gameConnection;
                break;
            }
        }

        if (loginResponseConnection == connection) return;
        if (loginResponseConnection != null)
            loginResponseConnection.OnRecievedString -= OnLoginResponseReceived;

        loginResponseConnection = connection;
        if (loginResponseConnection != null)
            loginResponseConnection.OnRecievedString += OnLoginResponseReceived;
    }

    private void OnLoginResponseReceived(string message)
    {
        if (!isBanned) return;

        try
        {
            JObject packet = JObject.Parse(message);
            if (!string.Equals((string)packet["type"], "Response", StringComparison.OrdinalIgnoreCase)) return;

            JObject result = packet["data"]?["result"] as JObject;
            if (!string.Equals((string)result?["Status"], "LimitedAccount", StringComparison.OrdinalIgnoreCase)) return;

            banEndsAt = FindBanEnd(result);
            JObject details = GetLimitedAccountDetails(result);
            string reason = (string)details.GetValue("reason", StringComparison.OrdinalIgnoreCase);
            string duration = (string)details.GetValue("time", StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(duration))
                duration = (string)result.GetValue("time", StringComparison.OrdinalIgnoreCase);
            banDurationLabel = FormatBanDuration(duration);
            if (banMessageText != null)
                banMessageText.text = FormatBanMessage(reason);
            JObject safeResult = (JObject)result.DeepClone();
            RedactSensitiveFields(safeResult);
            GameLog.Log($"[LoginManager] LimitedAccount response: {safeResult}");
            RefreshBanTime();
        }
        catch (Newtonsoft.Json.JsonException)
        {
            // Other server messages may not be JSON responses.
        }
    }

    private static JObject GetLimitedAccountDetails(JObject result)
    {
        JToken reason = result.GetValue("Reason", StringComparison.OrdinalIgnoreCase);
        if (reason is JObject reasonObject) return reasonObject;

        string raw = reason?.ToString();
        if (!string.IsNullOrWhiteSpace(raw) && raw.TrimStart().StartsWith("{"))
        {
            try { return JObject.Parse(raw); }
            catch (Newtonsoft.Json.JsonException e) { GameLog.LogWarning("[Login] limited-account reason is not valid JSON: " + e.Message); }
        }

        return result;
    }

    private static string FormatBanMessage(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "حساب شما محدود شده است";

        string explanation = string.Equals(reason, "SwearWord", StringComparison.OrdinalIgnoreCase)
            ? "استفاده از الفاظ نامناسب"
            : reason;
        return $"حساب شما به‌دلیل {explanation} محدود شده است";
    }

    private static string FormatBanDuration(string duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return null;

        Match match = Regex.Match(duration, @"^\s*(\d+)\s*([MHDW])\s*$", RegexOptions.IgnoreCase);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out int amount) || amount <= 0)
            return null;

        string unit;
        switch (char.ToUpperInvariant(match.Groups[2].Value[0]))
        {
            case 'M': unit = "دقیقه"; break;
            case 'H': unit = "ساعت"; break;
            case 'D': unit = "روز"; break;
            case 'W': unit = "هفته"; break;
            default: return null;
        }

        return $"مدت محدودیت: {ToPersianDigits(amount.ToString(CultureInfo.InvariantCulture))} {unit}";
    }

    private static string ToPersianDigits(string value)
    {
        char[] digits = value.ToCharArray();
        for (int i = 0; i < digits.Length; i++)
            if (digits[i] >= '0' && digits[i] <= '9')
                digits[i] = (char)('۰' + digits[i] - '0');
        return new string(digits);
    }

    private static void RedactSensitiveFields(JToken token)
    {
        if (token is JObject obj)
        {
            foreach (JProperty property in obj.Properties())
            {
                string name = property.Name.ToLowerInvariant();
                if (name.Contains("token") || name.Contains("password") || name.Contains("secret") ||
                    name.Contains("key") || name.Contains("auth") || name.Contains("email") ||
                    name.Contains("phone") || name.Contains("device") || name == "id" ||
                    name.EndsWith("id") || name.Contains("guid"))
                    property.Value = "[REDACTED]";
                else
                    RedactSensitiveFields(property.Value);
            }
        }
        else if (token is JArray array)
        {
            foreach (JToken item in array)
                RedactSensitiveFields(item);
        }
    }

    private static DateTimeOffset? FindBanEnd(JObject response)
    {
        if (response == null) return null;

        string[] dateKeys = { "BanUntilUtc", "BanUntil", "BanEndDateTime", "BanEndTime", "BanExpireDateTime", "LimitEndDateTime", "LimitUntil", "LimitedUntil", "LimitedEndDateTime", "EndDateTime", "ExpireAt", "ExpiresAt", "ExpirationDate" };
        string[] remainingSecondsKeys = { "BanRemainingSeconds", "LimitRemainingSeconds", "RemainingSeconds" };
        string[] containers = { "Ban", "BanInfo", "Limit", "LimitedAccount" };

        foreach (string key in dateKeys)
        {
            DateTimeOffset? value = ParseBanEnd(response.GetValue(key, StringComparison.OrdinalIgnoreCase));
            if (value.HasValue) return value;
        }
        foreach (string key in remainingSecondsKeys)
        {
            DateTimeOffset? value = ParseRemainingSeconds(response.GetValue(key, StringComparison.OrdinalIgnoreCase));
            if (value.HasValue) return value;
        }

        foreach (string key in containers)
        {
            JObject nested = response.GetValue(key, StringComparison.OrdinalIgnoreCase) as JObject;
            if (nested == null) continue;
            foreach (string dateKey in dateKeys)
            {
                DateTimeOffset? value = ParseBanEnd(nested.GetValue(dateKey, StringComparison.OrdinalIgnoreCase));
                if (value.HasValue) return value;
            }
            foreach (string remainingKey in remainingSecondsKeys)
            {
                DateTimeOffset? value = ParseRemainingSeconds(nested.GetValue(remainingKey, StringComparison.OrdinalIgnoreCase));
                if (value.HasValue) return value;
            }
        }

        return null;
    }

    private static DateTimeOffset? ParseBanEnd(JToken token)
    {
        if (token == null || token.Type == JTokenType.Null) return null;

        string raw = token.ToString();
        if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long timestamp))
        {
            try
            {
                return Math.Abs(timestamp) >= 100000000000L
                    ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
                    : DateTimeOffset.FromUnixTimeSeconds(timestamp);
            }
            catch (ArgumentOutOfRangeException) { return null; }
        }

        return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset date)
            ? date : (DateTimeOffset?)null;
    }

    private static DateTimeOffset? ParseRemainingSeconds(JToken token)
    {
        if (token == null || !double.TryParse(token.ToString(), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double seconds) || seconds < 0 || seconds > 315360000)
            return null;

        return DateTimeOffset.UtcNow.AddSeconds(seconds);
    }

    private void Update()
    {
        if (!isBanned || !banEndsAt.HasValue || Time.unscaledTime < nextBanTimeRefresh) return;
        RefreshBanTime();
    }

    private void RefreshBanTime()
    {
        nextBanTimeRefresh = Time.unscaledTime + 1f;
        if (banTimeText == null) return;

        if (!banEndsAt.HasValue)
        {
            banTimeText.text = banDurationLabel ?? string.Empty;
            return;
        }

        TimeSpan remaining = banEndsAt.Value - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            banTimeText.text = "زمان محرومیت پایان یافته است";
            return;
        }

        int days = (int)remaining.TotalDays;
        banTimeText.text = days > 0
            ? $"{days} روز {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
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
        int idHash = PlayerPrefs.GetInt(PrefsKeys.LastSessionIdHash, 0);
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

            GameLog.Log("<color=magenta>[LoginManager] Successfully forged and sent Giveup packet directly to Tetra server!</color>");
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

    private void RefreshUniqueIdText()
    {
        if (uniqueIdText == null) return;

        string uniqueId = TetraServer.UniqueId;
        uniqueIdText.text = string.IsNullOrEmpty(uniqueId) ? string.Empty : "#" + uniqueId;
    }

    private void OnConnectionFailed()
    {
        if (isBanned) return;
        isConnecting = false;
        if (connectionTimeoutCoroutine != null)
        {
            StopCoroutine(connectionTimeoutCoroutine);
            connectionTimeoutCoroutine = null;
        }

        GameLog.Log("<color=red>[LoginManager] Connection or Login Failed! Showing Retry Panel.</color>");
        AnalyticsManager.Track("login_failed");

        progressBar.value = 0f;
        if (retryPanel != null) retryPanel.SetActive(true);
    }

    public void OnRetryButtonClicked()
    {
        if (isBanned) return;
        GameLog.Log("<color=cyan>[LoginManager] Retrying Connection...</color>");
        AnalyticsManager.Track("login_retry");
        StartConnectionProcess();
    }

    private IEnumerator LoadSceneAsync(string targetScene)
    {
        PlayerEngagementAnalytics.Loading(targetScene);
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
        if (loginResponseConnection != null)
            loginResponseConnection.OnRecievedString -= OnLoginResponseReceived;
        TetraServer.OnConnectToServer -= OnServerConnected;
        TetraServer.OnLoginToServer -= OnLoginSuccess;
        TetraServer.OnLimitedAccount -= OnLimitedAccount;
        TetraServer.OnDisconnect -= OnTetraDisconnected;
    }
}
