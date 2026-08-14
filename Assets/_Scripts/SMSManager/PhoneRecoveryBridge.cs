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
    private static Entity pageEntity
    {
        get
        {
            return TetraServer.EntityManager.GetEntity("Global", "GameSetup");
        }
    }
    public static bool HaveVerifyPhoneNumber
    {
        get
        {
            if (string.IsNullOrEmpty(pageEntity["VerifyPhoneNumber"].AsString))
            {
                return false;
            }
            return true;
        }
    }

    public static string PhoneNumber
    {
        get
        {
            return pageEntity["VerifyPhoneNumber"].AsString;
        }
    }

    public void Init(Action onStartTask, Action onEndTask, Action onFetching)
    {
        _onStartTask = onStartTask;
        _onEndTask = onEndTask;
        _onFetching = onFetching;
    }

    // جایگزینی Popup با اجرای مستقیم پروسه
    public void RecoveryAccount()
    {
        Debug.Log("Starting Recovery/Bind Process...");
        GetSMSCode();
    }

    public void GetSMSCode()
    {
        _progessState = State.SMSRecovery;
        string tempURL = _baseURL + "generate-recovery-sms-text";
        tempURL = AddQueryParam(tempURL, "device_id", SystemInfo.deviceUniqueIdentifier);
        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            Debug.Log("GET SMS Code :::::::::::::::::::::::::::::::::::::::::");
            _onStartTask?.Invoke();
            _clientToken = result["client_token"].ToString();
            OpenMessageAppWithText(result["sms_text"].ToString(), result["destination"].ToString());
            OnGetSMSCode();
        }, TetraServer.LoginToken));
    }

    private void OnGetSMSCode()
    {
        _onFetching?.Invoke();
        print("On Get SMS");
        StartCoroutine(FetchAccessToken());
    }

    private void OnGetAccessToken()
    {
        StopAllCoroutines();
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
                if (result["state"].ToString().Equals("verify"))
                {
                    _accessToken = result["access_token"].ToString();
                    _progessState = State.AccessToken;
                    OnGetAccessToken();
                }
                _inProgress = false;
            }));
        }
    }

    public void CancelProcess()
    {
        StopAllCoroutines();
    }

    // جایگزینی Popup با تصمیم‌گیری مستقیم بر اساس نوع ریکاوری
    public void FindAccountList()
    {
        string tempURL = _baseURL + "recovery-list-accounts";
        tempURL = AddQueryParam(tempURL, "access_token", _accessToken);
        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            List<AccountDetail> accountList = JsonConvert.DeserializeObject<List<AccountDetail>>(result["accounts"].ToString());
            if (accountList.Count > 0) // remove current account from list 
            {
                var ownerAccount = accountList.Find(account => account.id.Equals(TetraServer.AccountId));
                if (ownerAccount != null) accountList.Remove(ownerAccount);
            }

            if (accountList.Count > 0)
            {
                accountList.Sort();
                AccountDetail firstAccountDetail = accountList.First();
                Debug.Log($"Old Account Found: {firstAccountDetail.nickName} | Trophies: {firstAccountDetail.trophy}");

                if (_isLoginRecovery is false)
                {
                    BindAccount();
                }
                else
                {
                    TetraServer.LoginToken = firstAccountDetail.loginToken;
                    _onEndTask?.Invoke();
                    // اطمینان حاصل کنید کلاس LoginScene در پروژه شما وجود دارد، در غیر این صورت این خطوط را کامنت کنید
                    //LoginScene.ExternalDisconnectReason = DisconnectReason.FromClient;
                    TetraServer.Disconnect();
                }
            }
            else
            {
                if (_isLoginRecovery is false)
                {
                    BindAccount();
                }
                else
                {
                    Debug.LogWarning("Phone number does not exist.");
                }
            }
        }));
    }

    [ContextMenu("Recovery Bind Account")]
    public void BindAccount()
    {
        print("Bind Account :::::::::::::  ");
        string tempURL = _baseURL + "recovery-bind-account";
        tempURL = AddQueryParam(tempURL, "access_token", _accessToken);
        StartCoroutine(MakePostRequest(tempURL, (result) =>
        {
            print("On Bind Request :::::::::::::::  ");
            _onEndTask?.Invoke();
            OnBindAccount(result["bindPhoneNumber"].ToString());
        }));
    }

    public void UnBindAccount()
    {
        pageEntity.RPC("UnBindPhoneNumber", (result) =>
        {
            if (result.Success)
            {
                OnUnBindAccount();
            }
            else
            {
            }
        });
    }

    private IEnumerator FetchAccessToken()
    {
        GetAccessToken();
        if (_progessState != State.AccessToken)
        {
            yield return new WaitForSecondsRealtime(4);
            StartCoroutine(FetchAccessToken());
        }
    }

    private void OnBindAccount(string phoneNumber)
    {
        print("OnBind Account ::::::::::::::::::::::::::");
        OnChangeBindStatus?.Invoke(true, phoneNumber);
    }

    private void OnUnBindAccount()
    {
        OnChangeBindStatus?.Invoke(false, "");
    }

    public void OpenMessageAppWithText(string message, string targetContactNumber)
    {
#if UNITY_EDITOR
        GUIUtility.systemCopyBuffer = message;
        return;
#endif

#if UNITY_ANDROID

        AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent");
        AndroidJavaObject intentObject = new AndroidJavaObject("android.content.Intent");

        int FLAG_ACTIVITY_NEW_TASK = intentClass.GetStatic<int>("FLAG_ACTIVITY_NEW_TASK");

        // Set action for sending SMS
        intentObject.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SENDTO"));

        // Set the data (phone number)
        AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri");
        AndroidJavaObject uriObject = uriClass.CallStatic<AndroidJavaObject>("parse", "smsto:" + targetContactNumber);
        intentObject.Call<AndroidJavaObject>("setData", uriObject);

        // Add message if provided
        if (!string.IsNullOrEmpty(message))
        {
            intentObject.Call<AndroidJavaObject>("putExtra", "sms_body", message);
        }
        intentObject.Call<AndroidJavaObject>("addFlags", FLAG_ACTIVITY_NEW_TASK);
        // Get the current Unity activity and start the activity with the intent
        AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        currentActivity.Call("startActivity", intentObject);
#endif

#if UNITY_IOS
            string URL ="sms:"+targetContactNumber+"?&body="+ System.Uri.EscapeDataString(message); 
#endif
    }

    public IEnumerator MakePostRequest(string url, Action<JObject> result, string authorizationHeaderValue = "")
    {
        UnityWebRequest request = new UnityWebRequest(url, "POST");

        // === تغییرات مهم اینجاست ===
        // یک بدنه جیسون خالی می‌سازیم تا سرور موقع پارس کردن کرش نکنه
        byte[] bodyRaw = Encoding.UTF8.GetBytes("{}");
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        // ============================

        if (!string.IsNullOrEmpty(authorizationHeaderValue))
            request.SetRequestHeader("Authorization", authorizationHeaderValue);

        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            // آدرس URL رو هم توی ارور چاپ می‌کنیم تا اگه مشکلی بود راحت‌تر پیداش کنیم
            Debug.LogError($"Error: {request.error} | URL: {url}");
        }
        else
        {
            result?.Invoke(JObject.Parse(request.downloadHandler.text));
        }
    }

    public string AddQueryParam(string url, string paramName, string paramValue)
    {
        bool hasQueryString = url.Contains("?");
        string encodedName = Uri.EscapeDataString(paramName);
        string encodedValue = Uri.EscapeDataString(paramValue);

        StringBuilder queryBuilder = new StringBuilder();
        if (hasQueryString)
        {
            queryBuilder.Append("&");
        }
        else
        {
            queryBuilder.Append("?");
        }
        queryBuilder.Append(encodedName);
        queryBuilder.Append("=");
        queryBuilder.Append(encodedValue);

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