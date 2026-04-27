using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using System.Collections.Generic;
using System.Collections;

public class ChatRoomUI : MonoBehaviour
{
    public static ChatRoomUI Instance { get; private set; }

    [Header("Global Chat Panel")]
    [SerializeField] private GameObject globalChatPanel;
    [SerializeField] private ChatVirtualizedList globalVirtualList;
    [SerializeField] private ScrollRect globalScrollRect;
    [SerializeField] private Button openGlobalBtn;
    [SerializeField] private Button closeGlobalBtn;
    [SerializeField] private TMP_InputField globalMessageInput; // اضافه شد
    [SerializeField] private Button globalSendButton; // اضافه شد

    [Header("Private Chat Panel (PV)")]
    [SerializeField] private GameObject privateChatPanel;
    [SerializeField] private ChatVirtualizedList privateVirtualList;
    [SerializeField] private ScrollRect privateScrollRect;
    [SerializeField] private TextMeshProUGUI privateHeaderTitle;
    [SerializeField] private Button closePrivateBtn;
    [SerializeField] private TMP_InputField privateMessageInput; // اضافه شد
    [SerializeField] private Button privateSendButton; // اضافه شد

    private bool isAtBottom = true;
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

        // بایند کردن دکمه‌های ارسال گلوبال
        if (globalSendButton != null) globalSendButton.onClick.AddListener(() => OnSendClicked(false));
        if (globalMessageInput != null) globalMessageInput.onSubmit.AddListener((_) => OnSendClicked(false));

        // بایند کردن دکمه‌های ارسال خصوصی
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
        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(false);
    }

    public void CloseChatUI()
    {
        globalChatPanel.SetActive(false);
        privateChatPanel.SetActive(false);

        if (openGlobalBtn != null) openGlobalBtn.gameObject.SetActive(true);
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
        if (globalVirtualList != null) globalVirtualList.ClearAndReset();
        if (privateVirtualList != null) privateVirtualList.ClearAndReset();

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
        StartCoroutine(ScrollToBottomRoutine());
    }

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        CheckIfAtBottom();
        UpdateCurrentList(ChatRoomManager.Instance.Messages);

        if (isAtBottom)
            StartCoroutine(ScrollToBottomRoutine());
    }

    private void UpdateCurrentList(List<TetraServer.ChatRoom.Message> messages)
    {
        if (ChatRoomManager.Instance == null) return;

        if (ChatRoomManager.Instance.IsPrivateChat)
            privateVirtualList.SetData(messages);
        else
            globalVirtualList.SetData(messages);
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

            // جلوگیری از خطای Null اگر کامپوننت پاک شده باشد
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

    private void CheckIfAtBottom()
    {
        if (ChatRoomManager.Instance == null) return;

        ScrollRect activeScroll = ChatRoomManager.Instance.IsPrivateChat ? privateScrollRect : globalScrollRect;
        if (activeScroll == null) return;
        isAtBottom = activeScroll.verticalNormalizedPosition <= 0.001f;
    }

    private IEnumerator ScrollToBottomRoutine()
    {
        yield return new WaitForEndOfFrame();

        if (ChatRoomManager.Instance == null) yield break;

        Canvas.ForceUpdateCanvases();
        ScrollRect activeScroll = ChatRoomManager.Instance.IsPrivateChat ? privateScrollRect : globalScrollRect;
        if (activeScroll != null) activeScroll.verticalNormalizedPosition = 0f;
    }
}
