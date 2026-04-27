using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System.Collections.Generic;

public class ChatRoomUI : MonoBehaviour
{
    public static ChatRoomUI Instance { get; private set; }

    [Header("Global Chat Panel")]
    [SerializeField] private GameObject globalChatPanel;
    [SerializeField] private ChatVirtualizedList globalVirtualList;
    [SerializeField] private ScrollRect globalScrollRect;
    [SerializeField] private Button openGlobalBtn;
    [SerializeField] private Button closeGlobalBtn;

    [Header("Private Chat Panel (PV)")]
    [SerializeField] private GameObject privateChatPanel;
    [SerializeField] private ChatVirtualizedList privateVirtualList;
    [SerializeField] private ScrollRect privateScrollRect;
    [SerializeField] private TextMeshProUGUI privateHeaderTitle; // Displays friend's name
    [SerializeField] private Button closePrivateBtn;

    [Header("Common Input Fields")]
    [SerializeField] private TMP_InputField messageInput;
    [SerializeField] private Button sendButton;

    private bool isAtBottom = true;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        // Global Open Button
        if (openGlobalBtn != null) 
            openGlobalBtn.onClick.AddListener(() => ChatRoomManager.Instance.JoinGlobalChat());
        
        // Close buttons trigger LeaveRoom for both panels
        if (closeGlobalBtn != null) 
            closeGlobalBtn.onClick.AddListener(CloseAndLeaveChat);
            
        if (closePrivateBtn != null) 
            closePrivateBtn.onClick.AddListener(CloseAndLeaveChat);

        // Input Setup
        sendButton.onClick.AddListener(OnSendClicked);
        messageInput.onSubmit.AddListener((_) => OnSendClicked());

        // Event Subscriptions
        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.OnMessageReceived += OnNewMessage;
            ChatRoomManager.Instance.OnJoined += OnRoomJoined;
            ChatRoomManager.Instance.OnLeft += OnRoomLeft;

            if (ChatRoomManager.Instance.IsConnected)
            {
                OnRoomJoined();
            }
        }

        // Initially hide all chat panels
        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.OnMessageReceived -= OnNewMessage;
            ChatRoomManager.Instance.OnJoined -= OnRoomJoined;
            ChatRoomManager.Instance.OnLeft -= OnRoomLeft;
        }
    }

    public void OpenChat()
    {
        if (ChatRoomManager.Instance == null) return;

        bool isPV = ChatRoomManager.Instance.IsPrivateChat;
        
        // Activate the correct panel based on Room Type
        globalChatPanel.SetActive(!isPV);
        privateChatPanel.SetActive(isPV);

        // Hide HUD open button while chatting
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(false);

        ScrollToBottom();
    }

    public void CloseAndLeaveChat()
    {
        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);
        
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(true);

        // Leave the current room in Tetra
        ChatRoomManager.Instance.LeaveRoom();
    }

    public void SetHeaderTitle(string title)
    {
        if (privateHeaderTitle != null)
            privateHeaderTitle.text = title;
    }

    private void OnRoomJoined()
    {
        UpdateCurrentList(ChatRoomManager.Instance.Messages);
        OpenChat();
    }

    private void OnRoomLeft()
    {
        UpdateCurrentList(null);
        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(true);
    }

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        CheckIfAtBottom();
        UpdateCurrentList(ChatRoomManager.Instance.Messages);

        if (isAtBottom)
            Invoke(nameof(ScrollToBottom), 0.05f);
    }

    private void UpdateCurrentList(List<TetraServer.ChatRoom.Message> messages)
    {
        if (ChatRoomManager.Instance == null) return;

        if (ChatRoomManager.Instance.IsPrivateChat)
            privateVirtualList.SetData(messages);
        else
            globalVirtualList.SetData(messages);
    }

    private void OnSendClicked()
    {
        string text = messageInput.text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        sendButton.interactable = false;
        ChatRoomManager.Instance.SendMessage(text, (success) =>
        {
            sendButton.interactable = true;
            if (success)
            {
                messageInput.text = "";
                messageInput.ActivateInputField();
            }
        });
    }

    private void CheckIfAtBottom()
    {
        if (ChatRoomManager.Instance == null) return;

        ScrollRect activeScroll = ChatRoomManager.Instance.IsPrivateChat ? privateScrollRect : globalScrollRect;
        if (activeScroll == null) return;
        isAtBottom = activeScroll.verticalNormalizedPosition <= 0.001f;
    }

    private void ScrollToBottom()
    {
        if (ChatRoomManager.Instance == null) return;

        Canvas.ForceUpdateCanvases();
        ScrollRect activeScroll = ChatRoomManager.Instance.IsPrivateChat ? privateScrollRect : globalScrollRect;
        if (activeScroll != null) activeScroll.verticalNormalizedPosition = 0f;
    }
}