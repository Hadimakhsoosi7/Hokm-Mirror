public class EntityCode
{
    private const int LikeCost = 1;
    private const string LedgerBoard = "palace_likes_ledger_v1";
    private static readonly System.Threading.SemaphoreSlim[] Gates = CreateGates();
    private static System.Threading.SemaphoreSlim[] CreateGates()
    {
        var gates = new System.Threading.SemaphoreSlim[128];
        for (int i = 0; i < gates.Length; i++) gates[i] = new System.Threading.SemaphoreSlim(1, 1);
        return gates;
    }
    private static System.Threading.SemaphoreSlim Gate(string id) { return Gates[(id.GetHashCode() & 0x7fffffff) % Gates.Length]; }

    [RPC]
    public void GetStatus(RPCResponse response, User user, string accountId) { Resolve(response, user, accountId, null, -1); }

    [RPC]
    public void Like(RPCResponse response, User user, string accountId)
    {
        // Old clients never showed a paid confirmation. Do not silently charge them.
        Error(response, "PaymentConfirmationRequired");
    }

    [RPC]
    public void SetLike(RPCResponse response, User user, FlexData request)
    {
        long revision;
        int quantity, unitCost;
        if (request == null || !long.TryParse(request["Revision"].asStringDef(""), out revision) || revision < 0 || revision == long.MaxValue)
        { Error(response, "InvalidRequest"); return; }
        if (!int.TryParse(request["Quantity"].asStringDef("1"), out quantity) || quantity <= 0 ||
            !int.TryParse(request["UnitCost"].asStringDef("1"), out unitCost) || unitCost <= 0)
        { Error(response, "InvalidRequest"); return; }
        if (!request["Liked"].asBoolDef(false)) { Error(response, "LikeIsPermanent"); return; }
        Resolve(response, user, request["AccountId"].asStringDef(""), true, revision, quantity, unitCost);
    }

    private void Resolve(RPCResponse response, User viewer, string accountId, bool? desired, long revision, int quantity = 1, int unitCost = 1)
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
                    if (desired.HasValue && viewerId == targetId) { Error(response, "OwnPalace"); return; }
                    if (desired == true && !available) { Error(response, "PalaceUnavailable"); return; }
                    Process(response, viewerId, targetId, available, desired, revision, Publisher(target), quantity, unitCost);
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
        bool? desired, long revision, System.Func<long, System.Threading.Tasks.Task> publish, int quantity = 1, int unitCost = 1)
    {
        try { response.Echo(await ReadOrSet(viewerId, targetId, available, desired, revision, publish, quantity, unitCost).ConfigureAwait(false)); }
        catch (System.Exception error) { Failure(response, error); }
    }

    public System.Threading.Tasks.Task SyncLeaderboard(User user)
    {
        return ReadOrSet(user.Id, user.Id, false, null, -1, Publisher(user));
    }

    private async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> ReadOrSet(string viewerId, string targetId,
        bool available, bool? desired, long expectedRevision, System.Func<long, System.Threading.Tasks.Task> publish, int quantity = 1, int unitCost = 1)
    {
        var gate = Gate(targetId);
        await gate.WaitAsync().ConfigureAwait(false);
        System.Threading.Tasks.Task projection = null;
        Newtonsoft.Json.Linq.JObject result;
        try
        {
            var store = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            bool migrated;
            var state = ReadState(await store.GetMetaData(LedgerBoard, targetId).ConfigureAwait(false), out migrated);
            if (migrated)
                await store.SetValue(LedgerBoard, targetId, Total(state),
                    state.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
            bool walletChanged = false;
            var pending = await WithUser(viewerId, user => Pending(user, targetId)).ConfigureAwait(false);
            if (pending != null)
            {
                await CompletePending(viewerId, targetId, state, pending).ConfigureAwait(false);
                walletChanged = (bool)pending["Liked"];
            }
            long revision = Revision(state, viewerId);
            bool liked = Contains((Newtonsoft.Json.Linq.JArray)state["Voters"], viewerId), changed = false;
            // A fresh revision buys one more like; retries of that revision never charge twice.
            if (desired == true && expectedRevision == revision)
            {
                if (unitCost != LikeCost) throw new System.InvalidOperationException("PriceChanged");
                if (quantity > int.MaxValue / LikeCost) throw new System.InvalidOperationException("InvalidRequest");
                if (revision >= long.MaxValue - 1 || Total(state) > long.MaxValue - quantity)
                    throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
                pending = await WithUser(viewerId, user => BeginPayment(user, targetId, revision, desired.Value, quantity)).ConfigureAwait(false);
                await CompletePending(viewerId, targetId, state, pending).ConfigureAwait(false);
                walletChanged |= desired.Value;
                changed = true; revision = Revision(state, viewerId); liked = desired.Value;
            }
            long total = Total(state);
            result = new Newtonsoft.Json.Linq.JObject {
                { "Status", "Success" }, { "Protocol", 4 }, { "LikeCost", LikeCost },
                { "AccountId", targetId }, { "Count", total }, { "Revision", revision },
                { "LikedByMe", liked }, { "CanLike", available && viewerId != targetId },
                { "CanUnlike", false }, { "AlreadyLiked", desired == true && liked && !changed }, { "Available", available },
                { "Changed", changed }, { "WalletChanged", walletChanged }
            };
            // Repair the public ranking from all committed paid likes.
            if (((Newtonsoft.Json.Linq.JObject)state["Revisions"]).Count > 0 && publish != null)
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

    private async System.Threading.Tasks.Task CompletePending(string viewerId, string targetId,
        Newtonsoft.Json.Linq.JObject state, Newtonsoft.Json.Linq.JObject pending)
    {
        long before = (long)pending["Revision"], current = Revision(state, viewerId);
        bool desired = (bool)pending["Liked"];
        // Discard an unfinished removal from the previous toggle client without altering the vote or wallet.
        if (!desired)
        {
            await WithUser(viewerId, user => ClearPending(user, targetId, before)).ConfigureAwait(false);
            return;
        }
        var voters = (Newtonsoft.Json.Linq.JArray)state["Voters"];
        if (current == before)
        {
            await WithUser(viewerId, user => EnsurePaid(user, targetId)).ConfigureAwait(false);
            if (!Contains(voters, viewerId)) voters.Add(viewerId);
            var counts = (Newtonsoft.Json.Linq.JObject)state["Counts"];
            counts[viewerId] = checked(((long?)counts[viewerId] ?? 0L) + PaymentQuantity(pending));
            ((Newtonsoft.Json.Linq.JObject)state["Revisions"])[viewerId] = checked(before + 1);
            state["Version"] = 4;
            var store = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            await store.SetValue(LedgerBoard, targetId, Total(state), state.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
        }
        else if (current != before + 1 || Contains(voters, viewerId) != desired)
            throw new System.InvalidOperationException("PaymentRecoveryConflict");
        await WithUser(viewerId, user => ClearPending(user, targetId, before)).ConfigureAwait(false);
    }

    private object CashGate(User user)
    {
        // The same bounded lock used by Avatar, MatchEconomy and the other cash spenders.
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }
    private Newtonsoft.Json.Linq.JObject Payments(User user)
    {
        string raw = user.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asStringDef("");
        return raw.Length == 0 ? new Newtonsoft.Json.Linq.JObject() : Newtonsoft.Json.Linq.JObject.Parse(raw);
    }
    private void SavePayments(User user, Newtonsoft.Json.Linq.JObject payments)
    {
        user.ServerFlexData["PalaceLikesSafe"]["PendingJson"].asString = payments.ToString(Newtonsoft.Json.Formatting.None);
    }
    private Newtonsoft.Json.Linq.JObject Pending(User user, string targetId)
    {
        lock (CashGate(user))
        {
            var value = Payments(user)[targetId];
            return value == null ? null : (Newtonsoft.Json.Linq.JObject)value.DeepClone();
        }
    }
    private Newtonsoft.Json.Linq.JObject BeginPayment(User user, string targetId, long revision, bool liked, int quantity)
    {
        if (!liked) throw new System.InvalidOperationException("LikeIsPermanent");
        lock (CashGate(user))
        {
            var payments = Payments(user);
            if (payments[targetId] != null) throw new System.InvalidOperationException("PaymentRecoveryConflict");
            int before = user.ClientFlexData["Resource"]["Cash"].asIntDef(0), cost = checked(quantity * LikeCost);
            if (before < cost) throw new System.InvalidOperationException("InsufficientCash");
            var pending = new Newtonsoft.Json.Linq.JObject {
                { "Revision", revision }, { "Liked", liked }, { "Quantity", quantity }, { "UnitCost", LikeCost }, { "BeforeCash", before },
                { "AfterCash", before - cost }, { "Paid", cost == 0 }
            };
            payments[targetId] = pending; SavePayments(user, payments);
            // Charge under this same wallet lock, before another palace or purchase can consume the balance.
            try { EnsurePaid(user, targetId); }
            catch
            {
                var latest = Payments(user);
                var failed = latest[targetId] as Newtonsoft.Json.Linq.JObject;
                if (failed != null && !(bool)failed["Paid"] && user.ClientFlexData["Resource"]["Cash"].asIntDef(0) == before)
                { latest.Remove(targetId); SavePayments(user, latest); }
                throw;
            }
            return (Newtonsoft.Json.Linq.JObject)pending.DeepClone();
        }
    }
    private bool EnsurePaid(User user, string targetId)
    {
        lock (CashGate(user))
        {
            var payments = Payments(user);
            var pending = payments[targetId] as Newtonsoft.Json.Linq.JObject;
            if (pending == null) throw new System.InvalidOperationException("PaymentRecoveryConflict");
            int cost = PaymentCost(pending);
            if ((bool)pending["Paid"]) return true;
            int before = (int)pending["BeforeCash"], after = (int)pending["AfterCash"];
            int current = user.ClientFlexData["Resource"]["Cash"].asIntDef(0);
            if (current == before)
            {
                var avatar = user.GetEntity("Avatar", "Manager");
                if (avatar == null) throw new System.InvalidOperationException("PaymentUnavailable");
                // Reuse the production debit helper: balance check, Analytics, CashHistory and Resource sync.
                try { avatar.Invoke("DeductCashInternal", new object[] { user, cost, "Palace Like" }); }
                catch
                {
                    if (user.ClientFlexData["Resource"]["Cash"].asIntDef(0) == after)
                    { pending["Paid"] = true; SavePayments(user, payments); }
                    throw;
                }
                if (user.ClientFlexData["Resource"]["Cash"].asIntDef(0) != after)
                    throw new System.InvalidOperationException("PaymentUnavailable");
            }
            else if (current != after) throw new System.InvalidOperationException("PaymentRecoveryConflict");
            pending["Paid"] = true; SavePayments(user, payments);
            return true;
        }
    }
    private int PaymentQuantity(Newtonsoft.Json.Linq.JObject pending)
    {
        // Journals created before quantity selection represent one paid like.
        var value = pending["Quantity"];
        int quantity;
        if (value == null) return 1;
        if (value.Type != Newtonsoft.Json.Linq.JTokenType.Integer || !int.TryParse(value.ToString(), out quantity) ||
            quantity <= 0)
            throw new System.InvalidOperationException("PaymentRecoveryConflict");
        return quantity;
    }
    private int PaymentCost(Newtonsoft.Json.Linq.JObject pending)
    {
        int quantity = PaymentQuantity(pending);
        int before = (int)pending["BeforeCash"], after = (int)pending["AfterCash"];
        if (after < 0 || before <= after) throw new System.InvalidOperationException("PaymentRecoveryConflict");
        int total = before - after;
        if (total % quantity != 0) throw new System.InvalidOperationException("PaymentRecoveryConflict");
        var savedPrice = pending["UnitCost"];
        int unitCost;
        if (savedPrice != null && (savedPrice.Type != Newtonsoft.Json.Linq.JTokenType.Integer ||
            !int.TryParse(savedPrice.ToString(), out unitCost) || unitCost <= 0 || unitCost != total / quantity))
            throw new System.InvalidOperationException("PaymentRecoveryConflict");
        // Legacy journals retain their originally confirmed amount in BeforeCash/AfterCash.
        return total;
    }
    private bool ClearPending(User user, string targetId, long revision)
    {
        lock (CashGate(user))
        {
            var payments = Payments(user);
            var pending = payments[targetId] as Newtonsoft.Json.Linq.JObject;
            if (pending != null && (long)pending["Revision"] == revision)
            { payments.Remove(targetId); SavePayments(user, payments); }
            return true;
        }
    }
    private System.Threading.Tasks.Task<T> WithUser<T>(string accountId, System.Func<User, T> action)
    {
        var completion = new System.Threading.Tasks.TaskCompletionSource<T>();
        try
        {
            UserManager.Get(accountId, user =>
            {
                try
                {
                    if (user == null) throw new System.InvalidOperationException("NotFound");
                    completion.TrySetResult(action(user));
                }
                catch (System.Exception error) { completion.TrySetException(error); }
            });
        }
        catch (System.Exception error) { completion.TrySetException(error); }
        return completion.Task;
    }
    private bool Contains(Newtonsoft.Json.Linq.JArray voters, string accountId)
    {
        foreach (var voter in voters) if ((string)voter == accountId) return true;
        return false;
    }
    private long Revision(Newtonsoft.Json.Linq.JObject state, string accountId) { return (long?)state["Revisions"][accountId] ?? 0L; }
    private long Total(Newtonsoft.Json.Linq.JObject state)
    {
        long total = 0;
        foreach (var count in ((Newtonsoft.Json.Linq.JObject)state["Counts"]).Properties())
            total = checked(total + (long)count.Value);
        return total;
    }
    private Newtonsoft.Json.Linq.JObject ReadState(string raw, out bool migrated)
    {
        migrated = false;
        if (string.IsNullOrEmpty(raw)) return new Newtonsoft.Json.Linq.JObject {
            { "Version", 4 }, { "Voters", new Newtonsoft.Json.Linq.JArray() },
            { "Revisions", new Newtonsoft.Json.Linq.JObject() }, { "Counts", new Newtonsoft.Json.Linq.JObject() }
        };
        var state = Newtonsoft.Json.Linq.JObject.Parse(raw);
        var voters = state["Voters"] as Newtonsoft.Json.Linq.JArray;
        int version = (int?)state["Version"] ?? 0;
        if ((version != 1 && version != 2 && version != 3 && version != 4) || voters == null) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        var unique = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        foreach (var token in voters)
            if (token.Type != Newtonsoft.Json.Linq.JTokenType.String || string.IsNullOrEmpty((string)token) || !unique.Add((string)token))
                throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        if (version == 1)
        {
            var initialRevisions = new Newtonsoft.Json.Linq.JObject();
            foreach (var voter in voters) initialRevisions[(string)voter] = 1L;
            state["Revisions"] = initialRevisions;
        }
        var revisions = state["Revisions"] as Newtonsoft.Json.Linq.JObject;
        if (revisions == null) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        foreach (var item in revisions.Properties())
        {
            long value;
            if (string.IsNullOrEmpty(item.Name) || item.Value.Type != Newtonsoft.Json.Linq.JTokenType.Integer ||
                !long.TryParse(item.Value.ToString(), out value) || value <= 0 || value == long.MaxValue)
                throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        }
        foreach (var voter in voters)
            if (revisions[(string)voter] == null) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        if (version < 3)
        {
            // Restore previously withdrawn votes from their retained history; never charge them again.
            foreach (var item in revisions.Properties())
                if (unique.Add(item.Name)) voters.Add(item.Name);
        }
        else
        {
            foreach (var item in revisions.Properties())
                if (!Contains(voters, item.Name)) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        }
        if (version < 4)
        {
            // Existing permanent votes retain one like each, without another payment.
            var counts = new Newtonsoft.Json.Linq.JObject();
            foreach (var voter in voters) counts[(string)voter] = 1L;
            state["Counts"] = counts;
            state["Version"] = 4;
            migrated = true;
        }
        var savedCounts = state["Counts"] as Newtonsoft.Json.Linq.JObject;
        if (savedCounts == null || savedCounts.Count != voters.Count) throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        foreach (var count in savedCounts.Properties())
        {
            long value;
            if (!unique.Contains(count.Name) ||
                count.Value.Type != Newtonsoft.Json.Linq.JTokenType.Integer ||
                !long.TryParse(count.Value.ToString(), out value) || value <= 0)
                throw new System.InvalidOperationException("InvalidPalaceLikesLedger");
        }
        Total(state);
        return state;
    }
    private void Failure(RPCResponse response, System.Exception error)
    {
        Debug.Log("Palace likes unavailable: " + error.Message);
        string code = error.Message;
        if (code != "InsufficientCash" && code != "PaymentUnavailable" && code != "PaymentRecoveryConflict" && code != "LikeIsPermanent" && code != "PriceChanged" && code != "InvalidRequest") code = "PalaceLikesUnavailable";
        Error(response, code);
    }
    private void Error(RPCResponse response, string code)
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Error" }, { "Code", code } });
    }
}
