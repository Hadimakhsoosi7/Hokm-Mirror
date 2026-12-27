using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Unauthenticated recovery only. This client never calls the account-binding endpoint.</summary>
public sealed class AccountRecoveryClient : MonoBehaviour
{
    public sealed class Account
    {
        public string Id, UniqueId, Name;
        public int Trophy, Level;
        internal string LoginToken;
    }

    public event Action<string> StatusChanged;
    public event Action<List<Account>> AccountsReceived;
    public event Action<string> Failed;
    public bool IsPending { get; private set; }
    public bool HasValidSession => !string.IsNullOrEmpty(accessToken) && Time.realtimeSinceStartup < expiresAt;

    private const string BaseUrl = "https://sv1.hokmbaz.ir/v1/hokmland/web-hook/";
    private string accessToken;
    private float expiresAt;
    private UnityWebRequest activeRequest;
    private readonly List<Account> accounts = new List<Account>();
#if UNITY_EDITOR
    internal Func<string, string, Action<JObject>, IEnumerator> TestTransport;
    internal Action<string, string> TestSms;
#endif

    public void Begin()
    {
        Cancel();
        IsPending = true;
        AnalyticsManager.Track("account_flow", new { schema_v = 2, flow = "recover", origin = "unknown", step = "open", result = "started" });
        expiresAt = Time.realtimeSinceStartup + 600f;
        StartCoroutine(Recover());
    }

    public void Cancel()
    {
        if (IsPending) AnalyticsManager.Track("account_flow", new { schema_v = 2, flow = "recover", origin = "unknown", step = "cancel", result = "cancelled" });
        activeRequest?.Abort();
        activeRequest = null;
        StopAllCoroutines();
        IsPending = false;
        accessToken = null;
        accounts.Clear();
    }

    public bool TryGetLoginToken(Account account, out string token)
    {
        token = null;
        if (!HasValidSession || account == null || !accounts.Contains(account)) return false;
        token = account.LoginToken;
        return !string.IsNullOrWhiteSpace(token);
    }

    private IEnumerator Recover()
    {
        StatusChanged?.Invoke("در حال آماده‌سازی پیامک…");
        JObject result = null;
        // Deliberately omit Authorization: sending the current login token can auto-bind its account.
        yield return Post("generate-recovery-sms-text", null, value => result = value);
        if (result == null) { Fail("ارتباط برقرار نشد. اینترنت را بررسی کن و دوباره تلاش کن."); yield break; }
        string clientToken = (string)result["client_token"];
        string destination = (string)result["destination"];
        string message = (string)result["sms_text"];
        if (string.IsNullOrWhiteSpace(clientToken) || string.IsNullOrWhiteSpace(destination) || string.IsNullOrWhiteSpace(message))
        { Fail("پاسخ سرویس پیامک معتبر نیست. دوباره تلاش کن."); yield break; }

        // Keep registration and recovery copy distinct, including inside the SMS app.
        try
        {
            message = AccountLoginRecoveryUI.ResolveText("برای بازیابی حساب، این پیامک را ارسال کن و به بازی برگرد. کد: ") + ExtractCode(message);
#if UNITY_EDITOR
            if (TestSms != null) TestSms(destination, message);
            else OpenSms(destination, message);
#else
            OpenSms(destination, message);
#endif
        }
        catch (Exception) { Fail("برنامه پیامک باز نشد. امکان ارسال پیامک را روی دستگاه بررسی کن."); yield break; }
        StatusChanged?.Invoke("پیامک آماده را با شماره‌ای که حسابت را ذخیره کردی ارسال کن و به بازی برگرد.\nدر انتظار تایید پیامک…");

        int consecutiveErrors = 0;
        while (Time.realtimeSinceStartup < expiresAt)
        {
            yield return new WaitForSecondsRealtime(3f);
            result = null;
            yield return Post("recovery-get-access-token", "client_token=" + Uri.EscapeDataString(clientToken), value => result = value);
            if (result == null)
            {
                if (++consecutiveErrors >= 3) { Fail("ارتباط با سرور قطع شد. دوباره تلاش کن."); yield break; }
                continue;
            }
            consecutiveErrors = 0;
            if ((string)result["state"] != "verify") continue;
            accessToken = (string)result["access_token"];
            if (string.IsNullOrWhiteSpace(accessToken)) { Fail("تایید پیامک کامل نشد. دوباره تلاش کن."); yield break; }
            StatusChanged?.Invoke("شماره تایید شد؛ در حال دریافت حساب‌ها…");
            result = null;
            yield return Post("recovery-list-accounts", "access_token=" + Uri.EscapeDataString(accessToken), value => result = value);
            if (result == null || !(result["accounts"] is JArray rows))
            { Fail("دریافت حساب‌ها انجام نشد. دوباره تلاش کن."); yield break; }
            foreach (var row in rows)
            {
                Account account;
                try { account = ParseAccount(row); }
                catch (Exception) { continue; }
                if (account != null && !accounts.Exists(item => item.Id == account.Id)) accounts.Add(account);
            }
            if (rows.Count > 0 && accounts.Count == 0)
            { Fail("اطلاعات حساب‌ها کامل نیست. دوباره تلاش کن یا با پشتیبانی تماس بگیر."); yield break; }
            accounts.Sort((a, b) => b.Trophy.CompareTo(a.Trophy));
            IsPending = false;
            AnalyticsManager.Track("account_flow", new { schema_v = 2, flow = "recover", origin = "unknown", step = "access", result = "success" });
            AccountsReceived?.Invoke(new List<Account>(accounts));
            yield break;
        }
        Fail("مهلت بازیابی تمام شد. برای دریافت پیامک جدید دوباره تلاش کن.");
    }

