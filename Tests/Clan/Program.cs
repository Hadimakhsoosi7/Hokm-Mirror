using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hokm.Clans;

internal static class Program
{
    private static int passed;
    private static void Assert(bool condition, string name)
    { if (!condition) throw new Exception("FAILED: " + name); passed++; Console.WriteLine("PASS: " + name); }

    private static async Task Main()
    {
        TestCache(); TestPermissions(); TestMessaging();
        await TestPrivateRequests(); await TestRequests(); await TestTransitions(); await TestClanReport(); await TestSearchTrophies();
        Console.WriteLine("All " + passed + " clan checks passed.");
    }
    private static ClanMessage Message(string id, int seconds = 0, string sender = "other") =>
        new ClanMessage { Id = id, Body = "hello", SenderId = sender, SentAt = new DateTime(2026, 10, 1).AddSeconds(seconds) };
    private static void TestCache()
    {
        var cache = new ClanMessageCache(2);
        Assert(cache.Upsert(Message("a", 2)), "first message added");
        Assert(!cache.Upsert(Message("a", 2)), "duplicate ID upserts instead of duplicating");
        cache.Upsert(Message("b", 1)); cache.Upsert(Message("c", 3));
        Assert(cache.Items.Count == 2 && cache.Items[0].Id == "a", "bounded cache evicts oldest by time");
        Assert(cache.Remove("a") && !cache.Remove("a"), "deletion is idempotent");
        Assert(!cache.Upsert(new ClanMessage()), "messages without IDs are rejected");
        cache.Clear(); Assert(cache.Items.Count == 0, "cache clears on identity change");
    }
    private static void TestPermissions()
    {
        Assert(!ClanPermissions.CanChat(ClanRole.Pending), "pending membership cannot send");
        Assert(ClanPermissions.CanChat(ClanRole.Member), "active members can send");
        Assert(!ClanPermissions.CanModerate(ClanRole.Admin, ClanRole.Owner), "admin cannot moderate owner");
        Assert(!ClanPermissions.CanModerate(ClanRole.Admin, ClanRole.Admin), "admin cannot moderate peers");
        Assert(ClanPermissions.CanModerate(ClanRole.Owner, ClanRole.Admin), "owner can moderate admin");
        Assert(!ClanPermissions.CanAssign(ClanRole.Admin, ClanRole.Member, ClanRole.Admin), "admin cannot promote another admin");
        Assert(ClanPermissions.CanAssign(ClanRole.Admin, ClanRole.Pending, ClanRole.Member), "admin may approve pending member");
        Assert(ClanPermissions.CanAssign(ClanRole.Owner, ClanRole.Member, ClanRole.Owner), "owner can transfer ownership to an active member");
        Assert(!ClanPermissions.CanAssign(ClanRole.Owner, ClanRole.Pending, ClanRole.Owner), "ownership cannot transfer to a pending member");
    }
    private static void TestMessaging()
    {
        var gateway = new FakeGateway(); var reads = new FakeReadStore();
        using (var service = new ClanService(gateway, reads))
        {
            Assert(!service.Send(" "), "blank messages rejected");
            Assert(!service.Send(new string('x', 201)), "oversized messages rejected");
            Assert(service.Send("سلام"), "valid Persian message queued");
            Assert(service.Outgoing.Count == 1 && service.Outgoing[0].Delivery == ClanDelivery.Pending, "send waits for echo");
            Assert(!service.Send("second"), "pending send blocks accidental duplicate sends");
            var echo = Message("server-id", 1, "me"); echo.ClientId = gateway.LastClientId; echo.Body = "سلام";
            gateway.Add(echo);
            Assert(service.Outgoing.Count == 0 && service.Messages.Count == 1, "nonce echo confirms send");
            gateway.Add(echo);
            Assert(service.Messages.Count == 1, "duplicate server echo does not duplicate bubble");
            var edited = Message("server-id", 1, "me"); edited.Body = "edited";
            gateway.Edit(edited);
            Assert(service.Messages.Count == 1 && service.Messages[0].Body == "edited", "message edits update the existing row");
            gateway.Add(Message("incoming", 2));
            Assert(service.UnreadCount == 1, "other member's message becomes unread");
            service.SetVisible(true);
            Assert(service.UnreadCount == 0 && reads.Values.Count == 1, "opening chat persists scoped read marker");
            service.SetVisible(false); gateway.Add(Message("incoming2", 3));
            Assert(service.UnreadCount == 1, "hidden chat increments unread");
            gateway.Remove("incoming2");
            Assert(service.UnreadCount == 0, "removed messages leave unread count");
            gateway.Type("other", "دوست"); Assert(service.TypingText == "دوست", "typing indicator received");
            service.Tick(DateTime.UtcNow.AddSeconds(5)); Assert(service.TypingText == "", "typing indicator expires");
            gateway.Online = false; gateway.Change();
            Assert(!service.CanChat && !service.Send("offline"), "offline send disabled");
        }
        var timeoutGateway = new FakeGateway();
        using (var service = new ClanService(timeoutGateway, new FakeReadStore()))
        {
            service.Send("unconfirmed"); service.Tick(DateTime.UtcNow.AddSeconds(13));
            Assert(service.Outgoing[0].Delivery == ClanDelivery.Unknown, "unconfirmed send becomes unknown instead of failed");
            Assert(timeoutGateway.Sends == 1, "unknown send is never retried automatically");
            var echo = Message("late", 1, "me"); echo.ClientId = timeoutGateway.LastClientId;
            timeoutGateway.Add(echo); Assert(service.Outgoing.Count == 0, "late nonce echo resolves unknown send");
        }
        Assert(gateway.Disposed, "gateway subscriptions disposed with service");
    }
    private static async Task TestPrivateRequests()
    {
        var clan = new ClanSummary { Visibility = ClanVisibility.Private, Capacity = 50, MemberCount = 49, MinimumScore = 100 };
        Assert(ClanPermissions.CanRequestJoin(clan, false, false, 100), "eligible player may request private clan membership");
        Assert(!ClanPermissions.CanRequestJoin(clan, true, false, 100), "existing membership hides joining");
        Assert(!ClanPermissions.CanRequestJoin(clan, false, true, 100), "blocked or pending player cannot join again");
        Assert(!ClanPermissions.CanRequestJoin(clan, false, false, 99), "minimum trophies gate joining");
        clan.MemberCount = 50;
        Assert(!ClanPermissions.CanRequestJoin(clan, false, false, 100), "full private clan hides joining");
        clan.MemberCount = 49; clan.Visibility = ClanVisibility.Closed;
        Assert(!ClanPermissions.CanRequestJoin(clan, false, false, 100), "closed clan hides joining");
        clan.Visibility = ClanVisibility.Public;
        Assert(ClanPermissions.CanRequestJoin(clan, false, false, 100), "public clan still permits joining");
        foreach (var role in new[] { ClanRole.Owner, ClanRole.Admin, ClanRole.Member })
        {
            var gateway = new FakeGateway(); gateway.Data.Members[0].Role = role;
            gateway.Data.Members.Add(new ClanMember { Id = "pending", Role = ClanRole.Pending });
            gateway.Data.Clan.Capacity = 2; gateway.Data.Clan.MemberCount = 2;
            using (var service = new ClanService(gateway, new FakeReadStore()))
            {
                await service.Execute(new ClanCommand { Operation = ClanOperation.ChangeRole, TargetId = "pending", Role = ClanRole.Member });
                Assert(gateway.Executions == 0, "pending approval rejected while clan full: " + role);
                gateway.Data.Clan.MemberCount = 1;
                await service.Execute(new ClanCommand { Operation = ClanOperation.ChangeRole, TargetId = "pending", Role = ClanRole.Member });
                int allowed = role == ClanRole.Member ? 0 : 1;
                Assert(gateway.Executions == allowed, "pending approval respects manager role: " + role);
                await service.Execute(new ClanCommand { Operation = ClanOperation.Kick, TargetId = "pending" });
                Assert(gateway.Executions == allowed * 2, "pending rejection respects manager role: " + role);
            }
        }
    }

