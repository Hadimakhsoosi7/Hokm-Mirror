using System;
using Newtonsoft.Json.Linq;
using Tetra;

/// <summary>Calls the authoritative Manager>GachaInventory RPCs. No local wallet or inventory writes.</summary>
public static class GachaInventoryClient
{
    public static void GetInventory(Action<JObject> success, Action<string> error)
    { Call("GetInventory", success, error); }

    public static void GetUpgradeQuote(int itemId, Action<JObject> success, Action<string> error)
    { Call("GetUpgradeQuote", success, error, itemId); }

    // Pass the displayed level from the last server response. A retry must reuse that level.
    public static void UpgradeItem(int itemId, int expectedLevel, Action<JObject> success, Action<string> error)
    {
        Call("UpgradeItem", result =>
        {
            CurrencyManager.Refresh(() => ProgressManager.Refresh(() => { if (success != null) success(result); }));
        }, error, itemId, expectedLevel);
    }

    private static void Call(string method, Action<JObject> success, Action<string> error, params object[] args)
    {
        if (!ProgressManager.UsesAccountProgression) { error?.Invoke("GachaLocked"); return; }
        Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.GachaInventory, ServerEntities.Manager);
        if (entity == null) { if (error != null) error("GachaInventoryUnavailable"); return; }
        entity.RPC(method, callback =>
        {
            if (!callback.Success) { if (error != null) error("GachaRequestFailed"); return; }
            JObject result;
            try { result = JObject.Parse(callback.Value); }
            catch { if (error != null) error("InvalidGachaResponse"); return; }
            if ((string)result["Status"] != "Success")
            { if (error != null) error((string)result["Code"] ?? "GachaRequestFailed"); return; }
            if (success != null) success(result);
        }, args);
    }
}
