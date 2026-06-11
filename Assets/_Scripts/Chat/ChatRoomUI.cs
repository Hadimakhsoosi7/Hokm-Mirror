using System.Collections;
using Tetra;
using TMPro;
using UMI;
using UnityEngine;
using UnityEngine.UI;

public class ChatRoomUI : MonoBehaviour
{
    public static ChatRoomUI Instance { get; private set; }

    [Header("Notification - Red Dot")]
    [SerializeField] private GameObject mainChatRedDot;

    [Header("Global Chat Panel")]
    [SerializeField] private GameObject globalChatPanel;
    [SerializeField] private ChatScrollerController globalAdapter;
    [SerializeField] private Button openGlobalBtn;
    [SerializeField] private Button closeGlobalBtn;
    [SerializeField] private MobileInputField globalMessageInput;
    [SerializeField] private Button globalSendButton;

    [Header("Private Chat Panel (PV)")]
    [SerializeField] private GameObject privateChatPanel;
    [SerializeField] private ChatScrollerController privateAdapter;
    [SerializeField] private TextMeshProUGUI privateHeaderTitle;
    [SerializeField] private Button closePrivateBtn;
    [SerializeField] private MobileInputField privateMessageInput;
    [SerializeField] private Button privateSendButton;

    [Header("Private Chat Header Info")]
    [SerializeField] private Image privateHeaderAvatar;
    [SerializeField] private TextMeshProUGUI privateHeaderUsername;

    private Coroutine sendTimeoutCoroutine;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        MobileInput.Init();
    }

    void Start()
    {
        if (openGlobalBtn != null)
            openGlobalBtn.onClick.AddListener(() => {
                OpenChat();
                ChatRoomManager.Instance.JoinGlobalChat();
            });

        if (closeGlobalBtn != null) closeGlobalBtn.onClick.AddListener(CloseChatUI);
        if (closePrivateBtn != null) closePrivateBtn.onClick.AddListener(CloseChatUI);

        if (globalSendButton != null) globalSendButton.onClick.AddListener(() => OnSendClicked(false));
        if (privateSendButton != null) privateSendButton.onClick.AddListener(() => OnSendClicked(true));

        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.OnMessageReceived += OnNewMessage;
            ChatRoomManager.Instance.OnJoined += OnRoomJoined;
            ChatRoomManager.Instance.OnLeft += OnRoomLeft;

            ChatRoomManager.Instance.OnUnreadPrivateMessage += HandleUnreadPrivateMessage;

            if (ChatRoomManager.Instance.IsConnected)
            {
                OnRoomJoined();
            }
        }

        globalChatPanel?.SetActive(false);
        privateChatPanel?.SetActive(false);

        UpdateRedDot(false);
    }

    void OnDestroy()
    {
        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.OnMessageReceived -= OnNewMessage;
            ChatRoomManager.Instance.OnJoined -= OnRoomJoined;
            ChatRoomManager.Instance.OnLeft -= OnRoomLeft;

            ChatRoomManager.Instance.OnUnreadPrivateMessage -= HandleUnreadPrivateMessage;
        }
    }

    public void OpenChat()
    {
        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = false;
        }
    }

    public void CloseChatUI()
    {
        ClosePanelWithAnimation(globalChatPanel);
        ClosePanelWithAnimation(privateChatPanel);

        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = true;
        }

        ChatRoomManager.Instance.LeaveRoom();
    }

    public void LeaveCurrentRoom()
    {
        CloseChatUI();
    }

    public void SetHeaderTitle(string title)
    {
        if (privateHeaderTitle != null)
            privateHeaderTitle.text = title;
    }

    private void OnRoomLeft()
    {
        if (globalAdapter != null) globalAdapter.SetMessages(new System.Collections.Generic.List<TetraServer.ChatRoom.Message>());
        if (privateAdapter != null) privateAdapter.SetMessages(new System.Collections.Generic.List<TetraServer.ChatRoom.Message>());
    }

    private void OnRoomJoined()
    {
        if (ChatRoomManager.Instance == null) return;

        bool isPV = ChatRoomManager.Instance.IsPrivateChat;

        if (isPV)
        {
            ClosePanelWithAnimation(globalChatPanel);
            if (privateChatPanel != null) privateChatPanel.SetActive(true);
        }
        else
        {
            ClosePanelWithAnimation(privateChatPanel);
            if (globalChatPanel != null) globalChatPanel.SetActive(true);
        }

        UpdateCurrentList(ChatRoomManager.Instance.Messages);
    }

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        UpdateCurrentList(ChatRoomManager.Instance.Messages);
    }

    private void UpdateCurrentList(System.Collections.Generic.List<TetraServer.ChatRoom.Message> messages)
    {
        if (ChatRoomManager.Instance == null) return;

        var messagesCopy = new System.Collections.Generic.List<TetraServer.ChatRoom.Message>(messages);

        if (ChatRoomManager.Instance.IsPrivateChat)
            privateAdapter?.SetMessages(messagesCopy);
        else
            globalAdapter?.SetMessages(messagesCopy);
    }

    private void OnSendClicked(bool isPrivate)
    {
        MobileInputField activeInput = isPrivate ? privateMessageInput : globalMessageInput;
        Button activeSendBtn = isPrivate ? privateSendButton : globalSendButton;

        if (activeInput == null || activeSendBtn == null) return;

        string text = activeInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        activeInput.Text = "";
        activeInput.SetFocus(true);

        activeSendBtn.interactable = false;

        if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);
        sendTimeoutCoroutine = StartCoroutine(ResetSendButtonTimeout(activeSendBtn));

        ChatRoomManager.Instance.SendMessage(text, (success) =>
        {
            if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);

            if (activeSendBtn != null) activeSendBtn.interactable = true;

            if (!success && activeInput != null)
            {
                activeInput.Text = text;
                activeInput.SetFocus(true);
            }
        });
    }

    private IEnumerator ResetSendButtonTimeout(Button sendBtn)
    {
        yield return new WaitForSeconds(3f);
        if (sendBtn != null) sendBtn.interactable = true;
    }

    public void OpenPrivateChat(string targetAccountId, string targetUsername, Sprite targetAvatar = null)
    {
        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = false;
        }

        if (privateHeaderUsername != null)
            privateHeaderUsername.text = targetUsername;

        if (privateHeaderAvatar != null && targetAvatar != null)
            privateHeaderAvatar.sprite = targetAvatar;

        UpdateRedDot(false);

        ChatRoomManager.Instance.JoinPrivateChat(targetAccountId);
    }

    private void ClosePanelWithAnimation(GameObject panel)
    {
        if (panel == null || !panel.activeSelf) return;

        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg != null && !cg.interactable) return;

        AutoPanelAnimator animator = panel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
        {
            animator.ClosePanel();
        }
        else
        {
            panel.SetActive(false);
        }
    }

    private void HandleUnreadPrivateMessage(string senderAccountId)
    {
        UpdateRedDot(true); // دایره اصلی منو روشن می‌شود
    }

    public void UpdateRedDot(bool hasUnreadMessages)
    {
        if (mainChatRedDot != null)
        {
            mainChatRedDot.SetActive(hasUnreadMessages);
        }
    }
}