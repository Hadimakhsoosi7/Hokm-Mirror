using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;

public class ChatRoomUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject chatPanel;
    [SerializeField] private Button openChatButton;
    [SerializeField] private Button closeChatButton;

    [Header("Messages")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject messagePrefab; // ChatMessageUI prefab
    [SerializeField] private int maxVisibleMessages = 50;

    [Header("Input")]
    [SerializeField] private TMP_InputField messageInput;
    [SerializeField] private Button sendButton;

    [Header("Info")]
    [SerializeField] private TextMeshProUGUI onlineCountText;
    [SerializeField] private TextMeshProUGUI connectionStatusText;

    [Header("Settings")]
    [SerializeField] private float autoScrollThreshold = 50f;

    private List<ChatMessageUI> messageUIPool = new List<ChatMessageUI>();
    private bool isAtBottom = true;

    void Start()
    {
        // دکمه‌ها
        openChatButton.onClick.AddListener(OpenChat);
        closeChatButton.onClick.AddListener(CloseChat);
        sendButton.onClick.AddListener(OnSendClicked);

        // Enter key
        messageInput.onSubmit.AddListener((_) => OnSendClicked());

        // اشتراک در event ها
        ChatRoomManager.Instance.OnMessageReceived += OnNewMessage;
        ChatRoomManager.Instance.OnOnlineCountChanged += OnOnlineChanged;
        ChatRoomManager.Instance.OnJoined += OnRoomJoined;
        ChatRoomManager.Instance.OnLeft += OnRoomLeft;

        // اگر قبلاً وصل شده
        if (ChatRoomManager.Instance.IsConnected)
        {
            OnRoomJoined();
            LoadExistingMessages();
        }

        chatPanel.SetActive(false);
        UpdateConnectionStatus();
    }

    void OnDestroy()
    {
        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.OnMessageReceived -= OnNewMessage;
            ChatRoomManager.Instance.OnOnlineCountChanged -= OnOnlineChanged;
            ChatRoomManager.Instance.OnJoined -= OnRoomJoined;
            ChatRoomManager.Instance.OnLeft -= OnRoomLeft;
        }
    }

    // ============== Panel Open/Close ==============

    public void OpenChat()
    {
        chatPanel.SetActive(true);
        openChatButton.gameObject.SetActive(false);
        ScrollToBottom();
    }

    public void CloseChat()
    {
        chatPanel.SetActive(false);
        openChatButton.gameObject.SetActive(true);
    }

    // ============== Room Events ==============

    private void OnRoomJoined()
    {
        UpdateConnectionStatus();
        LoadExistingMessages();
    }

    private void OnRoomLeft()
    {
        UpdateConnectionStatus();
        ClearAllMessages();
    }

    private void OnOnlineChanged(int count)
    {
        if (onlineCountText != null)
            onlineCountText.text = $"{count} آنلاین";
    }

    // ============== Messages ==============

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        CheckIfAtBottom();
        AddMessageUI(msg);

        if (isAtBottom)
            Invoke(nameof(ScrollToBottom), 0.05f);
    }

    private void LoadExistingMessages()
    {
        ClearAllMessages();

        foreach (var msg in ChatRoomManager.Instance.Messages)
        {
            AddMessageUI(msg);
        }

        Invoke(nameof(ScrollToBottom), 0.1f);
    }

    private void AddMessageUI(TetraServer.ChatRoom.Message msg)
    {
        // حذف قدیمی‌ترین اگر زیاد شد
        if (messageUIPool.Count >= maxVisibleMessages)
        {
            Destroy(messageUIPool[0].gameObject);
            messageUIPool.RemoveAt(0);
        }

        GameObject go = Instantiate(messagePrefab, content);
        ChatMessageUI ui = go.GetComponent<ChatMessageUI>();

        bool isMyMessage = msg.User.AccountId == TetraServer.AccountId;
        ui.Setup(msg, isMyMessage);

        messageUIPool.Add(ui);
    }

    private void ClearAllMessages()
    {
        foreach (var ui in messageUIPool)
        {
            if (ui != null) Destroy(ui.gameObject);
        }
        messageUIPool.Clear();
    }

    // ============== Send ==============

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

    // ============== Scroll ==============

    private void CheckIfAtBottom()
    {
        if (scrollRect == null) return;
        isAtBottom = scrollRect.verticalNormalizedPosition < 0.05f;
    }

    private void ScrollToBottom()
    {
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }

    // ============== Status ==============

    private void UpdateConnectionStatus()
    {
        if (connectionStatusText == null) return;

        if (ChatRoomManager.Instance.IsConnected)
        {
            connectionStatusText.text = "متصل";
            connectionStatusText.color = Color.green;
        }
        else
        {
            connectionStatusText.text = "قطع";
            connectionStatusText.color = Color.red;
        }
    }
}
