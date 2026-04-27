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
    [SerializeField] private ChatVirtualizedList virtualList;

    [Header("Input")]
    [SerializeField] private TMP_InputField messageInput;
    [SerializeField] private Button sendButton;

    private bool isAtBottom = true;

    void Start()
    {
        openChatButton.onClick.AddListener(OpenChat);
        closeChatButton.onClick.AddListener(CloseChat);
        sendButton.onClick.AddListener(OnSendClicked);

        messageInput.onSubmit.AddListener((_) => OnSendClicked());

        ChatRoomManager.Instance.OnMessageReceived += OnNewMessage;
        ChatRoomManager.Instance.OnJoined += OnRoomJoined;
        ChatRoomManager.Instance.OnLeft += OnRoomLeft;

        if (ChatRoomManager.Instance.IsConnected)
        {
            OnRoomJoined();
        }

        chatPanel.SetActive(false);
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
        chatPanel.SetActive(true);
        openChatButton.gameObject.SetActive(false);
        ScrollToBottom();
    }

    public void CloseChat()
    {
        chatPanel.SetActive(false);
        openChatButton.gameObject.SetActive(true);
    }

    private void OnRoomJoined()
    {
        virtualList.SetData(ChatRoomManager.Instance.Messages);
        Invoke(nameof(ScrollToBottom), 0.05f);
    }

    private void OnRoomLeft()
    {
        virtualList.SetData(null);
    }

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        CheckIfAtBottom();

        virtualList.SetData(ChatRoomManager.Instance.Messages);

        if (isAtBottom)
            Invoke(nameof(ScrollToBottom), 0.05f);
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
        if (scrollRect == null) return;
        isAtBottom = scrollRect.verticalNormalizedPosition <= 0.001f;
    }

    private void ScrollToBottom()
    {
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }
}