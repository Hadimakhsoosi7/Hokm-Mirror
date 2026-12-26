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
    [SerializeField] private GameObject phoneValidationPanel;
    [SerializeField] private Button registerPhoneButton;
    [SerializeField] private AccountRecoveryUI accountRecovery;
    private readonly System.Collections.Generic.Dictionary<GameObject, bool> gatedChildren =
        new System.Collections.Generic.Dictionary<GameObject, bool>();
    private float nextGlobalJoin;
    private bool wasForeground;
    private bool globalSelected = true;
    private bool voiceOpenedFromHome;
    private readonly System.Collections.Generic.Dictionary<UMI.MobileInputField, bool> nativeVisibility =
        new System.Collections.Generic.Dictionary<UMI.MobileInputField, bool>();
    public GameObject GlobalPage => globalPage;
    internal RectTransform BackToChatTransform => backToChat != null ? (RectTransform)backToChat.transform : null;
    public void BindGlobalInput(UMI.MobileInputField input)
    {
        globalMessageInput = input;
        if (input != null) input.IsManualHideControl = true;
    }
    public void ReplaceGlobalPage(GameObject replacement)
    {
        ResolvePhonePanel();
        if (phoneValidationPanel != null && phoneValidationPanel.transform.IsChildOf(globalPage.transform))
            phoneValidationPanel.transform.SetParent(replacement.transform, false);
        // Keep the existing voice entry when replacing an older, loaded scene page.
        if (openVoice != null && globalPage != null && openVoice.transform.IsChildOf(globalPage.transform))
            openVoice.transform.SetParent(replacement.transform, false);
        globalPage = replacement;
    }

    private void Awake()
    {
        ResolvePhonePanel();
        if (registerPhoneButton != null) registerPhoneButton.onClick.AddListener(RegisterPhone);
        globalTab.onClick.AddListener(OpenGlobalChat);
        friendsTab.onClick.AddListener(OpenFriends);
        openVoice.onClick.AddListener(OpenVoice);
        backToChat.onClick.AddListener(OpenGlobalChat);
        requestsButton.onClick.AddListener(OpenRequests);
    }

    private void ResolvePhonePanel()
    {
        if (phoneValidationPanel == null && globalPage != null)
        {
            Transform gate = globalPage.transform.Find("MobileNumberValidationNeededPanel");
            if (gate != null) phoneValidationPanel = gate.gameObject;
        }
        if (registerPhoneButton == null && phoneValidationPanel != null)
            registerPhoneButton = phoneValidationPanel.GetComponentInChildren<Button>(true);
    }

    private void RegisterPhone()
    {
        if (accountRecovery != null) accountRecovery.OpenRegistration();
    }

    private void SyncPhoneGate()
    {
        if (phoneValidationPanel == null || globalPage == null) return;
        bool blocked = ChatPhoneAccess.RequiresPhoneRegistration;
        phoneValidationPanel.SetActive(blocked);
        if (blocked)
        {
            foreach (Transform child in globalPage.transform)
            {
                if (child.gameObject == phoneValidationPanel) continue;
                if (!gatedChildren.ContainsKey(child.gameObject)) gatedChildren[child.gameObject] = child.gameObject.activeSelf;
                child.gameObject.SetActive(false);
            }
            phoneValidationPanel.transform.SetAsLastSibling();
        }
        else if (gatedChildren.Count > 0)
        {
            foreach (var entry in gatedChildren)
                if (entry.Key != null) entry.Key.SetActive(entry.Value);
            gatedChildren.Clear();
        }
    }

    private void OnDestroy()
    {
        if (registerPhoneButton != null) registerPhoneButton.onClick.RemoveListener(RegisterPhone);
    }

    private void OnEnable()
    {
        FooterMenu.TabChanged += HideNativeInputsOutsideSocial;
        TetraServer.Friends.OnFriendRequest += RequestReceived;
        FriendsButtonUI.OnForceUpdateBadges += RefreshBadge;
        RefreshBadge();
    }

    private void OnDisable()
    {
        FooterMenu.TabChanged -= HideNativeInputsOutsideSocial;
        SetInputVisible(friendSearchInput, false);
        SetInputVisible(globalMessageInput, false);
        wasForeground = false;
        nextGlobalJoin = 0;
        TetraServer.Friends.OnFriendRequest -= RequestReceived;
        FriendsButtonUI.OnForceUpdateBadges -= RefreshBadge;
        if (chat != null) chat.SetEmbeddedGlobalVisible(false);
        requestsPanel.SetActive(false);
    }

    private void HideNativeInputsOutsideSocial()
    {
        if (footer == null || footer.CurrentTab == 3) return;
        SetInputVisible(friendSearchInput, false);
        SetInputVisible(globalMessageInput, false);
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
        if (!foreground && wasForeground)
        {
            nextGlobalJoin = 0;
            if (globalSelected) chat.SetEmbeddedGlobalVisible(false);
        }
        wasForeground = foreground;
        SetInputVisible(friendSearchInput, foreground && friendsPage.activeInHierarchy && !requestsPanel.activeSelf);
        if (foreground) SyncPhoneGate();
        SetInputVisible(globalMessageInput, foreground && globalPage.activeInHierarchy && !requestsPanel.activeSelf && !ChatPhoneAccess.RequiresPhoneRegistration);
        if (foreground && globalSelected && globalPage.activeInHierarchy &&
            Time.unscaledTime >= nextGlobalJoin && ChatRoomManager.Instance?.IsChangingRoom == false &&
            !ChatRoomManager.Instance.IsConnected)
            RequestGlobalJoin();
    }

    private void SetInputVisible(UMI.MobileInputField input, bool visible)
    {
        if (input == null) return;
        visible &= !UMI.MobileInputField.NativeViewsSuspended;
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
        nextGlobalJoin = Time.unscaledTime + 2f;
        if (!ChatRoomManager.Instance.IsConnected || ChatRoomManager.Instance.IsPrivateChat || ChatRoomManager.Instance.IsMatchChat)
            ChatRoomManager.Instance.JoinGlobalChat();
    }

    public void OpenFriends()
    {
        if (footer != null && footer.CurrentTab != 3) footer.OnSocialClicked();
        FriendsButtonUI.IsInviteModeActive = false;
        SelectPage(true, false);
    }

    public void OpenVoice()
    {
        if (!voicePage.activeSelf) voiceOpenedFromHome = footer != null && footer.IsHomeTabSelected;
        if (footer != null && footer.CurrentTab != 3) footer.OnSocialClicked();
        SelectPage(false, true);
        voiceLobby.OpenMenu();
    }

    // Returns to the page from which voice chat was opened.
    internal void CloseVoice()
    {
        if (!voicePage.activeSelf) return;
        if (!voiceOpenedFromHome)
        {
            OpenGlobalChat();
            return;
        }
        // The footer ignores tab changes until the full-screen voice page is closed.
        SelectPage(false, false);
        footer.OnHomeClicked();
    }

    private void SelectPage(bool friends, bool voice)
    {
        globalSelected = !friends && !voice;
        if (friends || voice) nextGlobalJoin = 0;
        if (!voice && voicePage.activeSelf) voiceLobby.CloseMenu();
        globalPage.SetActive(!friends && !voice);
        chat.SetEmbeddedGlobalVisible(!friends && !voice && (footer == null || footer.CurrentTab == 3));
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
