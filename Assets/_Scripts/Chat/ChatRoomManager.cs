using System;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Tetra.Core;
using UMI;
using Tetra.Data;

public class ChatRoomManager : MonoBehaviour
{
    public static ChatRoomManager Instance { get; private set; }

    [Header("Settings")]
    [SerializeField] private string globalRoomId = "global_chat";
    [SerializeField] private int maxMessages = 50;
    [SerializeField] private float sendCooldown = 1f;
    [SerializeField] private int maxMessageLength = 200;

    [Header("Local Player Data")]
    public string LocalNickname = "";
    public string LocalAvatarData = "";

    public TetraServer.ChatRoom CurrentRoom { get; private set; }

    private TetraServer.ChatRoom notifRoom;

    public List<TetraServer.ChatRoom.Message> Messages { get; private set; } = new List<TetraServer.ChatRoom.Message>();

    // Ids of injected bot/system messages: they exist only on this device, not on the server.
    private readonly HashSet<string> localOnlyMessageIds = new HashSet<string>();

    public int OnlineCount { get; private set; }
    public bool IsConnected => CurrentRoom != null;
    public bool IsPrivateChat => CurrentRoom != null && CurrentRoom.Id != globalRoomId && !CurrentRoom.Id.StartsWith("match_");

    // NEW: پراپرتی جدید برای تشخیص روم پایان بازی
    public bool IsMatchChat => CurrentRoom != null && CurrentRoom.Id.StartsWith("match_");

    public event Action<TetraServer.ChatRoom.Message> OnMessageReceived;
    public event Action<int> OnOnlineCountChanged;
    public event Action OnJoined;
    public event Action OnLeft;

    public event Action<string> OnUnreadPrivateMessage;
    public HashSet<string> UnreadSenders { get; private set; } = new HashSet<string>();

    private float lastSendTime;
    private string requestedRoomId;
    private bool roomTransition;
    private Action roomLeftCallbacks;
    public bool IsChangingRoom => roomTransition;

    void Awake()
    {
        MobileInput.Init();

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        StartCoroutine(WaitAndConnectToNotifChannel());
    }

    private System.Collections.IEnumerator WaitAndConnectToNotifChannel()
    {
        while (string.IsNullOrEmpty(TetraServer.AccountId))
        {
            yield return new WaitForSeconds(1f);
        }
        ConnectToNotificationChannel();
    }

    void OnDestroy()
    {
        LeaveRoom();

        if (notifRoom != null)
        {
            notifRoom.OnNewMessage -= HandleNotifMessage;
            notifRoom.Leave(null);
        }
    }

    public void ConnectToNotificationChannel()
    {
        if (string.IsNullOrEmpty(TetraServer.AccountId)) return;

        // ۱. ابتدا لیست پیام‌های نخوانده از جلسات قبلی بازی را لود می‌کنیم
        LoadUnreadSenders();

        string myNotifId = $"notif_{TetraServer.AccountId}";

        TetraServer.ChatRoom.Join(myNotifId, (result) =>
        {
            if (result.Success)
            {
                notifRoom = result.Item;
                notifRoom.OnNewMessage += HandleNotifMessage;

                if (notifRoom.messages != null)
                {
                    int lastProcessedCount = PlayerPrefs.GetInt(PrefsKeys.ChatNotifProcessedCount, 0);
                    int currentMessageCount = notifRoom.messages.Count;

                    if (currentMessageCount < lastProcessedCount)
                    {
                        lastProcessedCount = 0;
                    }

                    for (int i = lastProcessedCount; i < currentMessageCount; i++)
                    {
                        var msg = notifRoom.messages[i];
                        HandleNotifMessage(notifRoom, msg);
                    }

                    PlayerPrefs.SetInt(PrefsKeys.ChatNotifProcessedCount, currentMessageCount);
                    PlayerPrefs.Save();
                }

                GameLog.Log("Connected to Notification Channel.");
            }
        });
    }

    private void HandleNotifMessage(TetraServer.ChatRoom room, TetraServer.ChatRoom.Message message)
    {
        if (message.User == null) return;
        if (message.User.AccountId == TetraServer.AccountId) return;

        GameLog.Log("[Chat-Notif] Unread private message received.");

        UnreadSenders.Add(message.User.AccountId);
        SaveUnreadSenders(); // <-- ذخیره وضعیت جدید فرستنده‌ها

        string expectedPv1 = $"pv_{TetraServer.AccountId}_{message.User.AccountId}";
        string expectedPv2 = $"pv_{message.User.AccountId}_{TetraServer.AccountId}";

        bool isInCurrentChat = CurrentRoom != null && (CurrentRoom.Id == expectedPv1 || CurrentRoom.Id == expectedPv2);

        if (isInCurrentChat) return;

        OnUnreadPrivateMessage?.Invoke(message.User.AccountId);
    }

