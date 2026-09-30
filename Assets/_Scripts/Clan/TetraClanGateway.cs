using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using SdkClan = Tetra.TetraServer.Clan;

namespace Hokm.Clans
{
    public sealed class TetraClanGateway : IClanGateway
    {
        private const int RetainedMessages = 300;
        private readonly HashSet<SdkClan.MessageInClan> observed = new HashSet<SdkClan.MessageInClan>();
        private bool disposed;
        public string AccountId => TetraServer.AccountId ?? "";
        public bool Online => TetraServer.IsOnline;
        public event Action StateChanged;
        public event Action<ClanMessage> MessageAdded;
        public event Action<ClanMessage> MessageEdited;
        public event Action<string> MessageRemoved;
        public event Action<string, string> Typing;

        public TetraClanGateway()
        {
            TetraServer.OnLoginToServer += Refresh;
            TetraServer.OnDisconnect += Disconnected;
            SdkClan.OnSetClan += Refresh;
            SdkClan.OnUnsetClan += Refresh;
            SdkClan.OnChangeClanInfo += Changed;
            SdkClan.OnChangeBanTime += Changed;
            SdkClan.OnAddUser += MemberChanged;
            SdkClan.OnRemovedUser += MemberChanged;
            SdkClan.OnUpdateUser += MemberChanged;
            SdkClan.OnAddMessage += Added;
            SdkClan.OnEditMessage += Edited;
            SdkClan.OnIsTyping += IsTyping;
            RebindMessages();
        }

        private void Disconnected(DisconnectReason reason) => Changed();
        private void MemberChanged(SdkClan.MemeberInClan member) => Changed();
        private void Changed() { if (!disposed) StateChanged?.Invoke(); }
        private void Refresh() { RebindMessages(); Changed(); }
        private void IsTyping(string id, string name) { if (!disposed) Typing?.Invoke(id, name); }
        private void Added(SdkClan.MessageInClan message)
        {
            RebindMessages();
            if (!disposed) MessageAdded?.Invoke(MapMessage(message));
        }
        private void Edited(SdkClan.MessageInClan message) { if (!disposed) MessageEdited?.Invoke(MapMessage(message)); }
        // SDK's global OnRemovedMessage is never invoked. Subscribe to each instance instead.
        private void Removed(SdkClan.MessageInClan message)
        {
            message.OnRemove -= Removed;
            observed.Remove(message);
            if (!disposed) MessageRemoved?.Invoke(message.Id);
        }

        private void RebindMessages()
        {
            var messages = SdkClan.Messages;
            if (messages != null)
            {
                var ids = new HashSet<string>();
                for (int i = messages.Count - 1; i >= 0; i--)
                    if (messages[i] == null || string.IsNullOrEmpty(messages[i].Id) || !ids.Add(messages[i].Id)) messages.RemoveAt(i);
                if (messages.Count > RetainedMessages) messages.RemoveRange(0, messages.Count - RetainedMessages);
            }
            var current = new HashSet<SdkClan.MessageInClan>(messages ?? new List<SdkClan.MessageInClan>());
            foreach (var old in observed.Where(x => !current.Contains(x)).ToArray())
            { old.OnRemove -= Removed; observed.Remove(old); }
            foreach (var message in current)
                if (message != null && observed.Add(message)) message.OnRemove += Removed;
        }

        public ClanSnapshot Capture()
        {
            var snapshot = new ClanSnapshot();
            if (!Online || !SdkClan.Exist || string.IsNullOrEmpty(SdkClan.ClanId)) return snapshot;
            snapshot.Clan = new ClanSummary
            {
                Id = SdkClan.ClanId, Name = SdkClan.Name, Tag = SdkClan.UniqueId,
                Description = SdkClan.ProfileFlexData?["Description"].asStringDef("") ?? "",
                Visibility = (ClanVisibility)SdkClan.ClanType,
                EmblemIndex = (int?)SdkClan.AvatarFlexData?.ToJObject()["HokmEmblemIndex"] ?? 0,
                MinimumScore = SdkClan.MinClanResourceValue, TotalScore = SdkClan.TotalResourceValue,
                MemberCount = SdkClan.Members?.Count(x => (int)x.Access <= 2) ?? 0
            };
            if (SdkClan.Members != null)
                foreach (var member in SdkClan.Members)
                    snapshot.Members.Add(new ClanMember { Id = member.AccountId, Name = member.Nickname,
                        Role = (ClanRole)member.Access, Online = member.IsOnline, InGame = member.InGame });
            if (SdkClan.Messages != null) snapshot.Messages.AddRange(SdkClan.Messages.Where(x => x != null).Select(MapMessage));
            return snapshot;
        }