    private static async Task TestRequests()
    {
        var gateway = new FakeGateway();
        using (var service = new ClanService(gateway, new FakeReadStore()))
        {
            await service.Execute(new ClanCommand { Operation = ClanOperation.ChangeRole, TargetId = "owner", Role = ClanRole.Member });
            Assert(gateway.Executions == 0, "member role escalation rejected before transport");
            await service.Execute(new ClanCommand { Operation = ClanOperation.DeleteMessage, TargetId = "missing" });
            Assert(gateway.Executions == 0, "missing message deletion rejected");
            await service.Execute(new ClanCommand { Operation = ClanOperation.Leave });
            Assert(gateway.Executions == 1, "regular member can request leave");
            await service.Search("name", 1);
            Assert(!service.Busy && service.SearchResults.Count == 1, "search result applied and busy released");
            gateway.FailSearch = true; await service.Search("name", 1);
            Assert(!service.Busy && service.Notice == "test error", "transport errors surfaced");
            gateway.ThrowSearch = true; await service.Search("name", 1);
            Assert(!service.Busy && service.Notice.Length > 0, "unexpected request exception releases busy");
        }
        var owner = new FakeGateway(); owner.Data.Members[0].Role = ClanRole.Owner;
        using (var service = new ClanService(owner, new FakeReadStore()))
        {
            await service.Execute(new ClanCommand { Operation = ClanOperation.Settings, Name = "ok", MinimumScore = double.NaN });
            Assert(owner.Executions == 0, "NaN score rejected");
            await service.Execute(new ClanCommand { Operation = ClanOperation.Create, Name = "clan" });
            Assert(owner.Executions == 0, "cannot create while already in clan");
        }
    }
    private static async Task TestTransitions()
    {
        var gateway = new FakeGateway { DelaySearch = true };
        using (var service = new ClanService(gateway, new FakeReadStore()))
        {
            var search = service.Search("old account", 1);
            Assert(service.Busy, "request holds busy flag");
            gateway.AccountId = "new-user"; gateway.Change();
            gateway.SearchCompletion.TrySetResult(ClanResult<List<ClanSummary>>.Ok(new List<ClanSummary> { new ClanSummary { Id = "stale" } }));
            await search;
            Assert(service.SearchResults.Count == 0 && !service.Busy, "late result from previous account discarded");
        }
        var detailsGateway = new FakeGateway { DelayDetails = true };
        using (var service = new ClanService(detailsGateway, new FakeReadStore()))
        {
            var refresh = service.RefreshDetails();
            detailsGateway.Data = FakeGateway.Snapshot("clan-two"); detailsGateway.Change();
            detailsGateway.DetailsCompletion.TrySetResult(ClanResult<ClanSnapshot>.Ok(FakeGateway.Snapshot("old-clan")));
            await refresh;
            Assert(service.Snapshot.Clan.Id == "clan-two", "old details cannot overwrite a different clan");
        }
        var reconnect = new FakeGateway(); var reads = new FakeReadStore();
        using (var service = new ClanService(reconnect, reads))
        {
            reconnect.Add(Message("old", 1)); service.SetVisible(true); service.SetVisible(false);
            reconnect.Online = false; reconnect.Change(); reconnect.Online = true; reconnect.Change();
            Assert(service.UnreadCount == 0 && service.Messages.Count == 1, "reconnect retains read watermark without duplicate messages");
            reconnect.Data = FakeGateway.Snapshot("next-clan"); reconnect.Change();
            Assert(service.Messages.Count == 0 && service.Outgoing.Count == 0, "clan change clears previous chat and drafts");
            reconnect.Data = new ClanSnapshot(); reconnect.Change();
            Assert(!service.Snapshot.Exists && !service.CanChat, "membership removal closes chat permissions");
        }
        var disposeGateway = new FakeGateway { DelaySearch = true };
        var historyGateway = new FakeGateway();
        using (var service = new ClanService(historyGateway, new FakeReadStore()))
        {
            service.Send("accepted before disconnect");
            historyGateway.Online = false; historyGateway.Change();
            var echo = Message("history-echo", 1, "me"); echo.ClientId = historyGateway.LastClientId;
            historyGateway.Data.Messages.Add(echo);
            historyGateway.Online = true; historyGateway.Change();
            Assert(service.Outgoing.Count == 0, "initial history after reconnect confirms matching outgoing draft");
            Assert(service.Notice == "", "reconnect clears stale request status");
        }
        var disposed = new ClanService(disposeGateway, new FakeReadStore());
        var pending = disposed.Search("pending", 1); disposed.Dispose();
        disposeGateway.SearchCompletion.TrySetResult(ClanResult<List<ClanSummary>>.Ok(new List<ClanSummary>()));
        await pending;
        Assert(disposeGateway.Disposed, "disposing in-flight work cancels cleanly");
    }

