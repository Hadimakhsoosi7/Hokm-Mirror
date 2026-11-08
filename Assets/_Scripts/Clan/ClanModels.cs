using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Hokm.Clans
{
    public enum ClanRole { Owner, Admin, Member, Pending, Exited }
    public enum ClanVisibility { Public, Private, Closed }
    public enum ClanOperation { Create, Join, Leave, Settings, ChangeRole, Kick, Block, Unblock, DeleteMessage, ReportMessage, ReportClan }
    public enum ClanDelivery { Pending, Confirmed, Unknown }

    [Serializable]
    public sealed class ClanMember
    {
        public string Id, Name, Avatar;
        public ClanRole Role;
        public bool Online, InGame;
        public double Trophy;
    }

    [Serializable]
    public sealed class ClanMessage
    {
        public string Id, SenderId, SenderName, Body, Type, ClientId, Avatar;
        public string GiftId, GiftBuyerId;
        public int GiftCoins;
        public DateTime SentAt;
        public bool System;
        public ClanDelivery Delivery = ClanDelivery.Confirmed;
        public bool HasGoldenPassGift => !string.IsNullOrEmpty(GiftId) && GiftCoins > 0;
    }

    [Serializable]
    public sealed class ClanSummary
    {
        public string Id, Name, Tag, Description;
        public ClanVisibility Visibility;
        public int MemberCount, Capacity, EmblemIndex;
        public double MinimumScore, TotalScore;
        public bool ScorePending, ScoreUnavailable;
    }

    public sealed class ClanSnapshot
    {
        public ClanSummary Clan;
        public readonly List<ClanMember> Members = new List<ClanMember>();
        public readonly List<ClanMember> Blocked = new List<ClanMember>();
        public readonly List<ClanMessage> Messages = new List<ClanMessage>();
        public bool Exists => Clan != null;
    }

    public sealed class ClanCommand
    {
        public string RequestId = Guid.NewGuid().ToString("N");
        public string LocalAccountId;
        public int QuotedCost;
        public ClanOperation Operation;
        public string TargetId, Name, Description, Reason;
        public ClanRole Role;
        public ClanVisibility Visibility;
        public double MinimumScore;
        public int? EmblemIndex;
    }

    public sealed class ClanResult<T>
    {
        public bool Success { get; private set; }
        public string Error { get; private set; }
        public T Value { get; private set; }
        public static ClanResult<T> Ok(T value) => new ClanResult<T> { Success = true, Value = value };
        public static ClanResult<T> Fail(string error) => new ClanResult<T> { Error = error };
    }

    // SDK types stop at this boundary. Services and views never hold Tetra objects.
    public interface IClanGateway : IDisposable
    {
        string AccountId { get; }
        bool Online { get; }
        event Action StateChanged;
        event Action<ClanMessage> MessageAdded;
        event Action<ClanMessage> MessageEdited;
        event Action<string> MessageRemoved;
        event Action<string, string> Typing;
        ClanSnapshot Capture();
        Task<ClanResult<List<ClanSummary>>> Search(string text, int page, CancellationToken cancellation);
        Task<ClanResult<ClanSnapshot>> Details(string clanId, CancellationToken cancellation);
        Task<ClanResult<bool>> Execute(ClanCommand command, CancellationToken cancellation);
        void Send(string text, string clientId);
        void SendTyping();
    }

    public interface IClanReadStore
    {
        long Load(string accountId, string clanId);
        void Save(string accountId, string clanId, long ticks);
    }

    public interface IClanGiftFeed
    {
        string GoldenPassGiftData { get; }
    }

    public interface IClanLocalMessageAppearance
    {
        void ApplyLocalAppearance(ClanMessage message);
    }

    public static class ClanPermissions
    {
        public static bool CanRequestJoin(ClanSummary clan, bool hasClan, bool blocked, double trophy) =>
            clan != null && !hasClan && !blocked &&
            (clan.Visibility == ClanVisibility.Public || clan.Visibility == ClanVisibility.Private) &&
            (clan.Capacity <= 0 || clan.MemberCount < clan.Capacity) && trophy >= clan.MinimumScore;
        public static bool CanChat(ClanRole role) => role == ClanRole.Owner || role == ClanRole.Admin || role == ClanRole.Member;
        public static bool CanManage(ClanRole role) => role == ClanRole.Owner || role == ClanRole.Admin;
        public static bool CanModerate(ClanRole actor, ClanRole target) =>
            target != ClanRole.Owner && (actor == ClanRole.Owner || (actor == ClanRole.Admin && target != ClanRole.Admin));
        public static bool CanAssign(ClanRole actor, ClanRole target, ClanRole next) =>
            CanModerate(actor, target) && (next != ClanRole.Owner || (actor == ClanRole.Owner && target != ClanRole.Pending)) && next != ClanRole.Exited &&
            next != ClanRole.Pending && (actor == ClanRole.Owner || next == ClanRole.Member);
    }

    // Bounded, ordered, idempotent cache. Presentation and SDK retention are independent.
    public sealed class ClanMessageCache
    {
        private readonly int capacity;
        private readonly List<ClanMessage> items = new List<ClanMessage>();
        public IReadOnlyList<ClanMessage> Items => items.AsReadOnly();
        public ClanMessageCache(int capacity) { this.capacity = Math.Max(1, capacity); }
        public void Clear() => items.Clear();
        public bool Upsert(ClanMessage message)
        {
            if (message == null || string.IsNullOrEmpty(message.Id)) return false;
            int index = items.FindIndex(x => x.Id == message.Id);
            bool added = index < 0;
            if (added) items.Add(message); else items[index] = message;
            items.Sort((a, b) => { int order = a.SentAt.CompareTo(b.SentAt); return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id); });
            if (items.Count > capacity) items.RemoveRange(0, items.Count - capacity);
            return added;
        }
        public bool Remove(string id) => items.RemoveAll(x => x.Id == id) > 0;
    }
}
