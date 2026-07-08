using Newtonsoft.Json.Linq;
using System.Collections;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using static Tetra.TetraServer;

public class AccountRecoveryController : MonoBehaviour
{
    [Header("UI Elements")]
    public Button actionButton;
    public TextMeshProUGUI buttonText;
    public TextMeshProUGUI phoneNumberText;

    [Header("Server Config")]
    // پیشوند http:// اضافه شد تا یونیتی پروتکل را درست تشخیص دهد.
    // اگر سرورتان پورت خاصی دارد (مثلا 8080) آن را به انتها اضافه کنید: http://212.33.203.84:8080
    public string webhookBaseUrl = "https://212.33.203.84";

    private string currentClientToken;
    private bool isCheckingStatus = false;

    void Start()
    {
        actionButton.onClick.AddListener(OnActionButtonClicked);
        ResetToDefaultState();

        if (TetraServer.IsOnline && !string.IsNullOrEmpty(PhoneNumber.phoneNumber))
        {
            SetAsConnected(PhoneNumber.phoneNumber);
        }
    }

    void OnActionButtonClicked()
    {
        if (isCheckingStatus || !TetraServer.IsOnline) return;

        StartCoroutine(SendGenerateSMSRequest());
    }

    IEnumerator SendGenerateSMSRequest()
    {
        SetAsLoading("در حال ارتباط...");

        string url = $"{webhookBaseUrl}/generate-recovery-sms-text";
        WWWForm form = new WWWForm();

        using (UnityWebRequest webRequest = UnityWebRequest.Post(url, form))
        {
            // --- اتصال کلاس نادیده گرفتن خطای SSL به ریکوئست ---
            webRequest.certificateHandler = new BypassCertificate();

            // ارسال توکن کاربر به سرور برای شناسایی اکانت
            if (TetraServer.HasLoginToken)
            {
                webRequest.SetRequestHeader("Authorization", TetraServer.LoginToken);
            }

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                JObject response = JObject.Parse(webRequest.downloadHandler.text);

                string smsText = (string)response["sms_text"];
                string clientToken = (string)response["client_token"];
                string destination = (string)response["destination"];

                currentClientToken = clientToken;

                SMSManager.OpenSMSApp(destination, smsText);

                StartCoroutine(CheckSMSVerificationStatus());
            }
            else
            {
                Debug.LogError("Error generating SMS text: " + webRequest.error);
                ResetToDefaultState();
            }
        }
    }

    IEnumerator CheckSMSVerificationStatus()
    {
        isCheckingStatus = true;
        SetAsLoading("در انتظار پیامک...");

        float timeout = 60f;
        float elapsed = 0f;
        bool isVerified = false;

        while (elapsed < timeout && !isVerified)
        {
            yield return new WaitForSeconds(4f);
            elapsed += 4f;

            string url = $"{webhookBaseUrl}/recovery-get-access-token?client_token={currentClientToken}";

            using (UnityWebRequest webRequest = UnityWebRequest.Post(url, new WWWForm()))
            {
                // --- اتصال کلاس نادیده گرفتن خطای SSL به ریکوئست ---
                webRequest.certificateHandler = new BypassCertificate();

                yield return webRequest.SendWebRequest();

                if (webRequest.result == UnityWebRequest.Result.Success)
                {
                    JObject response = JObject.Parse(webRequest.downloadHandler.text);

                    if ((string)response["state"] == "verify")
                    {
                        isVerified = true;
                        string accessToken = (string)response["access_token"];
                        string phoneNumber = (string)response["phoneNumber"];

                        StartCoroutine(FinalizeAccountBind(accessToken, phoneNumber));
                    }
                }
            }
        }

        if (!isVerified)
        {
            Debug.LogWarning("زمان بررسی تاییدیه پیامک به پایان رسید.");
            ResetToDefaultState();
        }
    }

    IEnumerator FinalizeAccountBind(string accessToken, string phoneNumber)
    {
        SetAsLoading("در حال اتصال...");

        string url = $"{webhookBaseUrl}/recovery-bind-account?access_token={accessToken}";

        using (UnityWebRequest webRequest = UnityWebRequest.Post(url, new WWWForm()))
        {
            // --- اتصال کلاس نادیده گرفتن خطای SSL به ریکوئست ---
            webRequest.certificateHandler = new BypassCertificate();

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                JObject response = JObject.Parse(webRequest.downloadHandler.text);

                if (response["bindPhoneNumber"] != null)
                {
                    SetAsConnected(phoneNumber);
                }
                else
                {
                    Debug.LogError("خطا در پاسخ نهایی سرور برای اتصال اکانت");
                    ResetToDefaultState();
                }
            }
            else
            {
                Debug.LogError("خطا در نهایی‌سازی اتصال اکانت: " + webRequest.error);
                ResetToDefaultState();
            }
        }
    }

    void ResetToDefaultState()
    {
        isCheckingStatus = false;
        actionButton.interactable = true;
        buttonText.text = "متصل کردن";
        phoneNumberText.text = "";
    }

    void SetAsLoading(string message)
    {
        actionButton.interactable = false;
        buttonText.text = message;
    }

    void SetAsConnected(string phoneNumber)
    {
        isCheckingStatus = false;
        actionButton.interactable = false;
        buttonText.text = "متصل شد";
        phoneNumberText.text = "شماره متصل شده: " + phoneNumber;

        PhoneNumber.phoneNumber = phoneNumber;
        PhoneNumber.isVerifyPhoneNumber = true;
    }

    // کلاس داخلی برای دور زدن خطای گواهینامه SSL
    public class BypassCertificate : CertificateHandler
    {
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            // با برگرداندن true، یونیتی هر گواهینامه‌ای را قبول می‌کند
            return true;
        }
    }
}