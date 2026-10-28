using System.Collections;
using Tetra;
using TMPro;
using UMI;
using UnityEngine;
using UnityEngine.UI;

public class ChatRoomUI : MonoBehaviour
{
    private string pendingInviteText = "";
    private readonly string[] randomGoodbyes = new string[]
    {
        "بازی خیلی خوبی بود، خسته نباشید!",
        "خداحافظ همگی!",
        "دمتون گرم، خدانگهدار",
    };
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
    [SerializeField] private SocialFooterUI socialFooter;
    private bool embeddedGlobalVisible;

    public void SetEmbeddedGlobalVisible(bool visible)
    {
        embeddedGlobalVisible = visible;
        if (!visible && globalMessageInput != null) globalMessageInput.SetFocus(false);
        if (globalChatPanel != null) globalChatPanel.SetActive(visible);
    }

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

    // NEW: متغیرهای اختصاصی برای پنل چت بعد از بازی
    [Header("Match Chat Panel (End Game)")]
    [SerializeField] private GameObject matchChatPanel;
    [SerializeField] private GameObject matchFooterPanel;
    [SerializeField] private ChatScrollerController matchAdapter;
    [SerializeField] private Button closeMatchBtn;
    [SerializeField] private MobileInputField matchMessageInput;
    [SerializeField] private Button matchSendButton;

    private string preparedMatchChatId;
    private bool matchChatOpenRequested;
    public bool IsMatchChatOpen => matchChatOpenRequested &&
        matchChatPanel != null && matchChatPanel.activeInHierarchy;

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
        foreach (var input in new[] { globalMessageInput, privateMessageInput, matchMessageInput })
            if (input != null) input.IsManualHideControl = true;
        BindComposer(globalSendButton, globalAdapter);
        BindComposer(privateSendButton, privateAdapter);
        BindComposer(matchSendButton, matchAdapter);
        if (globalMessageInput != null && globalSendButton != null)
        {
            var composer = globalSendButton.transform.parent as RectTransform;
            globalMessageInput.TouchFocusScope = composer;
            var adjuster = GetComponent<MopsicusKeyboardAdjuster>();
            if (adjuster != null && FooterMenu.Instance != null)
                adjuster.AlignWithNavigationFooter(FooterMenu.Instance.footerContainer);
        }
        if (openGlobalBtn != null)
            openGlobalBtn.onClick.AddListener(() => {
                OpenChat();
                ChatRoomManager.Instance.JoinGlobalChat();
            });

        if (closeGlobalBtn != null) closeGlobalBtn.onClick.AddListener(CloseChatUI);
        if (closePrivateBtn != null) closePrivateBtn.onClick.AddListener(CloseChatUI);

        if (closeMatchBtn != null) closeMatchBtn.onClick.AddListener(OnCloseMatchClicked);

        if (globalSendButton != null) globalSendButton.onClick.AddListener(() => OnSendClicked(globalMessageInput, globalSendButton));
        if (privateSendButton != null) privateSendButton.onClick.AddListener(() => OnSendClicked(privateMessageInput, privateSendButton));

        // NEW: بایند کردن دکمه ارسال پیام در چت مچ
        if (matchSendButton != null) matchSendButton.onClick.AddListener(() => OnSendClicked(matchMessageInput, matchSendButton));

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

        if (globalChatPanel != null) globalChatPanel.SetActive(socialFooter != null && embeddedGlobalVisible);
        if (privateChatPanel != null) privateChatPanel.SetActive(false);
        if (matchChatPanel != null) matchChatPanel.SetActive(false);
        if (matchFooterPanel != null) matchFooterPanel.SetActive(false);