        private static ClanMessage MapMessage(SdkClan.MessageInClan message) => new ClanMessage
        {
            Id = message.Id, SenderId = message.FromAccountId, SenderName = message.Nickname,
            Body = message.Message ?? "", Type = message.Type ?? "", SentAt = message.DateTime,
            ClientId = message.FlexData?["HokmClientMessageId"].asStringDef("") ?? "",
            System = message.SysMessageType != SdkClan.SysMessageType.Chat
        };

        public void Send(string text, string clientId)
        {
            var data = new FlexData();
            data["HokmClientMessageId"].asString = clientId;
            SdkClan.SendClanMessage("text", text, data);
        }
        public void SendTyping() => SdkClan.SendIsTyping();

        public Task<ClanResult<List<ClanSummary>>> Search(string text, int page, CancellationToken cancellation)
        {
            var input = new JObject { ["SearchText"] = text ?? "", ["ClanSearchType"] = 3,
                ["MinResource"] = -1, ["MaxResource"] = -1, ["Country"] = "", ["City"] = "",
                ["Page"] = page, ["PerPage"] = 20 };
            return Request("Clan.Search", input, root =>
            {
                var data = Data(root); Check(data);
                return (data["Items"] as JArray ?? new JArray()).OfType<JObject>().Select(MapSummary).ToList();
            }, cancellation);
        }

        public Task<ClanResult<ClanSnapshot>> Details(string clanId, CancellationToken cancellation) =>
            Request("Clan.ClanDetails", new JObject { ["ClanId"] = clanId }, root =>
            {
                var data = Data(root); Check(data);
                var snapshot = new ClanSnapshot { Clan = MapSummary(data) };
                foreach (var user in (data["Users"] as JArray ?? new JArray()).OfType<JObject>())
                    snapshot.Members.Add(MapMember(user));
                foreach (var user in (data["BlockUsers"] as JArray ?? new JArray()).OfType<JObject>())
                    snapshot.Blocked.Add(MapMember(user));
                return snapshot;
            }, cancellation);

        public Task<ClanResult<bool>> Execute(ClanCommand command, CancellationToken cancellation)
        {
            var input = new JObject(); string method;
            switch (command.Operation)
            {
                case ClanOperation.Create:
                case ClanOperation.Settings:
                    method = command.Operation == ClanOperation.Create ? "Clan.CreateClan" : "Clan.ChangeSetting";
                    input["Name"] = command.Name; input["ClanType"] = (int)command.Visibility;
                    var avatar = SdkClan.Exist ? SdkClan.AvatarFlexData?.ToJObject() ?? new JObject() : new JObject();
                    if (command.EmblemIndex.HasValue) avatar["HokmEmblemIndex"] = command.EmblemIndex.Value;
                    input["AvatarFlexData"] = avatar;
                    var profile = command.Operation == ClanOperation.Settings
                        ? SdkClan.ProfileFlexData?.ToJObject() ?? new JObject() : new JObject();
                    profile["Description"] = command.Description ?? "";
                    input["ProfileFlexData"] = profile; input["MinClanResourceValue"] = command.MinimumScore;
                    break;
                case ClanOperation.Join: method = "Clan.Join"; input["ClanId"] = command.TargetId; break;
                case ClanOperation.Leave: method = "Clan.Leave"; break;
                case ClanOperation.ChangeRole: method = "Clan.ChangeMemberAccess";
                    input["TargetAccountId"] = command.TargetId; input["Access"] = (int)command.Role; break;
                case ClanOperation.Kick: method = "Clan.RemoveMember"; input["TargetAccountId"] = command.TargetId; break;
                case ClanOperation.Block: method = "Clan.AddToBlocklist"; input["TargetAccountId"] = command.TargetId; break;
                case ClanOperation.Unblock: method = "Clan.RemoveFromBlocklist"; input["TargetAccountId"] = command.TargetId; break;
                case ClanOperation.DeleteMessage: method = "Clan.RemoveMessage"; input["Id"] = command.TargetId; break;
                case ClanOperation.ReportClan: method = "Report.ClanReport";
                    input["ClanId"] = command.TargetId; input["Reason"] = command.Reason; break;
                case ClanOperation.ReportMessage: method = "Report.Clan.Message";
                    input["Id"] = command.TargetId; input["Reason"] = command.Reason; break;
                default: return Task.FromResult(ClanResult<bool>.Fail("عملیات نامعتبر است."));
            }
            return Request(method, input, root =>
            {
                var data = Data(root);
                if (data["Status"] != null && (int)data["Status"] != 0)
                    throw new ClanServerException(StatusError(command.Operation, (int)data["Status"]));
                return true;
            }, cancellation);
        }

