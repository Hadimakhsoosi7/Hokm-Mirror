using System.Collections.Generic;
using UnityEngine;

public partial class HokmGameSession
{
    public sealed class ThrowableContentEvent
    {
        public readonly int senderIndex, targetIndex;
        public readonly string itemId, contentId;
        public ThrowableContentEvent(int sender, int target, string item, string content)
        {
            senderIndex = sender; targetIndex = target; itemId = item; contentId = content;
        }
    }

    public event System.Action<ThrowableContentEvent> OnThrowableContentReceived;
    private readonly Dictionary<string, float> throwableReceipts = new Dictionary<string, float>();

    public bool CanThrowItemAt(int targetIndex)
    {
        return hasSessionStarted && !IsLoading && IsThrowablePlayer(MyPlayerIndex) &&
            IsThrowablePlayer(targetIndex) && !IsLiarsGhost(MyPlayerIndex);
    }

    private bool IsThrowablePlayer(int index)
    {
        return index >= 0 && index < PLAYER_COUNT && Members != null && index < Members.Count;
    }

    public void RequestThrowItem(int targetPlayerIndex, string itemId, string receiptId)
    {
        if (!CanThrowItemAt(targetPlayerIndex) || string.IsNullOrEmpty(receiptId)) return;
        if (ThrowableNetworkManager.IsLegacyItem(itemId))
        {
            NetCall("Net_ThrowItem", MyPlayerIndex, targetPlayerIndex, itemId);
            return;
        }
        NetCall("Net_ThrowApprovedItem", MyPlayerIndex, targetPlayerIndex, itemId, receiptId);
    }

    public void Net_ThrowApprovedItem(int senderIndex, int targetIndex, string itemId, string receiptId)
    {
        if (IsLoading || IsCatchingUp || !hasSessionStarted || !IsThrowablePlayer(senderIndex) ||
            !IsThrowablePlayer(targetIndex) || IsLiarsGhost(senderIndex)) return;
        System.Guid parsed;
        if (!System.Guid.TryParseExact(receiptId, "N", out parsed)) return;
        string senderAccountId = Members[senderIndex].AccountId;
        if (string.IsNullOrEmpty(senderAccountId)) return;
        string sessionId = Id;
        string key = senderAccountId + ":" + receiptId;
        var expired = new List<string>();
        foreach (var entry in throwableReceipts)
            if (entry.Value < UnityEngine.Time.realtimeSinceStartup) expired.Add(entry.Key);
        foreach (string oldKey in expired) throwableReceipts.Remove(oldKey);
        if (throwableReceipts.ContainsKey(key)) return;
        // Mark before the asynchronous call so duplicate packets cannot start concurrent verification.
        throwableReceipts[key] = UnityEngine.Time.realtimeSinceStartup + 600f;
        ThrowableNetworkManager.VerifyThrowableContent(senderAccountId, sessionId, targetIndex, itemId, receiptId, (approved, contentId) =>
        {
            if (!this || Id != sessionId || IsLoading || IsCatchingUp) return;
            if (!approved)
            {
                throwableReceipts.Remove(key);
                return;
            }
            if (!IsThrowablePlayer(senderIndex) || !IsThrowablePlayer(targetIndex) ||
                Members[senderIndex].AccountId != senderAccountId || IsLiarsGhost(senderIndex)) return;
            if (itemId == "HafezFortune")
            {
                if (!HafezFortuneCollection.IsValidId(contentId)) return;
                InvokeGameEventSafely(OnThrowableContentReceived, nameof(OnThrowableContentReceived),
                    new ThrowableContentEvent(senderIndex, targetIndex, itemId, contentId));
            }
            else InvokeGameEventSafely(OnThrowableReceived, nameof(OnThrowableReceived), senderIndex, targetIndex, itemId);
        });
    }

    // Keep old clients' public gifts working. Palace gifts always require a stored server approval.
    public void Net_ThrowItem(int senderIndex, int targetIndex, string itemId)
    {
        if (!ThrowableNetworkManager.IsLegacyItem(itemId) || !IsThrowablePlayer(senderIndex) ||
            !IsThrowablePlayer(targetIndex) || IsLiarsGhost(senderIndex) || IsLoading || IsCatchingUp) return;
        InvokeGameEventSafely(OnThrowableReceived, nameof(OnThrowableReceived), senderIndex, targetIndex, itemId);
    }
}
