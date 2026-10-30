using Hokm.UI;
using Tetra;
using Tetra.Voice.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SocialFooterUI : MonoBehaviour
{
    [SerializeField] private FooterMenu footer;
    [SerializeField] private ChatRoomUI chat;
    [SerializeField] private VoiceLobbyMenu voiceLobby;
    [SerializeField] private Button globalTab, friendsTab, openVoice, backToChat, requestsButton;
    [SerializeField] private GameObject globalPage, voicePage, friendsPage, requestsPanel;
    [SerializeField] private GameObject globalTabShade, friendsTabShade;
    [SerializeField] private TMP_Text requestsCount;
    [SerializeField] private UMI.MobileInputField friendSearchInput, globalMessageInput;
    private bool globalJoinRequested;
    private bool wasForeground;
    private bool globalSelected = true;
    private readonly System.Collections.Generic.Dictionary<UMI.MobileInputField, bool> nativeVisibility =
        new System.Collections.Generic.Dictionary<UMI.MobileInputField, bool>();
    public GameObject GlobalPage => globalPage;
    public void BindGlobalInput(UMI.MobileInputField input)
    {
        globalMessageInput = input;
        if (input != null) input.IsManualHideControl = true;
    }
    public void ReplaceGlobalPage(GameObject replacement)
    {
        // Keep the existing voice entry when replacing an older, loaded scene page.
        if (openVoice != null && globalPage != null && openVoice.transform.IsChildOf(globalPage.transform))
            openVoice.transform.SetParent(replacement.transform, false);
        globalPage = replacement;
    }

    private void Awake()
    {
        globalTab.onClick.AddListener(OpenGlobalChat);
        friendsTab.onClick.AddListener(OpenFriends);
        openVoice.onClick.AddListener(OpenVoice);
        backToChat.onClick.AddListener(OpenGlobalChat);
        requestsButton.onClick.AddListener(OpenRequests);
    }

    private void OnEnable()
    {
        TetraServer.Friends.OnFriendRequest += RequestReceived;
        FriendsButtonUI.OnForceUpdateBadges += RefreshBadge;
        RefreshBadge();
    }

    private void OnDisable()
    {
        wasForeground = false;
        globalJoinRequested = false;
        TetraServer.Friends.OnFriendRequest -= RequestReceived;
        FriendsButtonUI.OnForceUpdateBadges -= RefreshBadge;
        if (chat != null) chat.SetEmbeddedGlobalVisible(false);
        requestsPanel.SetActive(false);
    }

    private void Start()
    {
        // Selecting the footer later joins the room; initial setup does not make a network request.
        SelectPage(false, false);
    }

    public void RevealGlobalChat()
    {
        if (footer != null && footer.CurrentTab != 3) footer.OnSocialClicked();
        SelectPage(false, false);
    }

    public void OpenGlobalChat()
    {
        RevealGlobalChat();
        RequestGlobalJoin();
    }

    private void LateUpdate()
    {
        bool foreground = footer == null || footer.CurrentTab == 3;
        // Opening a friendly table temporarily hides the chat, even though its
        // social tab remains selected. Restore it when returning to that tab.
        if (foreground && !wasForeground && globalSelected)
        {
            chat.SetEmbeddedGlobalVisible(true);
            globalPage.SetActive(true);
            RequestGlobalJoin();
        }
        if (!foreground && wasForeground) globalJoinRequested = false;
        wasForeground = foreground;
        SetInputVisible(friendSearchInput, foreground && friendsPage.activeInHierarchy && !requestsPanel.activeSelf);
        SetInputVisible(globalMessageInput, foreground && globalPage.activeInHierarchy && !requestsPanel.activeSelf);
        if (!globalJoinRequested && footer != null && footer.CurrentTab == 3 && globalPage.activeInHierarchy)
            RequestGlobalJoin();
    }

    private void SetInputVisible(UMI.MobileInputField input, bool visible)
    {
        if (input == null) return;
        // Match ClanMenuView.SyncNativeInputs: write the first requested state
        // even before UMI creates its native view. Visible starts false while
        // UMI's deferred creation defaults to showing the edit view.
        if (nativeVisibility.TryGetValue(input, out bool previous) && previous == visible && input.Visible == visible) return;
        nativeVisibility[input] = visible;
        if (!visible) input.SetFocus(false);
        input.SetVisible(visible);
    }

    private void RequestGlobalJoin()
    {
        if (string.IsNullOrEmpty(TetraServer.AccountId) || ChatRoomManager.Instance == null) return;
        globalJoinRequested = true;
        if (!ChatRoomManager.Instance.IsConnected || ChatRoomManager.Instance.IsPrivateChat || ChatRoomManager.Instance.IsMatchChat)
            ChatRoomManager.Instance.JoinGlobalChat();
    }

    private void OpenFriends()
    {
        FriendsButtonUI.IsInviteModeActive = false;
        SelectPage(true, false);
    }

    private void OpenVoice()
    {
        SelectPage(false, true);
        voiceLobby.OpenMenu();
    }

    private void SelectPage(bool friends, bool voice)
    {
        globalSelected = !friends && !voice;
        if (friends || voice) globalJoinRequested = false;
        if (!voice && voicePage.activeSelf) voiceLobby.CloseMenu();
        chat.SetEmbeddedGlobalVisible(!friends && !voice);
        globalPage.SetActive(!friends && !voice);
        voicePage.SetActive(voice);
        friendsPage.SetActive(friends);
        globalTabShade.SetActive(friends);
        friendsTabShade.SetActive(!friends);
        requestsPanel.SetActive(false);
    }

    private void OpenRequests()
    {
        requestsPanel.SetActive(true);
        requestsPanel.transform.SetAsLastSibling();
    }

    private void RequestReceived(TetraServer.Friends.Friend _) => RefreshBadge();
    private void RefreshBadge()
    {
        int count = TetraServer.Friends.InBoxFriendRequestCount;
        requestsCount.text = count > 99 ? "99+" : count.ToString();
    }
}
