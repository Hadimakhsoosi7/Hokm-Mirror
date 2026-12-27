using System;
using System.Globalization;
using System.Threading;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Data;

public sealed class PalaceLikeState
{
    public bool Success { get; private set; }
    public string AccountId { get; private set; }
    public long Count { get; private set; }
    public bool LikedByMe { get; private set; }
    public bool CanLike { get; private set; }
    public bool Available { get; private set; }
    public bool AlreadyLiked { get; private set; }
    public long Revision { get; private set; }
    public int LikeCost { get; private set; }
    public bool SupportsPaidLikes { get; private set; }
    public bool WalletChanged { get; private set; }
    public bool Changed { get; private set; }
    public string ErrorCode { get; private set; }

    public static PalaceLikeState Error(string code) => new PalaceLikeState { ErrorCode = code };

    internal static PalaceLikeState Parse(string json)
    {
        var value = JObject.Parse(json);
        if ((string)value["Status"] != "Success") return Error((string)value["Code"] ?? "Unavailable");
        long count = (long?)value["Count"] ?? -1;
        string id = (string)value["AccountId"];
        if (count < 0 || string.IsNullOrEmpty(id)) return Error("InvalidResponse");
        long revision = (long?)value["Revision"] ?? -1;
        int cost = (int?)value["LikeCost"] ?? 0;
        bool paid = (int?)value["Protocol"] == 4 && revision >= 0 &&
            value["LikeCost"]?.Type == JTokenType.Integer && cost > 0;
        return new PalaceLikeState {
            Success = true, AccountId = id, Count = count,
            LikedByMe = (bool?)value["LikedByMe"] ?? false,
            CanLike = paid && ((bool?)value["CanLike"] ?? false),
            AlreadyLiked = (bool?)value["AlreadyLiked"] ?? false,
            Available = (bool?)value["Available"] ?? false,
            Revision = revision, LikeCost = cost, SupportsPaidLikes = paid,
            WalletChanged = (bool?)value["WalletChanged"] ?? false,
            Changed = (bool?)value["Changed"] ?? false
        };
    }
}

public static class PalaceLikesClient
{
    public static event Action Changed;

    public static void GetStatus(string accountId, Action<PalaceLikeState> callback) => Send("GetStatus", accountId, callback);

    public static void Like(string accountId, long revision, Action<PalaceLikeState> callback)
        => Like(accountId, revision, 1, callback);

    public static void Like(string accountId, long revision, int quantity, Action<PalaceLikeState> callback)
        => Like(accountId, revision, quantity, 1, callback);

    public static void Like(string accountId, long revision, int quantity, int unitCost, Action<PalaceLikeState> callback)
    {
        var request = new FlexData();
        request["AccountId"].asString = accountId;
        request["Liked"].asBool = true;
        request["Revision"].asString = revision.ToString(CultureInfo.InvariantCulture);
        request["Quantity"].asString = quantity.ToString(CultureInfo.InvariantCulture);
        request["UnitCost"].asString = unitCost.ToString(CultureInfo.InvariantCulture);
        Send("SetLike", request, callback);
    }

    private static void Send(string method, object request, Action<PalaceLikeState> callback)
    {
        int completed = 0;
        Action<PalaceLikeState> finish = state =>
        {
            if (Interlocked.Exchange(ref completed, 1) != 0) return;
            if (method == "SetLike" && state.Success) Changed?.Invoke();
            callback?.Invoke(state);
        };
        try
        {
            var entity = TetraServer.EntityManager.GetEntity(ServerEntities.PalaceLikes, ServerEntities.Manager);
            if (entity == null || request == null) { finish(PalaceLikeState.Error("Unavailable")); return; }
            entity.RPC(method, result =>
            {
                PalaceLikeState state;
                try { state = result.Success && !string.IsNullOrEmpty(result.Value) ? PalaceLikeState.Parse(result.Value) : PalaceLikeState.Error("Network"); }
                catch (Exception) { state = PalaceLikeState.Error("InvalidResponse"); }
                finish(state);
            }, request);
        }
        catch (Exception) { finish(PalaceLikeState.Error("Unavailable")); }
    }

    public static string FormatCount(long count)
    {
        char[] text = Math.Max(0, count).ToString("N0", CultureInfo.InvariantCulture).ToCharArray();
        for (int i = 0; i < text.Length; i++)
            if (text[i] >= '0' && text[i] <= '9') text[i] = (char)('۰' + text[i] - '0');
        return new string(text);
    }
}