    public void MarkAsRead(string accountId)
    {
        if (UnreadSenders.Contains(accountId))
        {
            UnreadSenders.Remove(accountId);
            SaveUnreadSenders(); // <-- ذخیره وضعیت بعد از خوانده شدن چت
        }
    }

    public void JoinRoom(string targetRoomId)
    {
        if (string.IsNullOrEmpty(targetRoomId)) return;
        requestedRoomId = targetRoomId;
        UpdateRoom();
    }

    private void UpdateRoom()
    {
        if (roomTransition) return;

        if (CurrentRoom != null)
        {
            if (CurrentRoom.Id == requestedRoomId) return;
            var leaving = CurrentRoom;
            CurrentRoom = null;
            roomTransition = true;
            leaving.OnNewMessage -= HandleNewMessage;
            leaving.OnChangeOnlines -= HandleOnlineCountChanged;
            leaving.Leave(_ =>
            {
                OnLeft?.Invoke();
                CompleteLeave();
                roomTransition = false;
                if (this != null) UpdateRoom();
            });
            return;
        }

        CompleteLeave();
        if (!roomTransition && CurrentRoom == null && requestedRoomId != null) ActualJoin(requestedRoomId);
    }

    private void ActualJoin(string targetRoomId)
    {
        roomTransition = true;
        TetraServer.ChatRoom.Join(targetRoomId, (result) =>
        {
            if (this == null || requestedRoomId != targetRoomId)
            {
                // Finish disposing of the obsolete server subscription before joining again.
                if (result.Success) result.Item.Leave(_ => FinishObsoleteJoin());
                else FinishObsoleteJoin();
                return;
            }

            roomTransition = false;
            if (result.Success)
            {
                CurrentRoom = result.Item;
                Messages.Clear();
                localOnlyMessageIds.Clear();
                Messages.AddRange(CurrentRoom.messages);
                MergeShadowMessages(CurrentRoom.Id);
                OnlineCount = CurrentRoom.Onlines;

                CurrentRoom.OnNewMessage += HandleNewMessage;
                CurrentRoom.OnChangeOnlines += HandleOnlineCountChanged;

                OnJoined?.Invoke();
                OnOnlineCountChanged?.Invoke(OnlineCount);
            }
            else
            {
                requestedRoomId = null;
                Debug.LogError("Failed to join chat room.");
            }
        }, gameObject);
    }

    public void JoinPrivateChat(string targetAccountId)
    {
        string myId = TetraServer.AccountId;

        string pvId = string.Compare(myId, targetAccountId) < 0
            ? $"pv_{myId}_{targetAccountId}"
            : $"pv_{targetAccountId}_{myId}";

        JoinRoom(pvId);
    }

    public void JoinGlobalChat()
    {
        JoinRoom(globalRoomId);
    }

    // NEW: متد جوین شدن به چت بعد از بازی
    public void JoinMatchChat(string matchId)
    {
        // مطمئن می‌شویم پیشوند match_ را دارد
        string roomId = matchId.StartsWith("match_") ? matchId : $"match_{matchId}";
        JoinRoom(roomId);
    }

    public void LeaveRoom(Action onComplete = null)
    {
        requestedRoomId = null;
        roomLeftCallbacks += onComplete;
        UpdateRoom();
    }

    private void FinishObsoleteJoin()
    {
        CompleteLeave();
        roomTransition = false;
        if (this != null) UpdateRoom();
    }

    private void CompleteLeave()
    {
        var callbacks = roomLeftCallbacks;
        roomLeftCallbacks = null;
        callbacks?.Invoke();
    }