    private static string ExtractCode(string message)
    {
        var match = System.Text.RegularExpressions.Regex.Match(message, @"\d{15}");
        if (!match.Success) throw new FormatException("Missing recovery code");
        return match.Value;
    }

    internal static Account ParseAccount(JToken row)
    {
        if (!(row is JObject)) return null;
        string id = (string)row["id"], token = (string)row["loginToken"];
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(token)) return null;
        int xp = row["xp"]?.Value<int>() ?? -1;
        int? accountXp = row["accountXp"]?.Value<int>();
        int level = ProgressManager.UsesAccountProgression && accountXp.HasValue
            ? ProgressManager.GetLevelFromTotalXP(accountXp.Value)
            : xp >= 0 ? ProgressManager.GetLegacyLevelFromTotalXP(xp) : Math.Max(1, row["level"]?.Value<int>() ?? 1);
        return new Account {
            Id = id, LoginToken = token, UniqueId = (string)row["uniqueId"] ?? "",
            Name = string.IsNullOrWhiteSpace((string)row["nickName"]) ? "بازیکن" : (string)row["nickName"],
            Trophy = Math.Max(0, row["trophy"]?.Value<int>() ?? 0),
            Level = level
        };
    }

    private IEnumerator Post(string endpoint, string query, Action<JObject> completed)
    {
#if UNITY_EDITOR
        if (TestTransport != null)
        {
            yield return TestTransport(endpoint, query, completed);
            yield break;
        }
#endif
        string url = BaseUrl + endpoint + (string.IsNullOrEmpty(query) ? "" : "?" + query);
        using (var request = new UnityWebRequest(url, "POST"))
        {
            request.timeout = 15;
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}"));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            activeRequest = request;
            yield return request.SendWebRequest();
            activeRequest = null;
            JObject result = null;
            if (request.result == UnityWebRequest.Result.Success)
            {
                try { result = JObject.Parse(request.downloadHandler.text); }
                catch (Exception) { /* Show a user-facing retry state; never log recovery credentials. */ }
            }
            completed(result);
        }
    }

    private void Fail(string message)
    {
        IsPending = false;
        accessToken = null;
        accounts.Clear();
        AnalyticsManager.Track("account_flow", new { schema_v = 2, flow = "recover", origin = "unknown", step = "access", result = "failed" });
        Failed?.Invoke(message);
    }

    private static void OpenSms(string destination, string message)
    {
        // The server reads only the 15-digit code, so the wording around it can be localized.
        message = RTLLocalizationStudio.SourceTextIndex.Translate(message);
#if UNITY_EDITOR
        GUIUtility.systemCopyBuffer = message;
#elif UNITY_ANDROID
        using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SENDTO"))
        using (var uri = new AndroidJavaClass("android.net.Uri"))
        using (var address = uri.CallStatic<AndroidJavaObject>("parse", "smsto:" + destination))
        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
        {
            intent.Call<AndroidJavaObject>("setData", address);
            intent.Call<AndroidJavaObject>("putExtra", "sms_body", message);
            activity.Call("startActivity", intent);
        }
#else
        Application.OpenURL("sms:" + destination + "?&body=" + Uri.EscapeDataString(message));
#endif
    }

    private void OnDestroy() { Cancel(); }
}
