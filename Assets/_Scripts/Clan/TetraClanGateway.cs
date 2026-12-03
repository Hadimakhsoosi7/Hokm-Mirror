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
    public sealed class TetraClanGateway : IClanGateway, IClanLocalMessageAppearance, IClanGiftFeed
    {
        public string GoldenPassGiftData => SdkClan.ClientFlexData?["GoldenPassGifts"]["Items"].asStringDef("") ?? "";

        private const int RetainedMessages = 300;
        private readonly Dictionary<string, string> memberAppearance = new Dictionary<string, string>();
        private readonly Dictionary<string, (DateTime Time, double Trophy)> trophyCache = new Dictionary<string, (DateTime, double)>();
        private async Task<double?> ReadTrophy(string accountId, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(accountId)) return null;
            if (trophyCache.TryGetValue(accountId, out var cached) && DateTime.UtcNow - cached.Time < TimeSpan.FromSeconds(30))
                return cached.Trophy;
            var completion = new TaskCompletionSource<double?>();
            ProfileManager.FetchUserProfileNetwork(accountId, response =>
            {
                double? value = null;
                if (response != null)
                {
                    var profile = response.ToJObject()["user"]?["profile"];
                    if (profile?.Type == JTokenType.String) profile = JObject.Parse((string)profile);
                    value = (double?)profile?["Progress"]?["Trophy"];
                    if (profile is JObject data)
                    {
                        var appearance = new JObject
                        {
                            ["Appearance"] = data["Appearance"]?.DeepClone() ?? new JObject(),
                            ["GoldenPath"] = data["GoldenPath"]?.DeepClone() ?? new JObject(),
                            ["Stats"] = new JObject { ["XP"] = (int?)data["Progress"]?["XP"] ?? 0,
                                ["Trophy"] = value ?? 0 }
                        };
                        int accountXp = ProfileManager.GetRemoteXp(response["user"]["profile"], "AccountXP");
                        if (accountXp >= 0)
                            appearance["Stats"]["AccountXP"] = accountXp;
                        memberAppearance[accountId] = appearance.ToString();
                    }
                }
                completion.TrySetResult(value);
            });
            var finished = await Task.WhenAny(completion.Task, Task.Delay(10000, cancellation));
            cancellation.ThrowIfCancellationRequested();
            if (finished != completion.Task) return null;
            var trophy = await completion.Task;
            if (trophy.HasValue) trophyCache[accountId] = (DateTime.UtcNow, trophy.Value);
            return trophy;
        }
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
                MinimumScore = SdkClan.MinClanResourceValue, TotalScore = SdkClan.Members != null && SdkClan.Members.Where(x => (int)x.Access <= 2).All(x => x.Avatar?.ToJObject()["Stats"]?["Trophy"] != null)
                    ? SdkClan.Members.Where(x => (int)x.Access <= 2).Sum(x => (double)x.Avatar.ToJObject()["Stats"]["Trophy"]) : SdkClan.TotalResourceValue,
                MemberCount = SdkClan.Members?.Count(x => (int)x.Access <= 2) ?? 0
            };
            if (SdkClan.Members != null)
                foreach (var member in SdkClan.Members)
                    snapshot.Members.Add(new ClanMember { Id = member.AccountId, Name = member.Nickname,
                        Role = (ClanRole)member.Access, Online = member.IsOnline, InGame = member.InGame,
                        Avatar = memberAppearance.TryGetValue(member.AccountId, out var appearance) ? appearance : member.Avatar?.ToJObject().ToString(),
                        Trophy = trophyCache.TryGetValue(member.AccountId, out var trophy) ? trophy.Trophy : (double?)member.Avatar?.ToJObject()["Stats"]?["Trophy"] ?? 0 });
            snapshot.Clan.TotalScore = snapshot.Members.Where(x => (int)x.Role <= 2).Sum(x => x.Trophy);
            if (SdkClan.Messages != null) snapshot.Messages.AddRange(SdkClan.Messages.Where(x => x != null).Select(MapMessage));
            snapshot.Messages.AddRange(ReadGoldenPassGifts());
            return snapshot;
        }

        private List<ClanMessage> ReadGoldenPassGifts()
        {
            string data = GoldenPassGiftData;
            if (string.IsNullOrEmpty(data)) return new List<ClanMessage>();
            try { return JArray.Parse(data).OfType<JObject>().Select(MapGoldenPassGift).Where(x => x != null).ToList(); }
            catch (Exception) { return new List<ClanMessage>(); }
        }

        private static ClanMessage MapGoldenPassGift(JObject item)
        {
            string giftId = (string)item["GiftId"];
            int coins = (int?)item["Coins"] ?? 0;
            long sentTicks = (long?)item["SentTicks"] ?? 0;
            if (string.IsNullOrEmpty(giftId) || coins <= 0 || sentTicks <= 0 || sentTicks > DateTime.MaxValue.Ticks) return null;
            string buyerId = (string)item["BuyerId"] ?? "";
            return new ClanMessage
            {
                Id = "goldenpass:" + giftId,
                SenderId = buyerId,
                SenderName = (string)item["BuyerName"],
                Body = "اشتراک طلایی گرفت!",
                Type = "golden",
                GiftId = giftId,
                GiftBuyerId = buyerId,
                GiftCoins = coins,
                SentAt = LocalMessageTime(new DateTime(sentTicks, DateTimeKind.Utc))
            };
        }

        private static ClanMessage MapMessage(SdkClan.MessageInClan message)
        {
            string body = message.SysMessageType == SdkClan.SysMessageType.Chat
                ? message.FlexData?["HokmMessageBody"].asStringDef(message.Message ?? "") ?? message.Message ?? ""
                : message.Message ?? "";
            string giftId = message.FlexData?["HokmGiftId"].asStringDef("") ?? "";
            string giftBuyerId = message.FlexData?["HokmGiftBuyerId"].asStringDef(message.FromAccountId ?? "") ?? "";
            int giftCoins = message.FlexData?["HokmGiftCoins"].asIntDef(0) ?? 0;

            return new ClanMessage
            {
                Id = message.Id,
                SenderId = message.FromAccountId,
                SenderName = message.Nickname,
                Avatar = message.Avatar?.ToJObject().ToString(),
                Body = body,
                Type = message.FlexData?["HokmMessageStyle"].asStringDef(message.Type ?? "") ?? message.Type ?? "",
                GiftId = giftId,
                GiftBuyerId = giftBuyerId,
                GiftCoins = giftCoins,
                SentAt = LocalMessageTime(message.DateTime),
                ClientId = message.FlexData?["HokmClientMessageId"].asStringDef("") ?? "",
                System = message.SysMessageType != SdkClan.SysMessageType.Chat
            };
        }

        private static DateTime LocalMessageTime(DateTime timestamp)
        {
            // Clan timestamps use the server clock; pending messages use the
            // device clock. Keep their ages consistent even if those differ.
            var sentUtc = timestamp.Kind == DateTimeKind.Local ? timestamp.ToUniversalTime()
                : DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
            var age = TetraServer.ServerTime_utc - sentUtc;
            if (age < TimeSpan.Zero) age = TimeSpan.Zero;
            return DateTime.UtcNow - age;
        }

        private static string LocalMessageStyle => TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1 ? "golden" : "normal";

        public void ApplyLocalAppearance(ClanMessage message)
        {
            message.Type = LocalMessageStyle;
        }

        public void Send(string text, string clientId)
        {
            if (text != null && text.StartsWith(ChatStickerMessage.Prefix, StringComparison.Ordinal) && !ChatStickerCatalog.CanSend(text))
                throw new InvalidOperationException("بستهٔ استیکر خریداری نشده یا اعتبار آن تمام شده است.");
            if (!ChatPhoneAccess.RequestSendPermission())
                throw new InvalidOperationException(ChatPhoneAccess.BlockReason);
            var data = new FlexData();
            data["HokmClientMessageId"].asString = clientId;
            data["HokmMessageStyle"].asString = LocalMessageStyle;
            // Keep punctuation intact when the legacy clan Message field is
            // normalized by the transport. Older messages retain their fallback.
            data["HokmMessageBody"].asString = text;
            SdkClan.SendClanMessage("text", text, data);
        }
        public void SendTyping() { if (ChatPhoneAccess.CanSend) SdkClan.SendIsTyping(); }

        public async Task<ClanResult<List<ClanSummary>>> Search(string text, int page, CancellationToken cancellation)
        {
            var input = new JObject { ["SearchText"] = text ?? "", ["ClanSearchType"] = 3,
                ["MinResource"] = -1, ["MaxResource"] = -1, ["Country"] = "", ["City"] = "",
                ["Page"] = page, ["PerPage"] = 20 };
            var result = await Request("Clan.Search", input, root =>
            {
                var data = Data(root); Check(data);
                return (data["Items"] as JArray ?? new JArray()).OfType<JObject>().Select(MapSummary).ToList();
            }, cancellation);
            // Publish discovery immediately. Fetching every clan's members and profiles here
            // can exhaust the service timeout and discard an otherwise successful search.
            // The selected clan's detailed trophy total is loaded by ShowDetails instead.
            return result;
        }

        public async Task<ClanResult<ClanSnapshot>> Details(string clanId, CancellationToken cancellation)
        {
            var result = await Request("Clan.ClanDetails", new JObject { ["ClanId"] = clanId }, root =>
            {
                var data = Data(root); Check(data);
                var snapshot = new ClanSnapshot { Clan = MapSummary(data) };
                foreach (var user in (data["Users"] as JArray ?? new JArray()).OfType<JObject>())
                    snapshot.Members.Add(MapMember(user));
                foreach (var user in (data["BlockUsers"] as JArray ?? new JArray()).OfType<JObject>())
                    snapshot.Blocked.Add(MapMember(user));
                snapshot.Clan.MemberCount = snapshot.Members.Count(x => ClanPermissions.CanChat(x.Role));
                var activeUsers = (data["Users"] as JArray ?? new JArray()).OfType<JObject>()
                    .Where(x => ((int?)x["Access"] ?? 2) <= 2).ToList();
                if (activeUsers.Count > 0 && activeUsers.All(x => MemberTrophies(x).HasValue))
                    snapshot.Clan.TotalScore = activeUsers.Sum(x => MemberTrophies(x).Value);
                return snapshot;
            }, cancellation);
            if (!result.Success) return result;
            // Pending applicants also need their selected avatar and level in the review list.
            var members = result.Value.Members.Where(x => (int)x.Role <= 2 || x.Role == ClanRole.Pending)
                .Concat(result.Value.Blocked).ToArray();
            for (int offset = 0; offset < members.Length; offset += 4)
            {
                var batch = members.Skip(offset).Take(4).ToArray();
                var trophies = await Task.WhenAll(batch.Select(x => ReadTrophy(x.Id, cancellation)));
                for (int i = 0; i < batch.Length; i++)
                    {
                        if (trophies[i].HasValue) batch[i].Trophy = trophies[i].Value;
                        if (memberAppearance.TryGetValue(batch[i].Id, out var appearance)) batch[i].Avatar = appearance;
                    }
            }
            result.Value.Clan.TotalScore = result.Value.Members.Where(x => ClanPermissions.CanChat(x.Role)).Sum(x => x.Trophy);
            return result;
        }

        public Task<ClanResult<bool>> Execute(ClanCommand command, CancellationToken cancellation)
        {
            if (command.Operation == ClanOperation.Create) return ClanAccessClient.Create(command, cancellation);
            var input = new JObject(); string method;
            switch (command.Operation)
            {
                case ClanOperation.Settings:
                    method = "Clan.ChangeSetting";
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
                case ClanOperation.ReportClan: method = "Report.Clan";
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
            if (method.StartsWith("Clan.", StringComparison.Ordinal))
            {
                var prepared = await PrepareClanScore(cancellation);
                if (!prepared.Success) return ClanResult<T>.Fail(prepared.Error);
            }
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

        private async Task<ClanResult<bool>> PrepareClanScore(CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var entity = TetraServer.EntityManager.GetEntity(ServerEntities.ClanAccess, ServerEntities.Manager);
            if (entity == null)
                return ClanResult<bool>.Fail("سرویس اتحاد آماده نیست؛ Manager > ClanAccess را در سرور نصب کنید.");
            var completion = new TaskCompletionSource<ClanResult<bool>>();
            using (cancellation.Register(() => completion.TrySetCanceled()))
            {
                try
                {
                    entity.RPC("Prepare", callback =>
                    {
                        if (disposed || completion.Task.IsCompleted) return;
                        try
                        {
                            var data = callback.Success ? JObject.Parse(callback.Value) : null;
                            completion.TrySetResult((string)data?["Status"] == "Success"
                                ? ClanResult<bool>.Ok(true)
                                : ClanResult<bool>.Fail(ClanAccessClient.ErrorText((string)data?["Code"])));
                        }
                        catch (Exception) { completion.TrySetResult(ClanResult<bool>.Fail("پاسخ سرویس اتحاد نامعتبر است.")); }
                    });
                }
                catch (Exception) { completion.TrySetResult(ClanResult<bool>.Fail("سرویس اتحاد در دسترس نیست.")); }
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
        private static double? MemberTrophies(JObject user)
        {
            var resources = FlexObject(user["Resource"]);
            var profile = FlexObject(user["ProfileFlexData"]);
            var avatar = FlexObject(user["Avatar"]);
            return (double?)(avatar["Stats"]?["Trophy"] ?? resources["Trophy"] ?? profile["Progress"]?["Trophy"] ?? profile["Stats"]?["Trophy"]);
        }

        private static ClanMember MapMember(JObject user) => new ClanMember
        {
            Id = (string)user["AccountId"], Name = (string)user["Nickname"], Trophy = MemberTrophies(user) ?? 0, Avatar = FlexObject(user["Avatar"]).ToString(),
            Role = (ClanRole)((int?)user["Access"] ?? 2), Online = (bool?)user["IsOnline"] ?? false, InGame = (bool?)user["InGame"] ?? false
        };
        private static string StatusError(ClanOperation operation, int status)
        {
            if (operation == ClanOperation.Join)
            {
                switch (status)
                {
                    case 1: return "اجازهٔ ورود یا درخواست عضویت در این اتحاد را ندارید.";
                    case 3: return "قبلاً عضو یک اتحاد هستید.";
                    case 4: return "ظرفیت اتحاد تکمیل است.";
                    case 5: return "اتحاد بسته است.";
                    case 6: return "اتحاد پیدا نشد.";
                }
            }
            if (operation == ClanOperation.Create && status == 1) return "قبلاً عضو یک اتحاد هستید.";
            return "سرور درخواست را نپذیرفت؛ سطح دسترسی و شرایط اتحاد را بررسی کنید.";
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
