using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;

/// <summary>Shared chat permission. UI should observe Changed and read RequiresPhoneRegistration.</summary>
public sealed class ChatPhoneAccess : MonoBehaviour
{
    public const string RegistrationMessage = "برای ارسال پیام ابتدا شماره تلفن خود را ثبت کنید.";
    public static event Action Changed;
    public static event Action RegistrationRequested;
    public static bool IsReady { get; private set; }
    public static bool RequireVerifiedPhone { get; private set; }
    public static bool HasVerifiedPhone { get; private set; }
    public static bool CanSend => TetraServer.IsOnline && IsReady &&
        (!RequireVerifiedPhone || HasVerifiedPhone);
    public static bool RequiresPhoneRegistration => IsReady && RequireVerifiedPhone && !HasVerifiedPhone;
    public static string BlockReason => RequiresPhoneRegistration ? RegistrationMessage : "در حال بررسی مجوز ارسال پیام؛ لطفاً دوباره تلاش کنید.";

    private static ChatPhoneAccess instance;
    private int generation;
    private bool pending;
    private float startedAt;
    private float nextRefresh;
    private string accountId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        Changed = null;
        RegistrationRequested = null;
        IsReady = RequireVerifiedPhone = HasVerifiedPhone = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var host = new GameObject("ChatPhoneAccess");
        instance = host.AddComponent<ChatPhoneAccess>();
        DontDestroyOnLoad(host);
    }

    private void OnEnable()
    {
        PhoneRecoveryBridge.OnChangeBindStatus += PhoneChanged;
        TetraServer.OnLoginToServer += Refresh;
    }
    private void OnDisable()
    {
        PhoneRecoveryBridge.OnChangeBindStatus -= PhoneChanged;
        TetraServer.OnLoginToServer -= Refresh;
    }
    private void PhoneChanged(bool bound, string phone) => Refresh(); // Never trust the UI event as proof.

    /// <summary>Call on Send clicks before clearing the draft. Only phone restrictions request a popup.</summary>
    public static bool RequestSendPermission()
    {
        if (CanSend) return true;
        if (RequiresPhoneRegistration) RegistrationRequested?.Invoke();
        return false;
    }

    public static void Refresh()
    {
        if (instance == null) return;
        instance.generation++;
        instance.pending = false;
        instance.nextRefresh = 0;
        SetState(false, false, false);
    }

    private static void SetState(bool ready, bool required, bool verified)
    {
        if (IsReady == ready && RequireVerifiedPhone == required && HasVerifiedPhone == verified) return;
        IsReady = ready;
        RequireVerifiedPhone = required;
        HasVerifiedPhone = verified;
        Changed?.Invoke();
    }

    private IEnumerator Start()
    {
        while (true)
        {
            Tick();
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    private void OnApplicationFocus(bool focus) { if (focus) Refresh(); }

    private void Tick()
    {
        var currentAccount = TetraServer.IsOnline ? TetraServer.AccountId : null;
        if (currentAccount != accountId)
        {
            accountId = currentAccount;
            Refresh();
        }
        if (string.IsNullOrEmpty(accountId)) return;
        if (pending && Time.realtimeSinceStartup - startedAt >= 10f)
        {
            generation++;
            pending = false;
            SetState(false, false, false);
            nextRefresh = Time.realtimeSinceStartup + 5f;
        }
        if (pending || Time.realtimeSinceStartup < nextRefresh) return;
        var entity = TetraServer.EntityManager.GetEntity(ServerEntities.Settings, ServerEntities.ChatAccess);
        if (entity == null)
        {
            SetState(false, false, false);
            nextRefresh = Time.realtimeSinceStartup + 5f;
            return;
        }
        pending = true;
        startedAt = Time.realtimeSinceStartup;
        int requestGeneration = ++generation;
        entity.RPC("Get", result =>
        {
            if (requestGeneration != generation || !TetraServer.IsOnline || accountId != TetraServer.AccountId) return;
            pending = false;
            nextRefresh = Time.realtimeSinceStartup + 15f;
            try
            {
                var data = result.Success ? JObject.Parse(result.Value) : null;
                bool valid = data != null && data["require_verified_phone"]?.Type == JTokenType.Boolean &&
                    data["has_verified_phone"]?.Type == JTokenType.Boolean;
                SetState(valid, valid && (bool)data["require_verified_phone"], valid && (bool)data["has_verified_phone"]);
            }
            catch (Exception) { SetState(false, false, false); }
        });
    }
}