    private static async Task TestClanReport()
    {
        var gateway = new FakeGateway { Data = new ClanSnapshot() };
        using (var service = new ClanService(gateway, new FakeReadStore()))
        {
            await service.Execute(new ClanCommand { Operation = ClanOperation.Create, Name = "valid", EmblemIndex = 9 });
            Assert(gateway.Executions == 0, "invalid emblem rejected before transport");
            await service.Execute(new ClanCommand { Operation = ClanOperation.ReportClan, TargetId = "other", Reason = "" });
            Assert(gateway.Executions == 0, "clan report requires a reason");
            await service.Execute(new ClanCommand { Operation = ClanOperation.ReportClan, TargetId = "", Reason = "spam" });
            Assert(gateway.Executions == 0, "clan report requires a target");
            await service.Execute(new ClanCommand { Operation = ClanOperation.ReportClan, TargetId = "other", Reason = "spam" });
            Assert(gateway.Executions == 1 && !service.Snapshot.Exists, "nonmember can report previewed clan");
        }
    }

    private static async Task TestSearchTrophies()
    {
        var gateway = new FakeGateway { DelayDetails = true };
        using (var service = new ClanService(gateway, new FakeReadStore()))
        {
            var ready = new TaskCompletionSource<bool>();
            service.Changed += () => { if (service.SearchResults.Count > 0 && !service.SearchResults[0].ScorePending) ready.TrySetResult(true); };
            await service.Search("clan", 1);
            Assert(service.SearchResults.Count == 1 && !service.Busy && service.SearchResults[0].ScorePending, "discovery appears before slow trophy details and releases busy");
            var details = FakeGateway.Snapshot("result"); details.Clan.TotalScore = 9324;
            gateway.DetailsCompletion.SetResult(ClanResult<ClanSnapshot>.Ok(details));
            Assert(await Task.WhenAny(ready.Task, Task.Delay(2000)) == ready.Task, "trophy completion notifies the view");
            Assert(service.SearchResults[0].TotalScore == 9324 && !service.SearchResults[0].ScoreUnavailable, "search receives actual detailed trophy total");
        }
        var failed = new FakeGateway { DelayDetails = true };
        using (var service = new ClanService(failed, new FakeReadStore()))
        {
            var ready = new TaskCompletionSource<bool>();
            service.Changed += () => { if (service.SearchResults.Count > 0 && service.SearchResults[0].ScoreUnavailable) ready.TrySetResult(true); };
            await service.Search("clan", 1);
            failed.DetailsCompletion.SetResult(ClanResult<ClanSnapshot>.Fail("timeout"));
            Assert(await Task.WhenAny(ready.Task, Task.Delay(2000)) == ready.Task && service.SearchResults.Count == 1,
                "failed trophy lookup preserves discovery and marks score unavailable");
        }
    }

