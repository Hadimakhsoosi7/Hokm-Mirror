using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Hokm.Clans
{
    public sealed class ClanService : IDisposable
    {
        private readonly IClanGateway gateway;
        private readonly IClanReadStore readStore;
        private readonly ClanMessageCache messages = new ClanMessageCache(200);
        private readonly List<ClanMessage> outgoing = new List<ClanMessage>();
        private readonly Dictionary<string, DateTime> typing = new Dictionary<string, DateTime>();
        private readonly List<string> expiredTyping = new List<string>();
        private CancellationTokenSource session = new CancellationTokenSource();
        private CancellationTokenSource searchScores;
        private string accountId, clanId;
        private bool online, disposed, visible;
        private int sessionVersion, clanVersion;
        private long readTicks;
        private DateTime nextSend, nextTyping;
        public ClanSnapshot Snapshot { get; private set; } = new ClanSnapshot();
        public IReadOnlyList<ClanMessage> Messages => messages.Items;
        public IReadOnlyList<ClanMessage> Outgoing => outgoing.AsReadOnly();
        public IReadOnlyList<ClanSummary> SearchResults { get; private set; } = new List<ClanSummary>();
        public ClanSnapshot Preview { get; private set; }
        public string AccountId => accountId;
        public bool Online => online;
        public bool Busy { get; private set; }
        public int SearchPage { get; private set; } = 1;
        public string Notice { get; private set; } = "";
        public bool Visible => visible;
        public ClanRole Role => Snapshot.Members.FirstOrDefault(x => x.Id == accountId)?.Role ?? ClanRole.Exited;
        public bool CanChat => ClanAccessClient.Allowed && online && Snapshot.Exists && ClanPermissions.CanChat(Role);
        public int UnreadCount => messages.Items.Count(x => x.SenderId != accountId && !x.System && x.SentAt.Ticks > readTicks);
        public string TypingText => string.Join("، ", typing.Keys);
        public event Action Changed;
        public event Action<string> DraftAccepted;
        public event Action<ClanOperation> OperationSucceeded;

        public ClanService(IClanGateway gateway, IClanReadStore readStore)
        {
            this.gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            this.readStore = readStore ?? throw new ArgumentNullException(nameof(readStore));
            gateway.StateChanged += Synchronize;
            gateway.MessageAdded += Received;
            gateway.MessageEdited += Edited;
            gateway.MessageRemoved += Removed;
            gateway.Typing += IsTyping;
            Synchronize();
        }

        public void Synchronize()
        {
            if (disposed) return;
            bool newOnline = gateway.Online;
            string newAccount = gateway.AccountId;
            if (newAccount != accountId || newOnline != online)
            {
                session.Cancel(); session.Dispose(); session = new CancellationTokenSource(); sessionVersion++;
                Busy = false;
                foreach (var draft in outgoing) draft.Delivery = ClanDelivery.Unknown;
                if (newAccount != accountId)
                {
                    clanId = null; messages.Clear(); outgoing.Clear(); typing.Clear();
                    Snapshot = new ClanSnapshot(); SearchResults = new List<ClanSummary>(); Preview = null;
                    Notice = ""; readTicks = 0; nextSend = default; nextTyping = default;
                }
                accountId = newAccount; online = newOnline;
                Notice = online ? "" : "برای انجام عملیات، دوباره به سرور متصل شوید.";
            }
            if (!online) { Emit(); return; }
            ClanSnapshot current = gateway.Capture();
            string nextClanId = current.Clan?.Id;
            if (nextClanId != clanId)
            {
                clanVersion++; clanId = nextClanId; messages.Clear(); outgoing.Clear(); typing.Clear(); Preview = null;
                readTicks = string.IsNullOrEmpty(clanId) ? 0 : readStore.Load(accountId, clanId);
            }
            // Keep details-only fields until a fresh details request replaces them.
            if (current.Exists && Snapshot.Clan?.Id == current.Clan.Id)
            {
                current.Clan.Capacity = Snapshot.Clan.Capacity;
                current.Blocked.AddRange(Snapshot.Blocked);
            }
            Snapshot = current;
            PlayerEngagementAnalytics.Social("has_clan", current.Exists);
            foreach (var message in current.Messages) { messages.Upsert(message); ResolveDraft(message); }
            // Preserve deletions even when reconnect replaces all SDK instances.
            var ids = new HashSet<string>(current.Messages.Select(x => x.Id));
            foreach (var message in messages.Items.ToArray())
                if (!ids.Contains(message.Id) && !IsShadow(message)) messages.Remove(message.Id);
            if (!string.IsNullOrEmpty(clanId))
                foreach (var entry in ChatShadowBan.Get(ShadowRoom(clanId)))
                    messages.Upsert(ShadowMessage(entry));
            if (visible) MarkRead(false);
            Emit();
        }

        public void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value; if (visible) MarkRead(false); Emit();
        }
        private void MarkRead(bool emit)
        {
            if (!Snapshot.Exists || messages.Items.Count == 0) return;
            long latest = messages.Items.Max(x => x.SentAt.Ticks);
            if (latest > readTicks) { readTicks = latest; readStore.Save(accountId, clanId, readTicks); }
            if (emit) Emit();
        }
        private void Received(ClanMessage message)
        {
            if (disposed || !online || !Snapshot.Exists) return;
            bool added = messages.Upsert(message);
            ResolveDraft(message);
            if (visible && added) MarkRead(false);
            Emit();
        }
        private void ResolveDraft(ClanMessage message)
        {
            if (!string.IsNullOrEmpty(message.ClientId) && message.SenderId == accountId)
            {
                var draft = outgoing.FirstOrDefault(x => x.ClientId == message.ClientId);
                if (draft != null) { outgoing.Remove(draft); DraftAccepted?.Invoke(draft.ClientId); }
            }
        }
        private void Edited(ClanMessage message) { if (!disposed && online) { messages.Upsert(message); Emit(); } }
        private void Removed(string id) { if (messages.Remove(id)) Emit(); }
        private void IsTyping(string id, string name)
        {
            if (id == accountId || !CanChat) return;
            typing[name ?? "عضو اتحاد"] = DateTime.UtcNow.AddSeconds(4); Emit();
        }
        private string lastGiftData = "";
        private DateTime nextGiftPoll;
        public void Tick(DateTime now)
        {
            if (disposed) return;
            // The SDK applies clan flex data updates without raising a change event.
            if (now >= nextGiftPoll && gateway is IClanGiftFeed giftFeed)
            {
                nextGiftPoll = now.AddSeconds(1);
                string giftData = giftFeed.GoldenPassGiftData;
                if (giftData != lastGiftData)
                {
                    lastGiftData = giftData;
                    Synchronize();
                }
            }
            bool changed = false;
            if (typing.Count > 0)
            {
                foreach (var pair in typing)
                    if (pair.Value <= now) expiredTyping.Add(pair.Key);
                foreach (var name in expiredTyping) typing.Remove(name);
                changed = expiredTyping.Count > 0;
                expiredTyping.Clear();
            }
            // The server silently drops a swear message and then starts the shadow ban:
            // show the pending draft as sent instead of "delivery unknown".
            if (outgoing.Count > 0 && ChatShadowBan.IsActive)
                foreach (var draft in outgoing.Where(x => x.Delivery == ClanDelivery.Pending).ToArray())
                {
                    outgoing.Remove(draft);
                    DraftAccepted?.Invoke(draft.ClientId);
                    if (!string.IsNullOrEmpty(clanId)) AddShadow(draft.Body, draft.Type);
                    changed = true;
                }
            foreach (var draft in outgoing)
                if (draft.Delivery == ClanDelivery.Pending && now - draft.SentAt >= TimeSpan.FromSeconds(12))
                { draft.Delivery = ClanDelivery.Unknown; Notice = "وضعیت ارسال نامشخص است؛ پیش از ارسال دوباره چت را بررسی کنید."; changed = true; }
            if (changed) Emit();
        }
        public bool Send(string text)
        {
            text = (text ?? "").Trim();
            if (!CanChat) return Fail("برای ارسال پیام باید عضو فعال اتحاد و متصل به سرور باشید.");
            if (text.Length == 0 || text.Length > 200) return Fail("پیام باید بین ۱ تا ۲۰۰ کاراکتر باشد.");
            if (DateTime.UtcNow < nextSend || outgoing.Any(x => x.Delivery == ClanDelivery.Pending))
                return Fail("لطفاً کمی برای ارسال پیام قبلی صبر کنید.");
            if (ChatShadowBan.IsActive)
            {
                // Shadow ban: only the sender sees the message; nothing goes to the server.
                var style = new ClanMessage();
                if (gateway is IClanLocalMessageAppearance look) look.ApplyLocalAppearance(style);
                AddShadow(text, style.Type);
                nextSend = DateTime.UtcNow.AddSeconds(1);
                Notice = ""; Emit(); return true;
            }
            string id = Guid.NewGuid().ToString("N");
            var draft = new ClanMessage { Id = "local:" + id, ClientId = id, Body = text,
                SenderId = accountId, SentAt = DateTime.UtcNow, Delivery = ClanDelivery.Pending };
            var sender = Snapshot.Members.FirstOrDefault(member => member.Id == accountId);
            draft.SenderName = sender?.Name;
            draft.Avatar = sender?.Avatar;
            if (gateway is IClanLocalMessageAppearance appearance) appearance.ApplyLocalAppearance(draft);
            outgoing.Add(draft);
            if (outgoing.Count > 20) outgoing.RemoveAt(0);
            nextSend = DateTime.UtcNow.AddSeconds(1);
            try { gateway.Send(text, id); Notice = ""; Emit(); return true; }
            catch (Exception) { outgoing.Remove(draft); return Fail("ارسال پیام ممکن نشد؛ متن حفظ شده است."); }
        }
        private static string ShadowRoom(string clan) => "clan:" + clan;
        private static bool IsShadow(ClanMessage message) => message.Id != null && message.Id.StartsWith("shadow_", StringComparison.Ordinal);
        private void AddShadow(string body, string type)
        {
            var entry = ChatShadowBan.Remember(ShadowRoom(clanId), type, body);
            messages.Upsert(ShadowMessage(entry));
            if (visible) MarkRead(false);
        }
        private ClanMessage ShadowMessage(ChatShadowBan.Entry entry)
        {
            var sender = Snapshot.Members.FirstOrDefault(member => member.Id == accountId);
            return new ClanMessage { Id = entry.Id, ClientId = "", Body = entry.Body, Type = entry.Type,
                SenderId = accountId, SenderName = sender?.Name, Avatar = sender?.Avatar,
                SentAt = entry.SentUtc, Delivery = ClanDelivery.Confirmed };
        }
        public void DismissDraft(string id) { outgoing.RemoveAll(x => x.Id == id && x.Delivery == ClanDelivery.Unknown); Emit(); }
        public void SendTyping()
        {
            if (!CanChat || DateTime.UtcNow < nextTyping) return;
            nextTyping = DateTime.UtcNow.AddSeconds(3);
            try { gateway.SendTyping(); } catch (Exception) { /* Typing is best effort. */ }
        }

        public async Task Search(string text, int page)
        {
            await Run(async cancellation =>
            {
                var result = await gateway.Search((text ?? "").Trim(), Math.Max(1, page), cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (!result.Success) return result.Error;
                SearchResults = result.Value; SearchPage = Math.Max(1, page); Preview = null;
                searchScores?.Cancel();
                foreach (var clan in result.Value) clan.ScorePending = true;
                var scores = searchScores = CancellationTokenSource.CreateLinkedTokenSource(session.Token);
                _ = RefreshSearchScores(result.Value, sessionVersion, scores);
                return result.Value.Count == 0 ? "اتحادی پیدا نشد." : "";
            });
        }
        private async Task RefreshSearchScores(IReadOnlyList<ClanSummary> results, int version, CancellationTokenSource scores)
        {
            try
            {
                for (int offset = 0; offset < results.Count; offset += 4)
                {
                    scores.Token.ThrowIfCancellationRequested();
                    await Task.WhenAll(results.Skip(offset).Take(4).Select(async clan =>
                    {
                        double? trophy = null;
                        try
                        {
                            if (Snapshot.Clan?.Id == clan.Id && Snapshot.Clan.TotalScore > 0) trophy = Snapshot.Clan.TotalScore;
                            else
                            {
                                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(scores.Token))
                                {
                                    timeout.CancelAfter(TimeSpan.FromSeconds(15));
                                    var details = await gateway.Details(clan.Id, timeout.Token);
                                    if (details.Success && details.Value.Clan?.Id == clan.Id) trophy = details.Value.Clan.TotalScore;
                                }
                            }
                        }
                        catch (Exception) { /* An unavailable score must not discard the discovery list. */ }
                        if (disposed || version != sessionVersion || scores.IsCancellationRequested) return;
                        clan.ScorePending = false; clan.ScoreUnavailable = !trophy.HasValue;
                        if (trophy.HasValue) clan.TotalScore = trophy.Value;
                        Emit();
                    }));
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (searchScores == scores) searchScores = null;
                scores.Dispose();
            }
        }
        public async Task ShowDetails(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            await Run(async cancellation =>
            {
                var result = await gateway.Details(id, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (!result.Success) return result.Error;
                Preview = result.Value; return "";
            });
        }
        public async Task RefreshDetails()
        {
            if (!Snapshot.Exists || !online || Busy) return;
            int capturedClan = clanVersion; string id = clanId;
            await Run(async cancellation =>
            {
                var result = await gateway.Details(id, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (capturedClan != clanVersion) return "";
                if (!result.Success) return result.Error;
                // ClanDetails may omit the pending applicant. Keep the SDK's
                // current membership instead of treating that omission as leaving.
                var membership = gateway.Capture();
                var self = membership.Clan?.Id == id
                    ? membership.Members.FirstOrDefault(x => x.Id == accountId) : null;
                if (self != null && !result.Value.Members.Any(x => x.Id == accountId))
                    result.Value.Members.Add(self);
                Snapshot.Clan = result.Value.Clan;
                Snapshot.Members.Clear(); Snapshot.Members.AddRange(result.Value.Members);
                Snapshot.Blocked.Clear(); Snapshot.Blocked.AddRange(result.Value.Blocked);
                return "";
            }, false);
        }
        public async Task Execute(ClanCommand command)
        {
            string invalid = Validate(command);
            if (invalid != null) { Fail(invalid); return; }
            int capturedClan = clanVersion;
            await Run(async cancellation =>
            {
                if (command.Operation == ClanOperation.Join)
                {
                    var destination = await gateway.Details(command.TargetId, cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (!destination.Success) return destination.Error;
                    if (destination.Value.Blocked.Any(x => x.Id == accountId))
                        return "شما در لیست سیاه این اتحاد هستید و اجازهٔ ورود یا درخواست عضویت ندارید.";
                    if (ProgressManager.Trophy < destination.Value.Clan.MinimumScore)
                        return "کاپ کافی برای پیوستن به این اتحاد ندارید.";
                }
                var result = await gateway.Execute(command, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (!result.Success) return result.Error;
                AnalyticsManager.Track("clan_action", new { action = command.Operation.ToString() });
                if (capturedClan != clanVersion && command.Operation != ClanOperation.Create && command.Operation != ClanOperation.Join)
                    return "درخواست انجام شد؛ عضویت اتحاد تغییر کرده است.";
                if (command.Operation == ClanOperation.Block)
                {
                    var details = await gateway.Details(clanId, cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (capturedClan != clanVersion) return "عضویت اتحاد تغییر کرده است.";
                    if (!details.Success) return "کاربر مسدود شد؛ بررسی خروج او از اتحاد انجام نشد. " + details.Error;
                    if (details.Value.Members.Any(x => x.Id == command.TargetId && x.Role != ClanRole.Exited))
                    {
                        var removal = await gateway.Execute(new ClanCommand { Operation = ClanOperation.Kick,
                            TargetId = command.TargetId }, cancellation);
                        if (!removal.Success) return "کاربر مسدود شد، اما اخراج انجام نشد: " + removal.Error;
                    }
                }
                if (command.Operation == ClanOperation.DeleteMessage) messages.Remove(command.TargetId);
                Synchronize();
                OperationSucceeded?.Invoke(command.Operation);
                return (command.Operation == ClanOperation.ReportMessage || command.Operation == ClanOperation.ReportClan) ? "گزارش ثبت شد." : "";
            });
        }

        private string Validate(ClanCommand command)
        {
            if (command == null) return "عملیات نامعتبر است.";
            if (command.Operation == ClanOperation.Create || command.Operation == ClanOperation.Settings)
            {
                if (command.EmblemIndex.HasValue && (command.EmblemIndex < 0 || command.EmblemIndex > 5)) return "نماد اتحاد نامعتبر است.";
                command.Name = (command.Name ?? "").Trim();
                if (command.Name.Length < 2 || command.Name.Length > 32) return "نام اتحاد باید بین ۲ تا ۳۲ کاراکتر باشد.";
                if ((command.Description ?? "").Length > 300) return "توضیحات حداکثر ۳۰۰ کاراکتر است.";
                if (double.IsNaN(command.MinimumScore) || double.IsInfinity(command.MinimumScore) || command.MinimumScore < 0)
                    return "حداقل امتیاز نامعتبر است.";
            }
            if (command.Operation == ClanOperation.Create || command.Operation == ClanOperation.Join)
            {
                if (command.Operation == ClanOperation.Join && Preview?.Clan?.Id == command.TargetId &&
                    Preview.Blocked.Any(x => x.Id == accountId))
                    return "شما در لیست سیاه این اتحاد هستید و اجازهٔ ورود یا درخواست عضویت ندارید.";
                return Snapshot.Exists ? "ابتدا از اتحاد فعلی خارج شوید." : null;
            }
            if (command.Operation == ClanOperation.ReportClan)
                return string.IsNullOrWhiteSpace(command.TargetId) || string.IsNullOrWhiteSpace(command.Reason) ? "اتحاد و دلیل گزارش را مشخص کنید." : null;
            if (!Snapshot.Exists) return "عضو اتحاد نیستید.";
            if (command.Operation == ClanOperation.Leave) return null;
            if (command.Operation == ClanOperation.ReportMessage) return string.IsNullOrWhiteSpace(command.Reason) ? "دلیل گزارش را بنویسید." : null;
            if (command.Operation == ClanOperation.Settings || command.Operation == ClanOperation.Unblock)
                return ClanPermissions.CanManage(Role) ? null : "اجازهٔ این عملیات را ندارید.";
            if (command.Operation == ClanOperation.DeleteMessage)
            {
                var message = messages.Items.FirstOrDefault(x => x.Id == command.TargetId);
                return message != null && (message.SenderId == accountId || ClanPermissions.CanManage(Role))
                    ? null : "اجازهٔ حذف این پیام را ندارید.";
            }
            var target = Snapshot.Members.FirstOrDefault(x => x.Id == command.TargetId);
            if (target == null || target.Id == accountId) return "عضو موردنظر قابل مدیریت نیست.";
            if (command.Operation == ClanOperation.Kick || command.Operation == ClanOperation.Block)
                return ClanPermissions.CanManage(Role) ? null : "اجازهٔ مدیریت این عضو را ندارید.";
            if (command.Operation == ClanOperation.ChangeRole && target.Role == ClanRole.Pending &&
                command.Role == ClanRole.Member && Snapshot.Clan.Capacity > 0 && Snapshot.Clan.MemberCount >= Snapshot.Clan.Capacity)
                return "ظرفیت اتحاد تکمیل است.";
            if (command.Operation == ClanOperation.ChangeRole && command.Role == ClanRole.Owner && target.Role != ClanRole.Admin)
                return "مالکیت فقط به مدیر اتحاد قابل واگذاری است.";
            if (command.Operation == ClanOperation.ChangeRole)
                return ClanPermissions.CanAssign(Role, target.Role, command.Role) ? null : "اجازهٔ تغییر این نقش را ندارید.";
            return ClanPermissions.CanModerate(Role, target.Role) ? null : "اجازهٔ مدیریت این عضو را ندارید.";
        }

        private async Task Run(Func<CancellationToken, Task<string>> operation, bool showBusy = true)
        {
            if (disposed) return;
            if (!online) { Fail("اتصال به سرور برقرار نیست."); return; }
            if (Busy) { if (showBusy) Fail("درخواست قبلی هنوز در حال انجام است."); return; }
            int version = sessionVersion;
            Busy = true; if (showBusy) Notice = "در حال دریافت پاسخ…"; Emit();
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(session.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    string message = await operation(timeout.Token);
                    if (!disposed && version == sessionVersion && (showBusy || !string.IsNullOrEmpty(message))) Notice = message;
                }
                catch (OperationCanceledException)
                {
                    if (!disposed && version == sessionVersion) Notice = "پاسخ به‌موقع دریافت نشد؛ پیش از تکرار، وضعیت اتحاد را بررسی کنید.";
                }
                catch (Exception)
                {
                    if (!disposed && version == sessionVersion) Notice = "درخواست انجام نشد؛ دوباره اتصال را بررسی کنید.";
                }
                finally
                {
                    if (!disposed && version == sessionVersion) { Busy = false; Emit(); }
                }
            }
        }
        private bool Fail(string message) { Notice = message; Emit(); return false; }
        private void Emit() { if (!disposed) Changed?.Invoke(); }
        public void Dispose()
        {
            if (disposed) return; disposed = true; session.Cancel(); session.Dispose();
            gateway.StateChanged -= Synchronize; gateway.MessageAdded -= Received; gateway.MessageEdited -= Edited;
            gateway.MessageRemoved -= Removed; gateway.Typing -= IsTyping; gateway.Dispose();
        }
    }
}
