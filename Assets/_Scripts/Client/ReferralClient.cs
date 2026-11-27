using System;
using Newtonsoft.Json.Linq;
using Tetra;

/// <summary>Transport only. Referral eligibility and rewards are decided by the server.</summary>
public static class ReferralClient
{
    public static void GetStatus(Action<JObject> success, Action<string> error)
    {
        Call("GetStatus", success, error);
    }

    public static void Redeem(string inviterUniqueId, Action<JObject> success, Action<string> error)
    {
        Call("Redeem", success, error, inviterUniqueId);
    }

    public static void ClaimInviteeReward(Action<JObject> success, Action<string> error)
    {
        Call("ClaimInviteeReward", success, error);
    }

    public static void ClaimStep(int step, Action<JObject> success, Action<string> error)
    {
        Call("ClaimStep", success, error, step);
    }

    private static void Call(string method, Action<JObject> success, Action<string> error, params object[] args)
    {
        if (!TetraServer.IsOnline) { error?.Invoke("ReferralOffline"); return; }
        Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Referral, ServerEntities.Manager);
        if (entity == null) { error?.Invoke("ReferralUnavailable"); return; }
        entity.RPC(method, callback =>
        {
            if (!callback.Success) { error?.Invoke("ReferralTransportError"); return; }
            JObject result;
            try { result = JObject.Parse(callback.Value); }
            catch { error?.Invoke("InvalidReferralResponse"); return; }
            if ((string)result["Status"] != "Success")
            {
                error?.Invoke((string)result["Code"] ?? "ReferralRequestFailed");
                return;
            }
            success?.Invoke(result);
        }, args);
    }
}