        bool hasUnread = ChatRoomManager.Instance != null && ChatRoomManager.Instance.UnreadSenders.Count > 0;
        UpdateRedDot(hasUnread);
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
        if (socialFooter != null) socialFooter.RevealGlobalChat();
        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = false;
        }
    }

    public void CloseChatUI()
    {
        matchChatOpenRequested = false;
        if (globalMessageInput != null) globalMessageInput.SetFocus(false);
        if (privateMessageInput != null) privateMessageInput.SetFocus(false);
        if (matchMessageInput != null) matchMessageInput.SetFocus(false);

        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        ClosePanelWithAnimation(globalChatPanel);
        ClosePanelWithAnimation(privateChatPanel);
        ClosePanelWithAnimation(matchChatPanel);
        ClosePanelWithAnimation(matchFooterPanel);

        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = true;
        }

        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.LeaveRoom();
        }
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
        if (matchAdapter != null) matchAdapter.SetMessages(new System.Collections.Generic.List<TetraServer.ChatRoom.Message>()); // NEW: ریست کردن اسکرولر مچ
    }

    private void OnRoomJoined()
    {
        if (ChatRoomManager.Instance == null) return;

        bool isPV = ChatRoomManager.Instance.IsPrivateChat;
        bool isMatch = ChatRoomManager.Instance.IsMatchChat;

        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        ClosePanelWithAnimation(globalChatPanel);
        ClosePanelWithAnimation(privateChatPanel);
        ClosePanelWithAnimation(matchChatPanel);
        ClosePanelWithAnimation(matchFooterPanel);

        if (isPV)
        {
            if (privateChatPanel != null) privateChatPanel.SetActive(true);
        }
        else if (isMatch)
        {
            if (matchChatOpenRequested)
            {
                if (matchChatPanel != null) matchChatPanel.SetActive(true);
                if (matchFooterPanel != null) matchFooterPanel.SetActive(true);
                if (MatchVoiceController.Instance != null)
                    MatchVoiceController.Instance.ActivateVoiceChatInScene(
                        preparedMatchChatId.StartsWith("match_") ? preparedMatchChatId.Substring(6) : preparedMatchChatId);
            }
        }
        else
        {
            if (globalChatPanel != null) globalChatPanel.SetActive(socialFooter == null || embeddedGlobalVisible);
        }

        UpdateCurrentList(ChatRoomManager.Instance.Messages);

        StartCoroutine(ApplyPendingTextRoutine());
    }

    private void OnCloseMatchClicked()
    {
        CloseChatUI();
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
        {
            if (privateAdapter != null) privateAdapter.SetMessages(messagesCopy);
        }
        else if (ChatRoomManager.Instance.IsMatchChat)
        {
            if (matchAdapter != null) matchAdapter.SetMessages(messagesCopy);
        }
        else
        {
            if (globalAdapter != null) globalAdapter.SetMessages(messagesCopy);
        }
    }


    private static void BindComposer(Button send, ChatScrollerController adapter)
    {
        if (send == null || adapter == null) return;
        var composer = send.GetComponentInParent<ChatComposerView>(true);
        if (composer != null) composer.BindScroll(() => adapter.IsAwayFromLatest, adapter.ScrollToBottom);
    }

    private void OnSendClicked(MobileInputField activeInput, Button activeSendBtn)
    {
        if (activeInput == null || activeSendBtn == null) return;
        if (!ChatPhoneAccess.RequestSendPermission())
        {
            activeInput.SetFocus(false);
            return;
        }

        string text = activeInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var adapter = activeSendBtn == globalSendButton ? globalAdapter :
            activeSendBtn == privateSendButton ? privateAdapter : matchAdapter;
        if (adapter != null) adapter.FollowNextSentMessage();

        activeInput.Text = "";
        activeInput.SetFocus(true);

        activeSendBtn.interactable = false;

        if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);
        sendTimeoutCoroutine = StartCoroutine(ResetSendButtonTimeout(activeSendBtn));

        ChatRoomManager.Instance.SendMessage(text, (success) =>
        {
            // اگر آبجکت در این فاصله از بین رفته بود، کالبک را رها کن
            if (this == null) return;

            if (sendTimeoutCoroutine != null) StopCoroutine(sendTimeoutCoroutine);

            if (activeSendBtn != null) activeSendBtn.interactable = true;

            if (!success && activeInput != null)
            {
                if (adapter != null) adapter.CancelFollowSentMessage();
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
        if (openGlobalBtn != null) openGlobalBtn.interactable = false;

        if (privateHeaderUsername != null) privateHeaderUsername.text = targetUsername;
        if (privateHeaderAvatar != null && targetAvatar != null) privateHeaderAvatar.sprite = targetAvatar;

        UpdateRedDot(false);

        ChatRoomManager.Instance.JoinPrivateChat(targetAccountId);
    }

    public void PrepareMatchChat(string matchId)
    {
        preparedMatchChatId = matchId;
        matchChatOpenRequested = false;
        if (matchChatPanel != null) matchChatPanel.SetActive(false);
        if (matchFooterPanel != null) matchFooterPanel.SetActive(false);
        if (ChatRoomManager.Instance != null)
            ChatRoomManager.Instance.JoinMatchChat(matchId);
    }

    public void OpenPreparedMatchChat()
    {
        if (string.IsNullOrEmpty(preparedMatchChatId)) return;
        OpenMatchChat(preparedMatchChatId);
    }

    public void OpenMatchChat(string matchId)
    {
        if (ChatRoomManager.Instance == null) return;
        preparedMatchChatId = matchId;
        matchChatOpenRequested = true;
        UpdateRedDot(false);
        if (ChatRoomManager.Instance.IsConnected && ChatRoomManager.Instance.IsMatchChat &&
            ChatRoomManager.Instance.CurrentRoom.Id == (matchId.StartsWith("match_") ? matchId : $"match_{matchId}"))
            OnRoomJoined();
        else
            ChatRoomManager.Instance.JoinMatchChat(matchId);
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
        UpdateRedDot(true);
    }

    public void UpdateRedDot(bool hasUnreadMessages)
    {
        if (mainChatRedDot != null)
        {
            mainChatRedDot.SetActive(hasUnreadMessages);
        }
    }

    // 🟢 متد جدید برای ثبت دعوت‌نامه و باز کردن چت
    public void OpenChatWithInvite(string roomCode)
    {
        pendingInviteText = $"[INVITE]:{roomCode}";

        OpenChat();

        // بررسی اتصال به چت
        if (ChatRoomManager.Instance != null && !ChatRoomManager.Instance.IsConnected)
        {
            // اگر وصل نیستیم، دستور اتصال را می‌دهیم. 
            // بعد از اتصال موفق، خود سیستم تابع OnRoomJoined را صدا می‌زند.
            ChatRoomManager.Instance.JoinGlobalChat();
        }
        else
        {
            // اگر از قبل وصل بودیم، خودمان دستی پنل‌ها را روشن می‌کنیم و متن را می‌نویسیم
            ShowActiveChatPanel();
            StartCoroutine(ApplyPendingTextRoutine());
        }
    }

    // متد کمکی برای نمایش پنل
    private void ShowActiveChatPanel()
    {
        if (ChatRoomManager.Instance == null) return;
        bool isPV = ChatRoomManager.Instance.IsPrivateChat;
        bool isMatch = ChatRoomManager.Instance.IsMatchChat;

        if (isPV && privateChatPanel != null) privateChatPanel.SetActive(true);
        else if (isMatch)
        {
            if (matchChatOpenRequested)
            {
                if (matchChatPanel != null) matchChatPanel.SetActive(true);
                if (matchFooterPanel != null) matchFooterPanel.SetActive(true);
            }
        }
        else if (globalChatPanel != null) globalChatPanel.SetActive(true);
    }

    // 🟢 کوروتین نهایی برای تزریق بی‌نقص متن به اینپوت فیلد
    private IEnumerator ApplyPendingTextRoutine()
    {
        if (string.IsNullOrEmpty(pendingInviteText)) yield break;

        yield return null; 
        yield return null; 

        // پیدا کردن پنل روشن و تزریق متن (هم به UMI و هم به TMP_InputField پایه برای اطمینان ۱۰۰٪)
        if (globalMessageInput != null && globalChatPanel != null && globalChatPanel.activeInHierarchy)
        {
            globalMessageInput.Text = pendingInviteText;
            ForceTMPTextUpdate(globalMessageInput, pendingInviteText);
        }
        else if (privateMessageInput != null && privateChatPanel != null && privateChatPanel.activeInHierarchy)
        {
            privateMessageInput.Text = pendingInviteText;
            ForceTMPTextUpdate(privateMessageInput, pendingInviteText);
        }
        else if (matchMessageInput != null && matchChatPanel != null && matchChatPanel.activeInHierarchy)
        {
            matchMessageInput.Text = pendingInviteText;
            ForceTMPTextUpdate(matchMessageInput, pendingInviteText);
        }

        // پاک کردن حافظه تا پیام تکراری نشود
        pendingInviteText = "";
    }

    // این متد اجازه نمی‌دهد پلاگین UMI باگ گرافیکی ایجاد کند
    private void ForceTMPTextUpdate(MobileInputField mobileInput, string text)
    {
        if (mobileInput != null)
        {
            var tmp = mobileInput.GetComponent<TMP_InputField>();
            if (tmp != null)
            {
                tmp.text = text;
            }
        }
    }

    public void OpenPrivateChatWithInvite(string targetAccountId, string targetUsername, Sprite targetAvatar, string roomCode)
    {
        pendingInviteText = $"[INVITE]:{roomCode}";

        OpenPrivateChat(targetAccountId, targetUsername, targetAvatar);
    }

    public void ClearInviteText()
    {
        pendingInviteText = "";

        if (globalMessageInput != null)
        {
            globalMessageInput.Text = "";
            ForceTMPTextUpdate(globalMessageInput, "");
        }
        if (privateMessageInput != null)
        {
            privateMessageInput.Text = "";
            ForceTMPTextUpdate(privateMessageInput, "");
        }
        if (matchMessageInput != null)
        {
            matchMessageInput.Text = "";
            ForceTMPTextUpdate(matchMessageInput, "");
        }
    }
}
