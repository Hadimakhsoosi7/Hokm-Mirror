using System;
using Newtonsoft.Json.Linq;
using Tetra;

/// <summary>Transport only. Referral eligibility and rewards are decided by the server.</summary>
public static class ReferralClient
{
    // Public properties can describe rewards, but never establish account eligibility.
    public static void GetRewardPreview(Action<JObject> complete)
    {
        var entity = TetraServer.IsOnline
            ? TetraServer.EntityManager.GetEntity(ServerEntities.Referral, ServerEntities.Manager)
            : null;
        if (entity == null) { complete(null); return; }
        entity.Update(() =>
        {
            JObject preview = null;
            try
            {
                var rewards = JArray.Parse(entity["RewardsJson"].AsString);
                int steps = entity["ActiveSteps"].AsInt;
                int level = entity["MinLevel"].AsInt;
                int coins = entity["InviteeCoins"].AsInt;
                if (steps >= 0 && steps <= rewards.Count && level > 0 && coins >= 0)
                    preview = new JObject
                    {
                        ["Rewards"] = rewards, ["ActiveSteps"] = steps,
                        ["MinLevel"] = level, ["InviteeCoins"] = coins
                    };
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[Referral] Cannot read public settings: {ex.Message}");
            }
            complete(preview);
        });
    }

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