        private async Task<ClanResult<T>> Request<T>(string method, JObject input, Func<JObject, T> parse, CancellationToken cancellation)
        {
            if (disposed || !Online) return ClanResult<T>.Fail("اتصال به سرور برقرار نیست.");
            var completion = new TaskCompletionSource<ClanResult<T>>();
            using (cancellation.Register(() => completion.TrySetCanceled()))
            {
                if (cancellation.IsCancellationRequested) cancellation.ThrowIfCancellationRequested();
                try
                {
                    TetraServer.Request(method, input, response =>
                    {
                        if (disposed || completion.Task.IsCompleted) return;
                        try { completion.TrySetResult(ClanResult<T>.Ok(parse(response.result))); }
                        catch (ClanServerException error) { completion.TrySetResult(ClanResult<T>.Fail(error.Message)); }
                        catch (Exception) { completion.TrySetResult(ClanResult<T>.Fail("پاسخ سرور نامعتبر است یا درخواست پذیرفته نشد.")); }
                    });
                }
                catch (Exception) { completion.TrySetResult(ClanResult<T>.Fail("ارسال درخواست ممکن نشد.")); }
                return await completion.Task;
            }
        }

        private static JObject Data(JObject root)
        {
            if (root == null) throw new InvalidOperationException();
            if (root["Error"]?.Type == JTokenType.String && !string.IsNullOrEmpty((string)root["Error"]))
                throw new InvalidOperationException();
            if (root["Status"] != null && (int)root["Status"] != 0) throw new InvalidOperationException();
            return root["Data"] as JObject ?? root;
        }
        private sealed class ClanServerException : Exception
        { public ClanServerException(string message) : base(message) { } }
        private static void Check(JObject data) { if ((int?)data["Status"] != 0) throw new InvalidOperationException(); }
        private static ClanSummary MapSummary(JObject data)
        {
            if (string.IsNullOrEmpty((string)data["ClanId"])) throw new InvalidOperationException();
            return new ClanSummary
        {
            Id = (string)data["ClanId"], Name = (string)(data["ClanName"] ?? data["Name"]), Tag = (string)data["UniqueId"],
            Description = Profile(data)["Description"]?.Value<string>() ?? "",
            Visibility = (ClanVisibility)((int?)data["ClanType"] ?? 0), MemberCount = (int?)data["Members"] ?? 0,
            Capacity = (int?)data["UserCapacity"] ?? 0,
            EmblemIndex = (int?)FlexObject(data["AvatarFlexData"])["HokmEmblemIndex"] ?? 0,
            MinimumScore = (double?)data["MinClanResourceValue"] ?? 0, TotalScore = (double?)data["TotalResourceValue"] ?? 0
            };
        }
        private static JObject Profile(JObject data) => FlexObject(data["ProfileFlexData"]);
        private static JObject FlexObject(JToken token)
        {
            if (token is JObject profile) return profile;
            if (token?.Type == JTokenType.String && !string.IsNullOrEmpty((string)token)) return JObject.Parse((string)token);
            return new JObject();
        }
        private static ClanMember MapMember(JObject user) => new ClanMember
        {
            Id = (string)user["AccountId"], Name = (string)user["Nickname"],
            Role = (ClanRole)((int?)user["Access"] ?? 2), Online = (bool?)user["IsOnline"] ?? false, InGame = (bool?)user["InGame"] ?? false
        };
        private static string StatusError(ClanOperation operation, int status)
        {
            if (operation == ClanOperation.Join)
            {
                switch (status)
                {
                    case 1: return "شرایط عضویت را ندارید.";
                    case 3: return "قبلاً عضو یک کلن هستید.";
                    case 4: return "ظرفیت کلن تکمیل است.";
                    case 5: return "کلن بسته است.";
                    case 6: return "کلن پیدا نشد.";
                }
            }
            if (operation == ClanOperation.Create && status == 1) return "قبلاً عضو یک کلن هستید.";
            return "سرور درخواست را نپذیرفت؛ سطح دسترسی و شرایط کلن را بررسی کنید.";
        }

        public void Dispose()
        {
            if (disposed) return; disposed = true;
            TetraServer.OnLoginToServer -= Refresh; TetraServer.OnDisconnect -= Disconnected;
            SdkClan.OnSetClan -= Refresh; SdkClan.OnUnsetClan -= Refresh;
            SdkClan.OnChangeClanInfo -= Changed; SdkClan.OnChangeBanTime -= Changed;
            SdkClan.OnAddUser -= MemberChanged; SdkClan.OnRemovedUser -= MemberChanged; SdkClan.OnUpdateUser -= MemberChanged;
            SdkClan.OnAddMessage -= Added; SdkClan.OnEditMessage -= Edited; SdkClan.OnIsTyping -= IsTyping;
            foreach (var message in observed) message.OnRemove -= Removed;
            observed.Clear();
        }
    }
}
