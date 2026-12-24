using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;
using UnityEngine.Networking;
using TMPro; // اضافه شده برای لاگ روی صفحه

public class PhoneRecoveryBridge : MonoBehaviour
{
    private enum State
    {
        None,
        SMSRecovery,
        AccessToken,
        RecoveryAccounts
    }
    public static Action<bool, string> OnChangeBindStatus;

    [Header("UI Logger")]
    public TextMeshProUGUI debugLogText; // متن لاگ‌ها روی صفحه

    [SerializeField] private bool _isLoginRecovery = false;
    private string _baseURL = "https://sv1.hokmbaz.ir/v1/hokmland/web-hook/";
    private bool _phoneBool = false;
    private string _clientToken;
    private string _accessToken;
    private bool _inProgress;
    private State _progessState = State.None;
    private Action _onStartTask;
    private Action _onEndTask;
    private Action _onFetching;

    public static bool IsRecoveryActive { get; private set; } // پرچم برای ConnectionMonitor

    private static Entity pageEntity
    {
        get { return TetraServer.EntityManager.GetEntity(ServerEntities.Global, ServerEntities.GameSetup); }
    }

    public static bool HaveVerifyPhoneNumber
    {
        get
        {
            if (string.IsNullOrEmpty(pageEntity["VerifyPhoneNumber"].AsString)) return false;
            return true;
        }
    }

    public static string PhoneNumber
    {
        get { return pageEntity["VerifyPhoneNumber"].AsString; }
    }

    // متد کمکی برای چاپ لاگ هم در کنسول و هم روی صفحه گوشی
    private void AppLog(string message, string color = "white")
    {
        GameLog.Log(message);
        if (debugLogText != null)
        {
            debugLogText.text += $"<color={color}>{message}</color>\n";
            // جلوگیری از پر شدن بیش از حد متن
            if (debugLogText.text.Length > 1500)
                debugLogText.text = debugLogText.text.Substring(debugLogText.text.Length - 1500);
        }
    }

    public void Init(Action onStartTask, Action onEndTask, Action onFetching)
    {
        _onStartTask = onStartTask;
        _onEndTask = onEndTask;
        _onFetching = onFetching;
    }

    public void RecoveryAccount()
    {
        if (debugLogText != null) debugLogText.text = ""; // پاک کردن لاگ‌های قبلی
        AppLog("Starting Recovery/Bind Process...", "yellow");
        GetSMSCode();
    }

