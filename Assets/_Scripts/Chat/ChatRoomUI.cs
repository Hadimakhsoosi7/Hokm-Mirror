using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System.Collections;

public class ChatRoomUI : MonoBehaviour
{
    public static ChatRoomUI Instance { get; private set; }

    [Header("Global Chat Panel")]
    [SerializeField] private GameObject globalChatPanel;

    // ---> تغییر خط زیر <---
    [SerializeField] private ChatScrollerController globalAdapter;

    [SerializeField] private Button openGlobalBtn;
    [SerializeField] private Button closeGlobalBtn;
    [SerializeField] private TMP_InputField globalMessageInput;
    [SerializeField] private Button globalSendButton;

    [Header("Private Chat Panel (PV)")]
    [SerializeField] private GameObject privateChatPanel;

    // ---> تغییر خط زیر <---
    [SerializeField] private ChatScrollerController privateAdapter;

    [SerializeField] private TextMeshProUGUI privateHeaderTitle;
    [SerializeField] private Button closePrivateBtn;
    [SerializeField] private TMP_InputField privateMessageInput;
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
        if (globalMessageInput != null) globalMessageInput.onSubmit.AddListener((_) => OnSendClicked(false));

        if (privateSendButton != null) privateSendButton.onClick.AddListener(() => OnSendClicked(true));
        if (privateMessageInput != null) privateMessageInput.onSubmit.AddListener((_) => OnSendClicked(true));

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

        globalChatPanel?.SetActive(false);
        privateChatPanel?.SetActive(false);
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
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(false);
    }

    public void CloseChatUI()
    {
        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);

        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(true);

        ChatRoomManager.Instance.LeaveRoom();
    }

    public void LeaveCurrentRoom()
    {
        CloseChatUI();
        ChatRoomManager.Instance.LeaveRoom();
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

        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);
    }

    private void OnRoomJoined()
    {
        if (ChatRoomManager.Instance == null) return;

        bool isPV = ChatRoomManager.Instance.IsPrivateChat;

        globalChatPanel.SetActive(!isPV);
        privateChatPanel.SetActive(isPV);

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
        TMP_InputField activeInput = isPrivate ? privateMessageInput : globalMessageInput;
        Button activeSendBtn = isPrivate ? privateSendButton : globalSendButton;

        if (activeInput == null || activeSendBtn == null) return;

        string text = activeInput.text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        activeSendBtn.interactable = false;

        if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);
        sendTimeoutCoroutine = StartCoroutine(ResetSendButtonTimeout(activeSendBtn));

        ChatRoomManager.Instance.SendMessage(text, (success) =>
        {
            if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);

            if (activeSendBtn != null) activeSendBtn.interactable = true;

            if (success && activeInput != null)
            {
                activeInput.text = "";
                activeInput.ActivateInputField();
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
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(false);

        if (privateHeaderUsername != null)
            privateHeaderUsername.text = targetUsername;

        if (privateHeaderAvatar != null && targetAvatar != null)
            privateHeaderAvatar.sprite = targetAvatar;

        ChatRoomManager.Instance.JoinPrivateChat(targetAccountId);
    }
}