    private sealed class FakeReadStore : IClanReadStore
    {
        public readonly Dictionary<string, long> Values = new Dictionary<string, long>();
        private static string Key(string account, string clan) => account + ":" + clan;
        public long Load(string account, string clan) => Values.TryGetValue(Key(account, clan), out long ticks) ? ticks : 0;
        public void Save(string account, string clan, long ticks) => Values[Key(account, clan)] = ticks;
    }
    private sealed class FakeGateway : IClanGateway
    {
        public string AccountId { get; set; } = "me";
        public bool Online { get; set; } = true;
        public ClanSnapshot Data = Snapshot("clan-one");
        public bool Disposed, FailSearch, ThrowSearch, DelaySearch, DelayDetails;
        public int Sends, Executions;
        public string LastClientId;
        public readonly TaskCompletionSource<ClanResult<List<ClanSummary>>> SearchCompletion = new TaskCompletionSource<ClanResult<List<ClanSummary>>>();
        public readonly TaskCompletionSource<ClanResult<ClanSnapshot>> DetailsCompletion = new TaskCompletionSource<ClanResult<ClanSnapshot>>();
        public event Action StateChanged;
        public event Action<ClanMessage> MessageAdded;
        public event Action<ClanMessage> MessageEdited;
        public event Action<string> MessageRemoved;
        public event Action<string, string> Typing;
        public static ClanSnapshot Snapshot(string id)
        {
            var snapshot = new ClanSnapshot { Clan = new ClanSummary { Id = id, Name = "Clan" } };
            snapshot.Members.Add(new ClanMember { Id = "me", Name = "Me", Role = ClanRole.Member });
            snapshot.Members.Add(new ClanMember { Id = "owner", Name = "Owner", Role = ClanRole.Owner });
            return snapshot;
        }
        public ClanSnapshot Capture()
        {
            var copy = new ClanSnapshot { Clan = Data.Clan };
            copy.Members.AddRange(Data.Members); copy.Messages.AddRange(Data.Messages); return copy;
        }
        public void Change() => StateChanged?.Invoke();
        public void Add(ClanMessage message) { Data.Messages.Add(message); MessageAdded?.Invoke(message); }
        public void Remove(string id) { Data.Messages.RemoveAll(x => x.Id == id); MessageRemoved?.Invoke(id); }
        public void Edit(ClanMessage message) { Data.Messages.RemoveAll(x => x.Id == message.Id); Data.Messages.Add(message); MessageEdited?.Invoke(message); }
        public void Type(string id, string name) => Typing?.Invoke(id, name);
        public Task<ClanResult<List<ClanSummary>>> Search(string text, int page, CancellationToken cancellation)
        {
            if (ThrowSearch) throw new Exception("simulated failure");
            if (DelaySearch) return SearchCompletion.Task;
            return Task.FromResult(FailSearch ? ClanResult<List<ClanSummary>>.Fail("test error") :
                ClanResult<List<ClanSummary>>.Ok(new List<ClanSummary> { new ClanSummary { Id = "result" } }));
        }
        public Task<ClanResult<ClanSnapshot>> Details(string id, CancellationToken cancellation) => DelayDetails
            ? DetailsCompletion.Task : Task.FromResult(ClanResult<ClanSnapshot>.Ok(Capture()));
        public Task<ClanResult<bool>> Execute(ClanCommand command, CancellationToken cancellation)
        { Executions++; return Task.FromResult(ClanResult<bool>.Ok(true)); }
        public void Send(string text, string clientId) { Sends++; LastClientId = clientId; }
        public void SendTyping() { }
        public void Dispose() { Disposed = true; }
    }
}