    public void GetSMSCode()
    {
        IsRecoveryActive = true;
        _progessState = State.SMSRecovery;
        string tempURL = _baseURL + "generate-recovery-sms-text";
        tempURL = AddQueryParam(tempURL, "device_id", SystemInfo.deviceUniqueIdentifier);

        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            if (result == null)
            {
                AppLog("Failed to get SMS code from server.", "red");
                return;
            }

            AppLog("GET SMS Code :::::::::::::::::::::", "#00FF00");
            _onStartTask?.Invoke();
            _clientToken = result["client_token"].ToString();
            OpenMessageAppWithText(result["sms_text"].ToString(), result["destination"].ToString());
            OnGetSMSCode();
        }, TetraServer.LoginToken));
    }

    private void OnGetSMSCode()
    {
        _onFetching?.Invoke();
        AppLog("On Get SMS -> Start Fetching Access Token");
        StartCoroutine(FetchAccessToken());
    }

    private void OnGetAccessToken()
    {
        StopAllCoroutines();
        AppLog("Access Token Received! Fetching Accounts...", "#00FF00");
        FindAccountList();
    }

    public void GetAccessToken()
    {
        if (!_inProgress)
        {
            _inProgress = true;
            string tempURL = _baseURL + "recovery-get-access-token";
            tempURL = AddQueryParam(tempURL, "client_token", _clientToken);

            StartCoroutine(MakePostRequest(tempURL, (result) =>
            {
                if (result != null)
                {
                    // 🟢 این لاگ اضافه شد تا ببینیم سرور دقیقاً چه کلمه‌ای برمی‌گرداند (verify, pending و ...)
                    string serverState = result["state"] != null ? result["state"].ToString() : "null";
                    AppLog($"Server State is: {serverState}");

                    if (serverState.Equals("verify"))
                    {
                        _accessToken = result["access_token"].ToString();
                        _progessState = State.AccessToken;
                        OnGetAccessToken();
                    }
                }
                else
                {
                    AppLog("GetAccessToken: result was null", "yellow");
                }

                _inProgress = false;
            }));
        }
    }

    public void CancelProcess()
    {
        IsRecoveryActive = false;
        _inProgress = false;
        _progessState = State.None;
        StopAllCoroutines();
        AppLog("Process Cancelled by User.", "yellow");
    }

    public void FindAccountList()
    {
        string tempURL = _baseURL + "recovery-list-accounts";
        tempURL = AddQueryParam(tempURL, "access_token", _accessToken);

        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            if (result == null)
            {
                AppLog("FindAccountList: Server returned null.", "red");
                if (!_isLoginRecovery) BindAccount();
                return;
            }

            try
            {
                AppLog("Checking Account List...");
                if (result["accounts"] != null && result["accounts"].HasValues)
                {
                    List<AccountDetail> accountList = JsonConvert.DeserializeObject<List<AccountDetail>>(result["accounts"].ToString());

                    if (accountList.Count > 0)
                    {
                        var ownerAccount = accountList.Find(account => account.id.Equals(TetraServer.AccountId));
                        if (ownerAccount != null) accountList.Remove(ownerAccount);
                    }

                    if (accountList.Count > 0)
                    {
                        accountList.Sort();
                        AccountDetail firstAccountDetail = accountList.First();
                        AppLog("A recoverable account was found.", "#00FF00");

                        if (!_isLoginRecovery)
                        {
                            BindAccount();
                        }
                        else
                        {
                            TetraServer.LoginToken = firstAccountDetail.loginToken;
                            _onEndTask?.Invoke();
                            TetraServer.Disconnect();
                        }
                        return;
                    }
                }

                AppLog("No old accounts found. Proceeding to Bind...");
                if (!_isLoginRecovery)
                {
                    BindAccount();
                }
                else
                {
                    AppLog("Phone number does not exist.", "yellow");
                }
            }
            catch (Exception e)
            {
                AppLog($"FindAccountList Parse Error: {e.Message}", "red");
                if (!_isLoginRecovery) BindAccount();
            }
        }));
    }

    [ContextMenu("Recovery Bind Account")]
    public void BindAccount()
    {
        AppLog("Bind Account :::::::::::::");
        string tempURL = _baseURL + "recovery-bind-account";
        tempURL = AddQueryParam(tempURL, "access_token", _accessToken);

        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            if (result == null)
            {
                AppLog("Bind Failed: Network or Server error.", "red");
                return;
            }

            try
            {
                AppLog("On Bind Request Success!");
                _onEndTask?.Invoke();

                string phone = "";
                if (result["bindPhoneNumber"] != null) phone = result["bindPhoneNumber"].ToString();
                else if (result["phone"] != null) phone = result["phone"].ToString();

                ChatPhoneAccess.Refresh();
                if (!string.IsNullOrWhiteSpace(phone)) OnBindAccount(phone);
            }
            catch (Exception e)
            {
                AppLog($"BindAccount Parse Error: {e.Message}", "red");
                ChatPhoneAccess.Refresh();
            }
        }));
    }

    public void UnBindAccount()
    {
        UnBindAccount(null);
    }

    public void UnBindAccount(Action<bool> completed)
    {
        if (!TetraServer.IsOnline || pageEntity == null)
        {
            completed?.Invoke(false);
            return;
        }
        pageEntity.RPC("UnBindPhoneNumber", (result) =>
        {
            if (result.Success)
            {
                ChatPhoneAccess.Refresh();
                OnUnBindAccount();
            }
            completed?.Invoke(result.Success);
        });
    }

    // 🟢 حلقه بهینه‌سازی شده با while به جای فراخوانی تو در تو
    private IEnumerator FetchAccessToken()
    {
        while (_progessState == State.SMSRecovery)
        {
            GetAccessToken();
            yield return new WaitForSecondsRealtime(4);
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && _progessState == State.SMSRecovery)
        {
            AppLog("Returned to App. Restarting fetch loop...", "yellow");
            _inProgress = false;

            StopCoroutine(nameof(FetchAccessToken));
            StartCoroutine(nameof(FetchAccessToken));
        }
    }

    private void OnBindAccount(string phoneNumber)
    {
        IsRecoveryActive = false;
        AppLog("Account binding completed.");
        OnChangeBindStatus?.Invoke(true, phoneNumber);
    }

    private void OnUnBindAccount()
    {
        OnChangeBindStatus?.Invoke(false, "");
    }

    public void OpenMessageAppWithText(string message, string targetContactNumber)
    {
        // The server reads only the 15-digit code, so the wording around it can be localized.
        message = RTLLocalizationStudio.SourceTextIndex.Translate(message);
#if UNITY_EDITOR
        GUIUtility.systemCopyBuffer = message;
        AppLog("SMS Copied to Clipboard (Editor Mode)", "yellow");
        return;
#endif

#if UNITY_ANDROID
        AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent");
        AndroidJavaObject intentObject = new AndroidJavaObject("android.content.Intent");
        int FLAG_ACTIVITY_NEW_TASK = intentClass.GetStatic<int>("FLAG_ACTIVITY_NEW_TASK");
        intentObject.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SENDTO"));
        AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri");
        AndroidJavaObject uriObject = uriClass.CallStatic<AndroidJavaObject>("parse", "smsto:" + targetContactNumber);
        intentObject.Call<AndroidJavaObject>("setData", uriObject);
        if (!string.IsNullOrEmpty(message))
        {
            intentObject.Call<AndroidJavaObject>("putExtra", "sms_body", message);
        }
        intentObject.Call<AndroidJavaObject>("addFlags", FLAG_ACTIVITY_NEW_TASK);
        AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        currentActivity.Call("startActivity", intentObject);
#endif

#if UNITY_IOS
        string URL = "sms:" + targetContactNumber + "?&body=" + System.Uri.EscapeDataString(message); 
        Application.OpenURL(URL);
#endif
    }

    // 🟢 متد کاملا ضد کرش برای ارتباط با سرور
    public IEnumerator MakePostRequest(string url, Action<JObject> resultCallback, string authorizationHeaderValue = "")
    {
        UnityWebRequest request = new UnityWebRequest(url, "POST");
        byte[] bodyRaw = Encoding.UTF8.GetBytes("{}");
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();

        if (!string.IsNullOrEmpty(authorizationHeaderValue))
            request.SetRequestHeader("Authorization", authorizationHeaderValue);

        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            AppLog($"HTTP Error: {request.error}", "red");
            resultCallback?.Invoke(null); // برگرداندن null در صورت ارور برای باز شدن قفل‌ها
        }
        else
        {
            try
            {
                resultCallback?.Invoke(JObject.Parse(request.downloadHandler.text));
            }
            catch (Exception e)
            {
                AppLog($"JSON Parse Error in HTTP: {e.Message}", "red");
                resultCallback?.Invoke(null);
            }
        }
    }

    public string AddQueryParam(string url, string paramName, string paramValue)
    {
        bool hasQueryString = url.Contains("?");
        string encodedName = Uri.EscapeDataString(paramName);
        string encodedValue = Uri.EscapeDataString(paramValue);

        StringBuilder queryBuilder = new StringBuilder();
        if (hasQueryString) queryBuilder.Append("&");
        else queryBuilder.Append("?");

        queryBuilder.Append(encodedName).Append("=").Append(encodedValue);
        return url + queryBuilder.ToString();
    }

    [Serializable]
    public class AccountDetail : IComparable<AccountDetail>
    {
        public string id;
        public string uniqueId;
        public string loginToken;
        public string nickName;
        public int trophy;
        public int level;
        public DateTime installDateTime;

        public int CompareTo(AccountDetail otherAccount)
        {
            return otherAccount.trophy.CompareTo(this.trophy);
        }
    }
}
