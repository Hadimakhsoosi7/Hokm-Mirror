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
    [Header("Friendly game global chat overlay")]
    [SerializeField] private GameObject globalChatMenuUI;
    [SerializeField] private ChatScrollerController globalOverlayAdapter;
    [SerializeField] private MobileInputField globalOverlayInput;
    [SerializeField] private Button globalOverlaySendButton;
    private bool globalOverlayOpen;
    private bool embeddedGlobalVisible;
    private bool globalListDirty;
    private Hokm.Clans.ClanKeyboardLayout globalKeyboardLayout, overlayKeyboardLayout;
    private TMP_Text embeddedTyping;

    public void SetEmbeddedGlobalVisible(bool visible)
    {
        embeddedGlobalVisible = visible;
        if (!visible && globalMessageInput != null) globalMessageInput.SetFocus(false);
        if (globalChatPanel != null) globalChatPanel.SetActive(visible);
    }

    private bool IsGlobalChatVisible()
    {
        return globalChatPanel != null && globalChatPanel.activeInHierarchy &&
            (socialFooter == null || (embeddedGlobalVisible &&
                (FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab == 3)));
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
    [SerializeField] private HokmGameSession matchSession;

    private string preparedMatchChatId;
    private bool matchChatOpenRequested;
    private bool CanOpenMatchChat => matchSession == null || matchSession.CurrentPhase == Hokm.GamePhase.MatchOver;
    public bool IsMatchChatOpen => IsPreparedMatchRoom(ChatRoomManager.Instance) &&
        matchChatPanel != null && matchChatPanel.activeInHierarchy;

    private readonly System.Collections.Generic.Dictionary<MobileInputField, (int Ticket, float Until)> pendingSends =
        new System.Collections.Generic.Dictionary<MobileInputField, (int Ticket, float Until)>();
    private int nextSendTicket;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        MobileInput.Init();
        SetMatchChatVisible(false);
        if (matchSession != null) matchSession.OnPhaseChanged += OnMatchPhaseChanged;
        // Resolve from the exact SocialPanel page, never from the legacy popup.
        if (socialFooter != null && socialFooter.GlobalPage != null)
        {
            globalChatPanel = socialFooter.GlobalPage;
            var panel = globalChatPanel.GetComponent<SocialGlobalChatPanelView>();
            if (panel == null)
            {
                // A scene already open/dirty in Unity may still contain the old
                // page even after its saved scene was replaced. Migrate only
                // this SocialPanel child; never fall back to the legacy popup.
                var prefab = Resources.Load<SocialGlobalChatPanelView>("SocialGlobalChatPanel");
                if (prefab != null)
                {
                    var oldPage = globalChatPanel;
                    int index = oldPage.transform.GetSiblingIndex();
                    panel = Instantiate(prefab, oldPage.transform.parent, false);
                    panel.name = "GlobalChatPanel";
                    panel.transform.SetSiblingIndex(index);
                    socialFooter.ReplaceGlobalPage(panel.gameObject);
                    oldPage.SetActive(false);
                    Destroy(oldPage);
                    globalChatPanel = panel.gameObject;
                }
            }
            if (panel != null && panel.Prepare())
            {
                globalAdapter = panel.Adapter;
                globalMessageInput = panel.Composer.Input;
                globalSendButton = panel.Composer.Send;
                embeddedTyping = panel.Typing;
                socialFooter.BindGlobalInput(globalMessageInput);
            }
        }
    }

    void Start()
    {
        foreach (var input in new[] { globalMessageInput, privateMessageInput, matchMessageInput, globalOverlayInput })
            if (input != null) input.IsManualHideControl = true;
        if (globalOverlayInput != null && globalOverlaySendButton != null)
        {
            globalOverlayInput.TouchFocusScope = globalOverlaySendButton.transform.parent as RectTransform;
            var navigation = globalOverlaySendButton.navigation;
            navigation.mode = UnityEngine.UI.Navigation.Mode.None;
            globalOverlaySendButton.navigation = navigation;
        }
        BindComposer(globalSendButton, globalAdapter);
        if (socialFooter != null && globalSendButton != null)
            globalSendButton.GetComponentInParent<ChatComposerView>(true)?.BindVoiceChat(() =>
            {
                if (FooterMenu.Instance?.CurrentTab == 3) socialFooter.OpenVoice();
            });
        BindComposer(globalOverlaySendButton, globalOverlayAdapter);
        BindComposer(privateSendButton, privateAdapter);
        BindComposer(matchSendButton, matchAdapter);
        if (globalMessageInput != null && globalSendButton != null)
        {
            var composer = globalSendButton.transform.parent as RectTransform;
            globalMessageInput.TouchFocusScope = composer;
            if (FooterMenu.Instance != null && globalAdapter != null)
                globalKeyboardLayout = new Hokm.Clans.ClanKeyboardLayout(composer, globalAdapter.ScrollBox,
                    embeddedTyping != null ? embeddedTyping.rectTransform : null, FooterMenu.Instance.footerContainer,
                    globalMessageInput);
        }
        if (globalOverlaySendButton != null && globalOverlayAdapter != null)
            // The full-screen overlay has its own bottom inset. The menu footer
            // can be hidden or animated off-screen while this panel is open.
            overlayKeyboardLayout = new Hokm.Clans.ClanKeyboardLayout(
                globalOverlaySendButton.transform.parent as RectTransform, globalOverlayAdapter.ScrollBox,
                null, null, globalOverlayInput);
        if (openGlobalBtn != null)
            openGlobalBtn.onClick.AddListener(() => {
                OpenChat();
                if (socialFooter == null) ChatRoomManager.Instance.JoinGlobalChat();
            });

        if (closeGlobalBtn != null) closeGlobalBtn.onClick.AddListener(CloseChatUI);
        if (closePrivateBtn != null) closePrivateBtn.onClick.AddListener(CloseChatUI);

        if (closeMatchBtn != null) closeMatchBtn.onClick.AddListener(OnCloseMatchClicked);

        BindTextSend(globalMessageInput, globalSendButton);
        BindTextSend(privateMessageInput, privateSendButton);
        BindTextSend(matchMessageInput, matchSendButton);
        BindTextSend(globalOverlayInput, globalOverlaySendButton);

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
        bool hasUnread = ChatRoomManager.Instance != null && ChatRoomManager.Instance.UnreadSenders.Count > 0;
        UpdateRedDot(hasUnread);
    }

    private void OnDisable()
    {
        matchChatOpenRequested = false;
        SetMatchChatVisible(false);
    }

    void OnDestroy()
    {
        if (matchSession != null) matchSession.OnPhaseChanged -= OnMatchPhaseChanged;
        globalKeyboardLayout?.Dispose();
        overlayKeyboardLayout?.Dispose();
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
        if (socialFooter != null)
        {
            socialFooter.OpenGlobalChat();
            return;
        }
        if (openGlobalBtn != null)
        {
            openGlobalBtn.interactable = false;
        }
    }

    public void CloseChatUI()
    {
        globalOverlayOpen = false;
        pendingInviteText = "";
        if (globalOverlayInput != null) globalOverlayInput.SetFocus(false);
        ClosePanelWithAnimation(globalChatMenuUI);
        matchChatOpenRequested = false;
        if (globalMessageInput != null) globalMessageInput.SetFocus(false);
        if (privateMessageInput != null) privateMessageInput.SetFocus(false);
        SetMatchChatVisible(false);

        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        ClosePanelWithAnimation(globalChatPanel);
        ClosePanelWithAnimation(privateChatPanel);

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
        SetMatchChatVisible(false);
        globalListDirty = false;
        if (globalOverlayAdapter != null) globalOverlayAdapter.SetMessages(new System.Collections.Generic.List<TetraServer.ChatRoom.Message>());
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

        if (isPV || isMatch || globalOverlayOpen) ClosePanelWithAnimation(globalChatPanel);
        ClosePanelWithAnimation(privateChatPanel);
        bool showMatchChat = IsPreparedMatchRoom(ChatRoomManager.Instance);
        SetMatchChatVisible(showMatchChat);

        if (isPV)
        {
            if (privateChatPanel != null)
            {
                privateChatPanel.SetActive(true);
                privateChatPanel.transform.SetAsLastSibling();
            }
        }
        else if (isMatch)
        {
            if (showMatchChat && MatchVoiceController.Instance != null)
                MatchVoiceController.Instance.ActivateVoiceChatInScene(preparedMatchChatId.Substring(6));
        }
        else
        {
            if (globalChatPanel != null) globalChatPanel.SetActive(!globalOverlayOpen && (socialFooter == null || embeddedGlobalVisible));
            if (globalChatMenuUI != null && globalOverlayOpen) AutoPanelAnimator.OpenPopup(globalChatMenuUI);
        }

        if (isPV || isMatch)
            UpdateCurrentList(ChatRoomManager.Instance.Messages);
        else globalListDirty = true;

        StartCoroutine(ApplyPendingTextRoutine());
    }

    private void OnCloseMatchClicked()
    {
        CloseChatUI();
    }

    private void OnNewMessage(TetraServer.ChatRoom.Message msg)
    {
        if (ChatRoomManager.Instance == null) return;
        if (!ChatRoomManager.Instance.IsPrivateChat && !ChatRoomManager.Instance.IsMatchChat)
        {
            // Merge bursts into a single list update before rendering.
            globalListDirty = true;
            return;
        }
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
            if (globalOverlayOpen && globalOverlayAdapter != null) globalOverlayAdapter.SetMessages(messagesCopy);
            globalListDirty = false;
        }
    }


    private void BindComposer(Button send, ChatScrollerController adapter)
    {
        if (send == null || adapter == null) return;
        var composer = send.GetComponentInParent<ChatComposerView>(true);
        if (composer == null) return;
        composer.BindScroll(() => adapter.IsAwayFromLatest, adapter.ScrollToBottom);
        composer.BindSticker((message, completed) => {
            var manager = ChatRoomManager.Instance;
            if (!CanSendFrom(composer.Input, manager) || !ChatPhoneAccess.RequestSendPermission())
            { completed?.Invoke(false); return; }
            adapter.FollowNextSentMessage();
            manager.SendMessage(message, success => {
                if (!success && adapter != null) adapter.CancelFollowSentMessage();
                completed?.Invoke(success);
            });
        });
        composer.BindFriendlyMatch(() => {
            var manager = ChatRoomManager.Instance;
            var room = manager != null ? manager.CurrentRoom : null;
            if (!CanSendFrom(composer.Input, manager) || !ChatPhoneAccess.RequestSendPermission()) return null;
            return code => {
                if (manager == null || manager.CurrentRoom != room)
                { FriendlyMatchUIManager.Instance?.ShowChatActionNotice("میز ساخته شد، اما چت تغییر کرده است؛ دعوت ارسال نشد."); return; }
                adapter.FollowNextSentMessage();
                manager.SendMessage("[INVITE]:" + code, success => {
                    if (!success)
                    {
                        if (adapter != null) adapter.CancelFollowSentMessage();
                        FriendlyMatchUIManager.Instance?.ShowChatActionNotice("میز ساخته شد، اما ارسال دعوت انجام نشد. کد میز: " + code);
                    }
                });
            };
        });
    }

    public void HideForFriendlyRoom()
    {
        globalOverlayOpen = false;
        matchChatOpenRequested = false;
        SetMatchChatVisible(false);
        foreach (var input in new[] { globalMessageInput, globalOverlayInput, privateMessageInput })
            if (input != null) input.SetFocus(false);
        foreach (var panel in new[] { globalChatPanel, globalChatMenuUI, privateChatPanel })
            if (panel != null) panel.SetActive(false);
    }

    private void BindTextSend(MobileInputField input, Button button)
    {
        if (input == null || button == null) return;
        void Send() => OnSendClicked(input, button);
        button.onClick.AddListener(Send);
        input.OnReturnPressed += Send;
    }

    private void OnSendClicked(MobileInputField activeInput, Button activeSendBtn)
    {
        if (activeSendBtn == null || !activeSendBtn.isActiveAndEnabled) return;
        var manager = ChatRoomManager.Instance;
        if (!CanSendFrom(activeInput, manager)) return;
        if (pendingSends.TryGetValue(activeInput, out var pending) && Time.unscaledTime < pending.Until) return;
        if (!ChatPhoneAccess.RequestSendPermission())
        {
            activeInput.SetFocus(false);
            return;
        }

        var room = manager.CurrentRoom;
        activeInput.ReadForSubmit(draft =>
        {
            if (this == null || activeSendBtn == null || !activeSendBtn.isActiveAndEnabled ||
                !CanSendFrom(activeInput, manager) || manager.CurrentRoom != room) return;
            SendDraft(activeInput, activeSendBtn, manager, draft);
        });
    }

    private void SendDraft(MobileInputField activeInput, Button activeSendBtn, ChatRoomManager manager, string draft)
    {
        string text = draft.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var adapter = activeSendBtn == globalOverlaySendButton ? globalOverlayAdapter : activeSendBtn == globalSendButton ? globalAdapter :
            activeSendBtn == privateSendButton ? privateAdapter : matchAdapter;
        if (adapter != null) adapter.FollowNextSentMessage();

        int ticket = ++nextSendTicket;
        pendingSends[activeInput] = (ticket, Time.unscaledTime + 3f);
        activeInput.ClearSubmittedText(draft);
        // Match clan chat: keep the button selectable by pointer and the native
        // editor focused. The request guard handles duplicate taps separately.

        manager.SendMessage(text, (success) =>
        {
            // اگر آبجکت در این فاصله از بین رفته بود، کالبک را رها کن
            if (this == null) return;

            bool latest = pendingSends.TryGetValue(activeInput, out var current) && current.Ticket == ticket;
            if (latest) pendingSends.Remove(activeInput);

            if (!success && latest)
            {
                if (adapter != null) adapter.CancelFollowSentMessage();
                if (activeInput != null && string.IsNullOrEmpty(activeInput.Text)) activeInput.Text = draft;
            }
        });
    }

    private bool CanSendFrom(MobileInputField input, ChatRoomManager manager)
    {
        if (input == null || !input.isActiveAndEnabled || manager == null || !manager.IsConnected) return false;
        if (input == globalMessageInput)
            return IsGlobalChatVisible() && !globalOverlayOpen &&
                !manager.IsPrivateChat && !manager.IsMatchChat;
        if (input == globalOverlayInput) return globalOverlayOpen && !manager.IsPrivateChat && !manager.IsMatchChat;
        if (input == privateMessageInput) return manager.IsPrivateChat;
        return input == matchMessageInput && IsMatchChatOpen && manager.IsMatchChat;
    }

    private void LateUpdate()
    {
        if (globalListDirty && (IsGlobalChatVisible() || globalOverlayOpen))
        {
            var manager = ChatRoomManager.Instance;
            if (manager != null && manager.IsConnected && !manager.IsPrivateChat && !manager.IsMatchChat)
                UpdateCurrentList(manager.Messages);
        }
        globalKeyboardLayout?.Update(globalChatPanel != null && globalChatPanel.activeInHierarchy && embeddedGlobalVisible);
        overlayKeyboardLayout?.Update(globalChatMenuUI != null && globalChatMenuUI.activeInHierarchy && globalOverlayOpen);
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
        if (string.IsNullOrEmpty(matchId) || !CanOpenMatchChat) return;
        preparedMatchChatId = MatchRoomId(matchId);
        matchChatOpenRequested = false;
        SetMatchChatVisible(false);
        if (ChatRoomManager.Instance != null)
            ChatRoomManager.Instance.JoinMatchChat(preparedMatchChatId);
    }

    public void OpenPreparedMatchChat()
    {
        if (string.IsNullOrEmpty(preparedMatchChatId)) return;
        OpenMatchChat(preparedMatchChatId);
    }

    public void OpenMatchChat(string matchId)
    {
        var manager = ChatRoomManager.Instance;
        if (manager == null || !isActiveAndEnabled || !CanOpenMatchChat || string.IsNullOrEmpty(matchId)) return;
        preparedMatchChatId = MatchRoomId(matchId);
        matchChatOpenRequested = true;
        UpdateRedDot(false);
        if (IsPreparedMatchRoom(manager))
            OnRoomJoined();
        else
        {
            SetMatchChatVisible(false);
            manager.JoinMatchChat(preparedMatchChatId);
        }
    }

    private static string MatchRoomId(string id) =>
        id.StartsWith("match_", System.StringComparison.Ordinal) ? id : $"match_{id}";

    private bool IsPreparedMatchRoom(ChatRoomManager manager) =>
        isActiveAndEnabled && CanOpenMatchChat && matchChatOpenRequested &&
        manager != null && manager.CurrentRoom != null && manager.CurrentRoom.Id == preparedMatchChatId;

    private void OnMatchPhaseChanged(Hokm.GamePhase phase)
    {
        if (phase == Hokm.GamePhase.MatchOver || preparedMatchChatId == null) return;
        preparedMatchChatId = null;
        matchChatOpenRequested = false;
        SetMatchChatVisible(false);
    }

    private void SetMatchChatVisible(bool visible)
    {
        // The native editor is rendered outside the Unity canvas.
        if (matchMessageInput != null) matchMessageInput.SetVisible(visible);
        if (matchFooterPanel != null) matchFooterPanel.SetActive(visible);
        if (matchChatPanel != null) matchChatPanel.SetActive(visible);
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
        if (globalChatMenuUI == null) { Debug.LogError("Assign GlobalChatMenuUI for friendly game invitations.", this); return; }
        globalOverlayOpen = true;
        AutoPanelAnimator.OpenPopup(globalChatMenuUI);
        globalChatMenuUI.transform.SetAsLastSibling();
        pendingInviteText = $"[INVITE]:{roomCode}";

        // بررسی اتصال به چت
        if (ChatRoomManager.Instance != null && (!ChatRoomManager.Instance.IsConnected || ChatRoomManager.Instance.IsPrivateChat || ChatRoomManager.Instance.IsMatchChat))
        {
            // اگر وصل نیستیم، دستور اتصال را می‌دهیم. 
            // بعد از اتصال موفق، خود سیستم تابع OnRoomJoined را صدا می‌زند.
            ChatRoomManager.Instance.JoinGlobalChat();
        }
        else
        {
            // اگر از قبل وصل بودیم، خودمان دستی پنل‌ها را روشن می‌کنیم و متن را می‌نویسیم
            ShowActiveChatPanel();
            if (ChatRoomManager.Instance != null) UpdateCurrentList(ChatRoomManager.Instance.Messages);
            StartCoroutine(ApplyPendingTextRoutine());
        }
    }

    // متد کمکی برای نمایش پنل
    private void ShowActiveChatPanel()
    {
        if (ChatRoomManager.Instance == null) return;
        bool isPV = ChatRoomManager.Instance.IsPrivateChat;
        bool isMatch = ChatRoomManager.Instance.IsMatchChat;

        if (isPV && privateChatPanel != null)
        {
            privateChatPanel.SetActive(true);
            privateChatPanel.transform.SetAsLastSibling();
        }
        else if (isMatch)
        {
            SetMatchChatVisible(IsPreparedMatchRoom(ChatRoomManager.Instance));
        }
        else if (globalOverlayOpen && globalChatMenuUI != null) AutoPanelAnimator.OpenPopup(globalChatMenuUI);
        else if (globalChatPanel != null) globalChatPanel.SetActive(true);
    }

    // 🟢 کوروتین نهایی برای تزریق بی‌نقص متن به اینپوت فیلد
    private IEnumerator ApplyPendingTextRoutine()
    {
        if (string.IsNullOrEmpty(pendingInviteText)) yield break;

        yield return null; 
        yield return null; 

        // پیدا کردن پنل روشن و تزریق متن (هم به UMI و هم به TMP_InputField پایه برای اطمینان ۱۰۰٪)
        if (globalOverlayOpen && globalOverlayInput != null && globalChatMenuUI != null && globalChatMenuUI.activeInHierarchy)
        {
            globalOverlayInput.Text = pendingInviteText;
            ForceTMPTextUpdate(globalOverlayInput, pendingInviteText);
        }
        else if (globalMessageInput != null && globalChatPanel != null && globalChatPanel.activeInHierarchy)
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
