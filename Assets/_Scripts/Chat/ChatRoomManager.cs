using System;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Tetra.Core;

public class ChatRoomManager : MonoBehaviour
{
    public static ChatRoomManager Instance { get; private set; }

    [Header("Settings")]
    [SerializeField] private string globalRoomId = "global_chat"; // تغییر نام برای وضوح
    [SerializeField] private int maxMessages = 50;
    [SerializeField] private float sendCooldown = 1f; // کمی سریع‌تر برای پی‌وی
    [SerializeField] private int maxMessageLength = 200;

    public TetraServer.ChatRoom CurrentRoom { get; private set; }
    public List<TetraServer.ChatRoom.Message> Messages { get; private set; } = new List<TetraServer.ChatRoom.Message>();
    public int OnlineCount { get; private set; }
    public bool IsConnected => CurrentRoom != null;
    
    // متغیر برای تشخیص اینکه در پی‌وی هستیم یا گلوبال
    public bool IsPrivateChat => CurrentRoom != null && CurrentRoom.Id != globalRoomId;

    public event Action<TetraServer.ChatRoom.Message> OnMessageReceived;
    public event Action<int> OnOnlineCountChanged;
    public event Action OnJoined;
    public event Action OnLeft;

    private float lastSendTime;

    void Awake()
    {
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
        // شروع خودکار با چت گلوبال
        //JoinRoom(globalRoomId);
    }

    void OnDestroy()
    {
        LeaveRoom();
    }

    // تغییر متد به حالت پارامتریک برای پذیرش RoomId های مختلف
    public void JoinRoom(string targetRoomId)
    {
        // اگر همین الان در این روم هستیم، کاری نکن
        if (CurrentRoom != null && CurrentRoom.Id == targetRoomId) return;

        // ابتدا از روم فعلی خارج شو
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
                Debug.Log($"Joined chat room: {targetRoomId}");
            }
            else
            {
                Debug.LogError($"Failed to join chat room {targetRoomId}: {result.ErrorMessage}");
            }
        }, gameObject);
    }

    // متد اختصاصی برای ورود به چت خصوصی با یک دوست
    public void JoinPrivateChat(string targetAccountId)
    {
        string myId = TetraServer.AccountId;
        
        // تولید آی‌دی منحصر به فرد بر اساس آلفابت (برای اینکه هر دو نفر به یک آی‌دی برسند)
        string pvId = string.Compare(myId, targetAccountId) < 0 
            ? $"pv_{myId}_{targetAccountId}" 
            : $"pv_{targetAccountId}_{myId}";

        JoinRoom(pvId);
    }

    // متد برای بازگشت سریع به چت گلوبال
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
            onComplete?.Invoke(result.Success);
        });
    }

    public void ReportMessage(TetraServer.ChatRoom.Message message, Action onComplete = null)
    {
        message.Report("Inappropriate content", onComplete);
    }

    private void HandleNewMessage(TetraServer.ChatRoom chatRoom, TetraServer.ChatRoom.Message message)
    {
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