    public void SendMessage(string message, Action<bool> onComplete = null)
    {
        if (message != null && message.StartsWith(ChatStickerMessage.Prefix, StringComparison.Ordinal) && !ChatStickerCatalog.CanSend(message))
        { onComplete?.Invoke(false); return; }
        if (!ChatPhoneAccess.RequestSendPermission())
        {
            onComplete?.Invoke(false);
            return;
        }

        if (!IsConnected || Time.time - lastSendTime < sendCooldown)
        {
            onComplete?.Invoke(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(message) || message.Length > maxMessageLength)
        {
            onComplete?.Invoke(false);
            return;
        }

        lastSendTime = Time.time;

        bool isPremium = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;

        string messageType = isPremium ? "golden" : "normal";

        // Shadow ban: only the sender sees the message; nothing goes to the server.
        if (ChatShadowBan.IsActive)
        {
            AddShadowMessage(CurrentRoom.Id, messageType, message);
            onComplete?.Invoke(true);
            return;
        }

        var room = CurrentRoom;
        room.SendMessage(messageType, message, (result) =>
        {
            if (!result.Success)
            {
                // A swear word is rejected by the server, which then starts the shadow ban.
                StartCoroutine(ChatShadowBan.WaitForActivation(2.5f, active =>
                {
                    if (active) AddShadowMessage(room.Id, messageType, message);
                    onComplete?.Invoke(active);
                }));
                return;
            }
            if (room.Id != globalRoomId && !room.Id.StartsWith("match_", StringComparison.Ordinal))
            {
                string[] parts = room.Id.Split('_');
                if (parts.Length == 3)
                {
                    string myId = TetraServer.AccountId;
                    string targetId = (parts[1] == myId) ? parts[2] : parts[1];

                    SendPingToUser(targetId);
                }
            }
            if (result.Success) AnalyticsManager.Track(ChatStickerMessage.IsSticker(message) ? "sticker_sent" : "chat_sent");
            onComplete?.Invoke(result.Success);
        });
    }

    private void SendPingToUser(string targetAccountId)
    {
        string targetNotifId = $"notif_{targetAccountId}";

        TetraServer.ChatRoom.Join(targetNotifId, (res) =>
        {
            if (res.Success)
            {
                res.Item.SendMessage("ping", "new_pv_msg", (sendRes) =>
                {
                    res.Item.Leave(null);
                });
            }
        });
    }

    public void ReportMessage(TetraServer.ChatRoom.Message message, Action onComplete = null)
    {
        ReportMessage(message, "Inappropriate content", onComplete, null);
    }

    /// <summary>Reports a message with the player's reason; onFailed runs when nothing could be sent.</summary>
    public void ReportMessage(TetraServer.ChatRoom.Message message, string reason, Action onComplete, Action onFailed)
    {
        if (message == null) { onFailed?.Invoke(); return; }

        // A local bot/system message is unknown to the server; confirm to the player without a request.
        if (message.Id != null && localOnlyMessageIds.Contains(message.Id))
        {
            onComplete?.Invoke();
            return;
        }

        // The server has no "Report.ChatRoom.Message" handler (Message.Report goes nowhere),
        // so the sender's account is reported with the message text in the reason.
        string senderId = message.User?.AccountId;
        if (string.IsNullOrEmpty(senderId))
        {
            GameLog.LogWarning("[Chat] Report skipped: message has no sender.");
            onFailed?.Invoke();
            return;
        }

        ReportService.ReportChatMessage(senderId, message.Body,
            string.IsNullOrWhiteSpace(reason) ? "Inappropriate content" : reason,
            ok => { if (ok) onComplete?.Invoke(); else onFailed?.Invoke(); });
    }

    private void HandleNewMessage(TetraServer.ChatRoom chatRoom, TetraServer.ChatRoom.Message message)
    {
        if (message.User != null && message.User.AccountId == TetraServer.AccountId)
        {
            if (!string.IsNullOrEmpty(message.User.Nickname)) LocalNickname = message.User.Nickname;
            if (!string.IsNullOrEmpty(message.User.Avatar)) LocalAvatarData = message.User.Avatar;
        }

        Messages.Add(message);
        if (Messages.Count > maxMessages) Messages.RemoveAt(0);
        OnMessageReceived?.Invoke(message);
    }

    private void HandleOnlineCountChanged(TetraServer.ChatRoom chatRoom)
    {
        OnlineCount = chatRoom.Onlines;
        OnOnlineCountChanged?.Invoke(OnlineCount);
    }

    private void SaveUnreadSenders()
    {
        string data = string.Join(",", UnreadSenders);
        PlayerPrefs.SetString(PrefsKeys.ChatUnreadSenders, data);
        PlayerPrefs.Save();
    }

    private void LoadUnreadSenders()
    {
        UnreadSenders.Clear();
        string data = PlayerPrefs.GetString(PrefsKeys.ChatUnreadSenders, "");
        if (!string.IsNullOrEmpty(data))
        {
            string[] accounts = data.Split(',');
            foreach (var acc in accounts)
            {
                if (!string.IsNullOrEmpty(acc))
                    UnreadSenders.Add(acc);
            }
        }
    }

    private void AddShadowMessage(string roomId, string type, string body)
    {
        var entry = ChatShadowBan.Remember(roomId, type, body);
        if (CurrentRoom == null || CurrentRoom.Id != roomId) return;

        var message = BuildOwnMessage(entry, TimeSpan.Zero);
        Messages.Add(message);
        if (Messages.Count > maxMessages) Messages.RemoveAt(0);
        OnMessageReceived?.Invoke(message);
    }

    private void MergeShadowMessages(string roomId)
    {
        var entries = ChatShadowBan.Get(roomId);
        if (entries.Count == 0) return;
        DateTime now = DateTime.UtcNow;
        foreach (var entry in entries)
        {
            TimeSpan age = now - entry.SentUtc;
            if (age < TimeSpan.Zero) age = TimeSpan.Zero;
            var message = BuildOwnMessage(entry, age);
            // Server messages carry their age; keep the list oldest-first.
            int index = Messages.FindIndex(x => x.TimeSpan < age);
            if (index < 0) Messages.Add(message); else Messages.Insert(index, message);
        }
        while (Messages.Count > maxMessages) Messages.RemoveAt(0);
    }

    private TetraServer.ChatRoom.Message BuildOwnMessage(ChatShadowBan.Entry entry, TimeSpan age)
    {
        // Reuse how the server describes us (avatar/resources) from one of our real messages.
        var own = Messages.FindLast(x => x.User != null && x.User.AccountId == TetraServer.AccountId && x.Id != null && !x.Id.StartsWith("shadow_"));
        string nickname = own?.User.Nickname;
        if (string.IsNullOrEmpty(nickname)) nickname = !string.IsNullOrEmpty(LocalNickname) ? LocalNickname : TetraServer.Nickname;
        string avatar = own?.User.Avatar;
        if (string.IsNullOrEmpty(avatar)) avatar = !string.IsNullOrEmpty(LocalAvatarData) ? LocalAvatarData : TetraServer.Avatar?.ToJObject().ToString(Newtonsoft.Json.Formatting.None);

        var json = new Newtonsoft.Json.Linq.JObject
        {
            ["id"] = entry.Id,
            ["type"] = entry.Type,
            ["body"] = entry.Body,
            ["timeSpan"] = age,
            ["user"] = new Newtonsoft.Json.Linq.JObject
            {
                ["id"] = TetraServer.AccountId,
                ["nickname"] = nickname ?? "",
                ["avatar"] = avatar ?? "",
                ["resources"] = own?.User.Resource != null ? (Newtonsoft.Json.Linq.JObject)own.User.Resource.DeepClone() : new Newtonsoft.Json.Linq.JObject()
            }
        };
        var message = TetraServer.ChatRoom.Message.Parse(json);
        message.Room = CurrentRoom;
        return message;
    }

    public void InjectBotFakeMessage(string botAccountId, string botNickname, string messageBody, string botAvatar = "")
    {
        if (CurrentRoom == null) return;

        Newtonsoft.Json.Linq.JObject fakeMsgJson = new Newtonsoft.Json.Linq.JObject();
        fakeMsgJson["id"] = System.Guid.NewGuid().ToString();
        fakeMsgJson["type"] = ""; 
        fakeMsgJson["body"] = messageBody;
        fakeMsgJson["timeSpan"] = System.TimeSpan.Zero;

        Newtonsoft.Json.Linq.JObject fakeUserJson = new Newtonsoft.Json.Linq.JObject();
        fakeUserJson["id"] = botAccountId;
        fakeUserJson["nickname"] = botNickname;
        fakeUserJson["avatar"] = botAvatar;
        fakeUserJson["resources"] = new Newtonsoft.Json.Linq.JObject();

        fakeMsgJson["user"] = fakeUserJson;

        TetraServer.ChatRoom.Message botMsg = TetraServer.ChatRoom.Message.Parse(fakeMsgJson);
        localOnlyMessageIds.Add(botMsg.Id);

        Messages.Add(botMsg);
        if (Messages.Count > maxMessages)
            Messages.RemoveAt(0);

        OnMessageReceived?.Invoke(botMsg);
    }

    public void InjectSystemMessage(string messageType, string bodyData = "")
    {
        if (CurrentRoom == null) return;

        Newtonsoft.Json.Linq.JObject fakeMsgJson = new Newtonsoft.Json.Linq.JObject();
        fakeMsgJson["id"] = System.Guid.NewGuid().ToString();
        fakeMsgJson["type"] = messageType; 
        fakeMsgJson["body"] = bodyData;
        fakeMsgJson["timeSpan"] = System.TimeSpan.Zero;

        Newtonsoft.Json.Linq.JObject fakeUserJson = new Newtonsoft.Json.Linq.JObject();
        fakeUserJson["id"] = "system_bot";
        fakeUserJson["nickname"] = "System";
        fakeMsgJson["user"] = fakeUserJson;

        TetraServer.ChatRoom.Message sysMsg = TetraServer.ChatRoom.Message.Parse(fakeMsgJson);
        localOnlyMessageIds.Add(sysMsg.Id);

        Messages.Add(sysMsg);
        if (Messages.Count > maxMessages) Messages.RemoveAt(0);

        OnMessageReceived?.Invoke(sysMsg);
    }
}
