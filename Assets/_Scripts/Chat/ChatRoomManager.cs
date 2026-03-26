using System;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Tetra.Core;

public class ChatRoomManager : MonoBehaviour
{
    public static ChatRoomManager Instance { get; private set; }

    [Header("Settings")]
    [SerializeField] private string roomId = "global_chat";
    [SerializeField] private int maxMessages = 50;
    [SerializeField] private float sendCooldown = 2f;

    [Header("Popup")]
    [SerializeField] private MessageMenuPopup messageMenuPopup;

    public TetraServer.ChatRoom CurrentRoom { get; private set; }
    public List<TetraServer.ChatRoom.Message> Messages { get; private set; } = new List<TetraServer.ChatRoom.Message>();
    public int OnlineCount { get; private set; }
    public bool IsConnected => CurrentRoom != null;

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
        JoinRoom();
    }

    void OnDestroy()
    {
        LeaveRoom();
    }

    public void JoinRoom()
    {
        if (IsConnected) return;

        TetraServer.ChatRoom.Join(roomId, (result) =>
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
                Debug.Log("Joined chat room successfully");
            }
            else
            {
                Debug.LogError($"Failed to join chat room: {result.ErrorMessage}");
            }
        }, gameObject);
    }

    public void LeaveRoom()
    {
        if (!IsConnected) return;

        CurrentRoom.OnNewMessage -= HandleNewMessage;
        CurrentRoom.OnChangeOnlines -= HandleOnlineCountChanged;

        CurrentRoom.Leave((result) =>
        {
            CurrentRoom = null;
            OnLeft?.Invoke();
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
            Debug.LogWarning("Message sent too quickly");
            onComplete?.Invoke(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(message) || message.Length > 200)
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

    public void ShowMessageMenu(Action onReport, Action onProfile)
    {
        if (messageMenuPopup != null)
        {
            messageMenuPopup.Show(onReport, onProfile);
        }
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
