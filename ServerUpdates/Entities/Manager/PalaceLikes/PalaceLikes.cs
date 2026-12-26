public class EntityCode
{
    // The durable ledger is separate from the public ranking projection. Never trim voters.
    private const string LedgerBoard = "palace_likes_ledger_v1";
    private static readonly System.Threading.SemaphoreSlim[] Gates = CreateGates();

    private static System.Threading.SemaphoreSlim[] CreateGates()
    {
        var gates = new System.Threading.SemaphoreSlim[128];
        for (int i = 0; i < gates.Length; i++) gates[i] = new System.Threading.SemaphoreSlim(1, 1);
        return gates;
    }

    private static System.Threading.SemaphoreSlim Gate(string accountId)
    {
        return Gates[(accountId.GetHashCode() & 0x7fffffff) % Gates.Length];
    }

    [RPC]
    public void GetStatus(RPCResponse response, User user, string accountId)
    {
        Resolve(response, user, accountId, false);
    }

    [RPC]
    public void Like(RPCResponse response, User user, string accountId)
    {
        Resolve(response, user, accountId, true);
    }

    private void Resolve(RPCResponse response, User viewer, string accountId, bool like)
    {
        if (viewer == null || string.IsNullOrEmpty(viewer.Id) || string.IsNullOrWhiteSpace(accountId) || accountId.Length > 128)
        { Error(response, "InvalidAccount"); return; }
        string viewerId = viewer.Id;
        try
        {
            UserManager.Get(accountId.Trim(), target =>
            {
                try
                {
                    if (target == null) { Error(response, "NotFound"); return; }
                    string targetId = target.Id;
                    bool available = target.ProfileFlexData["Stats"]["PalaceCompletionPercent"].asIntDef(0) >= 10;
                    if (like && viewerId == targetId) { Error(response, "OwnPalace"); return; }
                    if (like && !available) { Error(response, "PalaceUnavailable"); return; }
                    // Capture metadata before awaiting storage. No User object crosses an await.
                    var publish = Publisher(target);
                    Process(response, viewerId, targetId, available, like, publish);
                }
                catch (System.Exception error) { Failure(response, error); }
            });
        }
        catch (System.Exception error) { Failure(response, error); }
    }

    private System.Func<long, System.Threading.Tasks.Task> Publisher(User target)
    {
        var leaderboard = target.GetEntity("Leaderboard", "Manager");
        if (leaderboard == null) return null;
        string id = target.Id;
        string metadata = leaderboard.Invoke("CreatePalaceLikesMetadata", new object[] { target }) as string;
        if (string.IsNullOrEmpty(metadata)) return null;
        return total => leaderboard.Invoke("SetPalaceLikesScore", new object[] { id, total, metadata }) as System.Threading.Tasks.Task;
    }

    private async void Process(RPCResponse response, string viewerId, string targetId, bool available,
        bool like, System.Func<long, System.Threading.Tasks.Task> publish)
    {
        try
        {
            var result = await ReadOrLike(viewerId, targetId, available, like, publish).ConfigureAwait(false);
            response.Echo(result);
        }
        catch (System.Exception error) { Failure(response, error); }
    }

    // Server-only repair path used when opening the permanent leaderboard.
    public System.Threading.Tasks.Task SyncLeaderboard(User user)
    {
        return ReadOrLike(user.Id, user.Id, false, false, Publisher(user));
    }

    private async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> ReadOrLike(
        string viewerId, string targetId, bool available, bool like,
        System.Func<long, System.Threading.Tasks.Task> publish)
    {
        var gate = Gate(targetId);
        await gate.WaitAsync().ConfigureAwait(false);
        Newtonsoft.Json.Linq.JObject result;
        System.Threading.Tasks.Task projection = null;
        try
        {
            var store = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            string raw = await store.GetMetaData(LedgerBoard, targetId).ConfigureAwait(false);
            var voters = ReadVoters(raw);
            bool liked = false;
            foreach (var voter in voters) if ((string)voter == viewerId) { liked = true; break; }
            bool added = like && !liked;
            if (added)
            {
                voters.Add(viewerId);
                var state = new Newtonsoft.Json.Linq.JObject { { "Version", 1 }, { "Voters", voters } };
                // One atomic row contains both the unique voters and their total. A lost reply is safe to retry.
                await store.SetValue(LedgerBoard, targetId, voters.Count,
                    state.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
                liked = true;
            }
            long total = voters.Count;
            result = new Newtonsoft.Json.Linq.JObject {
                { "Status", "Success" }, { "AccountId", targetId }, { "Count", total },
                { "LikedByMe", liked }, { "CanLike", available && viewerId != targetId && !liked },
                { "Available", available }, { "Added", added }
            };
            // Enqueue while holding the same gate so a stale count can never follow a newer count.
            if (total > 0 && publish != null)
            {
                try { projection = publish(total); }
                catch (System.Exception error) { Debug.Log("Palace likes leaderboard pending: " + error.Message); }
            }
        }
        finally { gate.Release(); }
        if (projection != null)
            await System.Threading.Tasks.Task.WhenAny(projection, System.Threading.Tasks.Task.Delay(1500)).ConfigureAwait(false);
        return result;
    }

    private Newtonsoft.Json.Linq.JArray ReadVoters(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return new Newtonsoft.Json.Linq.JArray();
        var state = Newtonsoft.Json.Linq.JObject.Parse(raw);
        var voters = state["Voters"] as Newtonsoft.Json.Linq.JArray;
        if ((int?)state["Version"] != 1 || voters == null) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        var unique = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        foreach (var token in voters)
        {
            if (token.Type != Newtonsoft.Json.Linq.JTokenType.String || string.IsNullOrEmpty((string)token) || !unique.Add((string)token))
                throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        }
        return voters;
    }

    private void Failure(RPCResponse response, System.Exception error)
    {
        Debug.Log("Palace likes unavailable: " + error.Message);
        Error(response, "PalaceLikesUnavailable");
    }

    private void Error(RPCResponse response, string code)
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Error" }, { "Code", code } });
    }
}
