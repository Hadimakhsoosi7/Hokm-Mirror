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

    // روم اختصاصی بک‌گراند که همیشه به آن متصلیم تا بفهمیم کی به ما پیام داده
    private TetraServer.ChatRoom notifRoom;

    public List<TetraServer.ChatRoom.Message> Messages { get; private set; } = new List<TetraServer.ChatRoom.Message>();
    public int OnlineCount { get; private set; }
    public bool IsConnected => CurrentRoom != null;
    public bool IsPrivateChat => CurrentRoom != null && CurrentRoom.Id != globalRoomId;

    public event Action<TetraServer.ChatRoom.Message> OnMessageReceived;
    public event Action<int> OnOnlineCountChanged;
    public event Action OnJoined;
    public event Action OnLeft;

    // ایونت جدید برای روشن کردن دایره قرمز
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
        // اجرای سیستم انتظار برای لاگین شدن
        StartCoroutine(WaitAndConnectToNotifChannel());
    }

    private System.Collections.IEnumerator WaitAndConnectToNotifChannel()
    {
        // تا زمانی که آیدی کاربر خالی است (یعنی هنوز لاگین نکرده)، صبر کن
        while (string.IsNullOrEmpty(TetraServer.AccountId))
        {
            yield return new WaitForSeconds(1f); // هر ۱ ثانیه چک می‌کند
        }

        // وقتی از حلقه خارج شد، یعنی کاربر با موفقیت لاگین کرده است
        ConnectToNotificationChannel();
    }

    void OnDestroy()
    {
        LeaveRoom();

        // خروج از روم نوتیفیکیشن در زمان بسته شدن بازی
        if (notifRoom != null)
        {
            notifRoom.OnNewMessage -= HandleNotifMessage;
            notifRoom.Leave(null);
        }
    }

    /// <summary>
    /// **مهم:** این متد را بعد از لاگین موفقیت‌آمیز بازیکن در تترا (وقتی AccountId مقدار گرفت) صدا بزن.
    /// این کار باعث می‌شود بازیکن همیشه گوش‌به‌زنگ پیام‌های جدید باشد.
    /// </summary>
    public void ConnectToNotificationChannel()
    {
        if (string.IsNullOrEmpty(TetraServer.AccountId)) return;

        string myNotifId = $"notif_{TetraServer.AccountId}";

        TetraServer.ChatRoom.Join(myNotifId, (result) =>
        {
            if (result.Success)
            {
                notifRoom = result.Item;
                notifRoom.OnNewMessage += HandleNotifMessage;
                Debug.Log("Connected to Notification Channel.");
            }
        });
    }

    private void HandleNotifMessage(TetraServer.ChatRoom room, TetraServer.ChatRoom.Message message)
    {
        Debug.Log($"[Chat-Notif] Turning on the RED DOT for {message.User.AccountId}!");
        UnreadSenders.Add(message.User.AccountId);

        if (message.User.AccountId == TetraServer.AccountId) return;

        string expectedPv1 = $"pv_{TetraServer.AccountId}_{message.User.AccountId}";
        string expectedPv2 = $"pv_{message.User.AccountId}_{TetraServer.AccountId}";

        bool isInCurrentChat = CurrentRoom != null && (CurrentRoom.Id == expectedPv1 || CurrentRoom.Id == expectedPv2);
        Debug.Log($"[Chat-Notif] Are we already in PV chat with them? {isInCurrentChat}");

        if (isInCurrentChat) return;

        Debug.Log($"[Chat-Notif] Turning on the RED DOT!");
        OnUnreadPrivateMessage?.Invoke(message.User.AccountId);
    }

    public void MarkAsRead(string accountId)
    {
        if (UnreadSenders.Contains(accountId))
        {
            UnreadSenders.Remove(accountId);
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
                Debug.LogError($"Failed to join chat room {targetRoomId}: {result.ErrorMessage}");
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

        CurrentRoom.SendMessage(message, (result) =>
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

    // متد جدید برای تلنگر زدن به روم نوتیفیکیشن طرف مقابل
    private void SendPingToUser(string targetAccountId)
    {
        string targetNotifId = $"notif_{targetAccountId}";

        TetraServer.ChatRoom.Join(targetNotifId, (res) =>
        {
            if (res.Success)
            {
                // یک پیام ساده می‌فرستیم که طرف مقابل متوجه شود
                res.Item.SendMessage("ping", "new_pv_msg", (sendRes) =>
                {
                    // سریع از روم نوتیفیکیشن او خارج می‌شویم که حافظه اشغال نشود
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
}