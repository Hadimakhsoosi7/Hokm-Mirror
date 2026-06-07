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
    public List<TetraServer.ChatRoom.Message> Messages { get; private set; } = new List<TetraServer.ChatRoom.Message>();
    public int OnlineCount { get; private set; }
    public bool IsConnected => CurrentRoom != null;

    public bool IsPrivateChat => CurrentRoom != null && CurrentRoom.Id != globalRoomId;

    public event Action<TetraServer.ChatRoom.Message> OnMessageReceived;
    public event Action<int> OnOnlineCountChanged;
    public event Action OnJoined;
    public event Action OnLeft;

    public event Action<int> OnUnreadMessagesChanged;
    public event Action<string, string> OnNewNotificationBanner;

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

        TetraServer.Inbox.OnNewMessage += ShowNotificationBanner;
    }

    void OnDestroy()
    {
        LeaveRoom();
        TetraServer.Inbox.OnNewMessage -= ShowNotificationBanner;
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
        if (!IsConnected)
        {
            onComplete?.Invoke(false);
            return;
        }

        if (Time.time - lastSendTime < sendCooldown)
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

                    // ساخت اطلاعات کاربر برای ضمیمه شدن به نوتیفیکیشن
                    FlexData notifData = new FlexData();
                    if (!string.IsNullOrEmpty(LocalAvatarData))
                    {
                        notifData["AvatarData"] = LocalAvatarData;
                    }

                    string senderSubject = string.IsNullOrEmpty(LocalNickname) ? "پیام جدید" : LocalNickname;

                    TetraServer.Inbox.Send(targetId, senderSubject, message, notifData, (inboxResult) => { });
                }
            }
            onComplete?.Invoke(result.Success);
        });
    }

    public void ReportMessage(TetraServer.ChatRoom.Message message, Action onComplete = null)
    {
        message.Report("Inappropriate content", onComplete);
    }

    private void HandleNewMessage(TetraServer.ChatRoom chatRoom, TetraServer.ChatRoom.Message message)
    {
        // استخراج خودکار اطلاعات بازیکن از روی پیامی که فرستاده تا همیشه به‌روز باشد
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

    private void ShowNotificationBanner(InboxMessage message)
    {
        //int count = TetraServer.Inbox.UnreadMessages;
        //OnUnreadMessagesChanged?.Invoke(count);

        if (IsPrivateChat) return;

        string senderName = message.subject;
        string text = message.body;

        OnNewNotificationBanner?.Invoke(senderName, text);
    }

    public void RefreshUnreadCount()
    {
        //OnUnreadMessagesChanged?.Invoke(TetraServer.Inbox.UnreadMessages);
    }
}