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
                    int lastProcessedCount = PlayerPrefs.GetInt("Chat_NotifProcessedCount", 0);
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

                    PlayerPrefs.SetInt("Chat_NotifProcessedCount", currentMessageCount);
                    PlayerPrefs.Save();
                }

                Debug.Log("Connected to Notification Channel.");
            }
        });
    }

    private void HandleNotifMessage(TetraServer.ChatRoom room, TetraServer.ChatRoom.Message message)
    {
        if (message.User == null) return;
        if (message.User.AccountId == TetraServer.AccountId) return;

        Debug.Log("[Chat-Notif] Unread private message received.");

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
        if (CurrentRoom != null && CurrentRoom.Id == targetRoomId) return;

        if (IsConnected)
        {
            LeaveRoom(() => ActualJoin(targetRoomId));
        }
        else
        {
            ActualJoin(targetRoomId);
        }
    }

    private void ActualJoin(string targetRoomId)
    {
        TetraServer.ChatRoom.Join(targetRoomId, (result) =>
        {
            if (result.Success)
            {
                CurrentRoom = result.Item;
                Messages.Clear();
                Messages.AddRange(CurrentRoom.messages);
                OnlineCount = CurrentRoom.Onlines;

                CurrentRoom.OnNewMessage += HandleNewMessage;
                CurrentRoom.OnChangeOnlines += HandleOnlineCountChanged;

                OnJoined?.Invoke();
                OnOnlineCountChanged?.Invoke(OnlineCount);
            }
            else
            {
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
        if (!IsConnected)
        {
            onComplete?.Invoke();
            return;
        }

        CurrentRoom.OnNewMessage -= HandleNewMessage;
        CurrentRoom.OnChangeOnlines -= HandleOnlineCountChanged;

        CurrentRoom.Leave((result) =>
        {
            CurrentRoom = null;
            OnLeft?.Invoke();
            onComplete?.Invoke();
        });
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

        CurrentRoom.SendMessage(messageType, message, (result) =>
        {
            if (result.Success && IsPrivateChat)
            {
                string[] parts = CurrentRoom.Id.Split('_');
                if (parts.Length == 3)
                {
                    string myId = TetraServer.AccountId;
                    string targetId = (parts[1] == myId) ? parts[2] : parts[1];

                    SendPingToUser(targetId);
                }
            }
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
        message.Report("Inappropriate content", onComplete);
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
        PlayerPrefs.SetString("Chat_UnreadSenders", data);
        PlayerPrefs.Save();
    }

    private void LoadUnreadSenders()
    {
        UnreadSenders.Clear();
        string data = PlayerPrefs.GetString("Chat_UnreadSenders", "");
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

        Messages.Add(sysMsg);
        if (Messages.Count > maxMessages) Messages.RemoveAt(0);

        OnMessageReceived?.Invoke(sysMsg);
    }
}
