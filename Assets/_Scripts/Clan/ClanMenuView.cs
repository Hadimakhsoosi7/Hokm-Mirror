using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UMI;

namespace Hokm.Clans
{
    // Serialized bindings allow artists to replace every placeholder independently.
    public sealed class ClanMenuView : MonoBehaviour
    {
        [Header("Header and navigation")]
        public TMP_Text Title, Status, Connection, Unread;
        public Button ExploreTab, ChatTab, MembersTab, SettingsTab;
        [Header("Discovery")]
        public GameObject ExplorePanel, DetailsPanel;
        public TMP_InputField SearchInput;
        public Button SearchButton, CreateButton, JoinButton;
        public TMP_Text DetailText;
        public RectTransform SearchRows;
        [Header("Chat")]
        public GameObject ChatPanel;
        public RectTransform MessageRows;
        public ScrollRect MessageScroll;
        public TMP_InputField MessageInput;
        public MobileInputField MobileMessageInput;
        public Button SendButton;
        public TMP_Text TypingLabel;
        [Header("Members")]
        public GameObject MembersPanel;
        public RectTransform MemberRows;
        public Button RefreshMembers;
        [Header("Create and settings")]
        public GameObject FormPanel;
        public TMP_InputField NameInput, DescriptionInput, MinimumInput;
        public TMP_Dropdown VisibilityInput;
        public Button SaveButton, CancelForm, LeaveButton;
        public TMP_Text FormTitle;
        [Header("Confirmation")]
        public GameObject ConfirmationPanel;
        public TMP_Text ConfirmationText;
        public TMP_InputField ReportReason;
        public Button ConfirmButton, CancelConfirmation;
        [Header("Row style")]
        public TMP_FontAsset Font;
        public TMP_FontAsset NumberFont;
        public ClanListItemView MessageTemplate, MemberTemplate, SearchTemplate;
        [Header("Portrait windows")]
        public GameObject ClanBanner, CreatePanel, InformationBody, BlacklistBody, ContextPanel;
        public RectTransform FormFields, OnlineRows, BlacklistRows, ContextBox;
        public TMP_Text BannerScore, StatsText, FormBanner, ContextTitle;
        public GameObject EmblemRow;
        public TMP_Text EmblemLabel;
        public Button ChooseEmblem;
        [Header("Designed clan UI")]
        public bool DesignedLayout;
        public GameObject ExploreDarkOverlay, ChatDarkOverlay, CreateDarkOverlay;
        public ClanContextMenuView ContextMenuPrefab, OptionsMenuPrefab;
        private ClanContextMenuView memberPopup, optionsPopup;
        public ChatMessageUI GlobalMessagePrefab;
        public ClanListItemView MemberRowPrefab;
        public TMP_Text SearchEmptyLabel;
        private GameObject overlayHost;
        public TMP_InputField SettingsName, SettingsDescription;
        public Button ChangeNameButton, SettingsSaveButton, SettingsCloseButton, SettingsOptionsButton;
        public Toggle[] CreateMinimumToggles, CreateVisibilityToggles, SettingsMinimumToggles;
        public ClanListItemView OwnMessageTemplate;
        public ScrollRect DetailsMemberScroll;
        public TMP_Text SettingsNotice, DetailsNotice;
        private double settingsMinimum, createMinimum;
        private ClanVisibility createVisibility;
        private ClanVisibility settingsVisibility;
        private int selectedEmblem;
        public TMP_Text BannerEmblem, DetailEmblem;
        public TMP_Text DetailName, DetailTag, DetailScore, StatMembers, StatType, StatMinimum;
        public Button CloseDetails, InformationTab, BlacklistTab, MoreButton, ShareClanButton;
        public Button CloseConfirmation, CloseContext, ContextActionTemplate;
        public Button VisibilityPrevious, VisibilityNext, MinimumPrevious, MinimumNext;
        public TMP_Text CreateVisibilityLabel, CreateMinimumLabel;
        [Header("Authored scene windows")]
        public bool ScenePanels;
        public GameObject BlacklistPanel, DetailsLoading, BlacklistLoading;
        public Button CloseBlacklist, SettingsVisibilityPrevious, SettingsVisibilityNext, SettingsMinimumPrevious, SettingsMinimumNext;
        public TMP_Text SettingsClanName, SettingsVisibilityLabel, SettingsMinimumLabel, DetailsEmptyLabel;
        public GameObject PendingJoinIndicator;
        [Header("Private clan requests")]
        public GameObject RequestsPanel, RequestItemPrefab, RequestsBadge;
        public Button RequestsButton, CloseRequests;
        public TMP_Text RequestsCount;
        public RectTransform RequestRows;
        private TMP_Text requestsEmpty;
        private float requestListWidth = -1;
        private readonly Dictionary<string, GameObject> requestItems = new Dictionary<string, GameObject>();
        private readonly List<ClanListItemView> onlineItems = new List<ClanListItemView>();
        private readonly List<ClanListItemView> blockedItems = new List<ClanListItemView>();
        private readonly List<Button> contextButtons = new List<Button>();
        private readonly Dictionary<MobileInputField, bool> nativeVisibility = new Dictionary<MobileInputField, bool>();
        private MobileInputField[] nativeInputs = Array.Empty<MobileInputField>();
        private bool detailsOpen, previewDetails, blacklist;
        private string previewId;
        private string pendingPreviewId;
        private TMP_Text blacklistEmptyText;
        public event Action<string> ProfileRequested;
        public event Action<string> ClanInviteRequested;
        private readonly List<ClanListItemView> messageItems = new List<ClanListItemView>();
        private readonly Dictionary<ClanListItemView, ClanMessage> messageTimes = new Dictionary<ClanListItemView, ClanMessage>();
        private float nextTimeRefresh;
        private readonly List<ClanListItemView> memberItems = new List<ClanListItemView>();
        private readonly List<ClanListItemView> searchItems = new List<ClanListItemView>();
        private ClanService service;
        private ComingSoonController createLevelNotice;
        private GameObject chatMessagesObject, chatComposerObject;
        private Action confirmed;
        private int page;
        private bool editing, initialized;
        private string searchSignature, messageSignature, memberSignature;
        private string boundClan;
        private bool foreground = true;
        private bool adjustChatScroll, scrollToBottom = true;
        private bool scrollAfterOwnSend;
        private float savedScrollPosition;
        public event Action<string> GameInviteRequested;
        private bool ChatPageAvailable => allianceAccessAllowed && page == 1 && !detailsOpen && !FormPanel.activeSelf && !ConfirmationPanel.activeSelf && (RequestsPanel == null || !RequestsPanel.activeSelf) && ChatPanel != null && ChatPanel.activeInHierarchy;
        public bool ChatVisible => ChatPageAvailable && clanVoiceLobby?.IsOpen != true;
        [SerializeField] private Tetra.Voice.UI.VoiceLobbyMenu clanVoiceLobby;

        [Header("Server alliance access")]
        public GameObject AllianceAccessPanel;
        public TMP_Text AllianceAccessText;
        private bool allianceAccessAllowed = true;
        private readonly Dictionary<GameObject, bool> accessHiddenObjects = new Dictionary<GameObject, bool>();

        private void HideAllianceContent()
        {
            foreach (Transform child in transform)
            {
                if (child == AllianceAccessPanel.transform || AllianceAccessPanel.transform.IsChildOf(child)) continue;
                HideForAccess(child.gameObject);
            }
            if (overlayHost != null) HideForAccess(overlayHost);
        }

        private void HideForAccess(GameObject target)
        {
            if (!accessHiddenObjects.ContainsKey(target)) accessHiddenObjects.Add(target, target.activeSelf);
            if (target.activeSelf) target.SetActive(false);
        }

        private void RestoreAllianceContent()
        {
            foreach (var item in accessHiddenObjects)
                if (item.Key != null) item.Key.SetActive(item.Value);
            accessHiddenObjects.Clear();
        }

        public void SetAllianceAccess(bool allowed, string message)
        {
            if (AllianceAccessPanel == null)
            {
                var rect = new GameObject("AllianceAccessPanel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                rect.SetParent(transform, false);
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.GetComponent<Image>().color = new Color(.12f, .025f, .015f, .98f);
                AllianceAccessPanel = rect.gameObject;
                AllianceAccessText = ClanPlaceholderBuilder.Label(rect, "", Font != null ? Font : Title.font, 46, 0);
                AllianceAccessText.font = Font != null ? Font : Title.font;
                AllianceAccessText.alignment = TextAlignmentOptions.Center;
                AllianceAccessText.rectTransform.anchorMin = new Vector2(.1f, .35f);
                AllianceAccessText.rectTransform.anchorMax = new Vector2(.9f, .65f);
                AllianceAccessText.rectTransform.offsetMin = AllianceAccessText.rectTransform.offsetMax = Vector2.zero;
            }
            if (!allowed && allianceAccessAllowed)
            {
                detailsOpen = false;
                MembersPanel.SetActive(false); FormPanel.SetActive(false);
                ContextPanel.SetActive(false); ConfirmationPanel.SetActive(false); confirmed = null;
                if (BlacklistPanel != null) BlacklistPanel.SetActive(false);
                if (RequestsPanel != null) RequestsPanel.SetActive(false);
                SendButton.GetComponentInParent<ChatComposerView>(true)?.CloseKeyboard();
            }
            allianceAccessAllowed = allowed;
            if (AllianceAccessText != null) AllianceAccessText.text = message;
            AllianceAccessPanel.SetActive(!allowed);
            if (!allowed)
            {
                UpdateClanVoice();
                HideAllianceContent();
                AllianceAccessPanel.transform.SetAsLastSibling();
            }
            else
            {
                RestoreAllianceContent();
                Render();
            }
            SyncNativeInputs();
        }

        public void AttachOverlayPanels(RectTransform panels)
        {
            if (ScenePanels || panels == null || overlayHost != null) return;
            overlayHost = new GameObject("ClanWindows", typeof(RectTransform), typeof(ClanPortraitLayout));
            var host = (RectTransform)overlayHost.transform;
            host.SetParent(panels, false);
            host.anchorMin = Vector2.zero; host.anchorMax = Vector2.one;
            host.offsetMin = host.offsetMax = Vector2.zero;
            var design = new GameObject("PortraitLayout", typeof(RectTransform)).GetComponent<RectTransform>();
            design.SetParent(host, false);
            design.anchorMin = design.anchorMax = new Vector2(.5f, .5f);
            overlayHost.GetComponent<ClanPortraitLayout>().DesignRoot = design;
            foreach (var panel in new[] { MembersPanel, FormPanel, ContextPanel, ConfirmationPanel })
                if (panel != null) panel.transform.SetParent(design, false);
            overlayHost.GetComponent<ClanPortraitLayout>().Refresh();
        }

        public void Bind(ClanService value, GameObject voicePremiumPurchasePanel = null, ComingSoonController createLevelNotice = null)
        {
            Unbind(); service = value;
            this.createLevelNotice = createLevelNotice;
            if (clanVoiceLobby != null) clanVoiceLobby.SetClanPremiumPanel(voicePremiumPurchasePanel);
            if (!initialized) { Wire(); initialized = true; }
            if (MobileMessageInput != null) MobileMessageInput.IsManualHideControl = true;
            nativeInputs = GetComponentsInChildren<MobileInputField>(true)
                .Concat(FormPanel.GetComponentsInChildren<MobileInputField>(true))
                .Concat(ConfirmationPanel.GetComponentsInChildren<MobileInputField>(true)).Distinct().ToArray();
            service.Changed += Render;
            service.OperationSucceeded += OperationCompleted;
            boundClan = service.Snapshot.Clan?.Id;
            ShowPage(service.Snapshot.Exists ? 1 : 0);
            Render();
        }
        public void Unbind()
        {
            if (service != null) { service.Changed -= Render; service.OperationSucceeded -= OperationCompleted; }
            service = null;
            UpdateClanVoice();
        }

        private void UpdateClanVoice()
        {
            if (clanVoiceLobby == null) return;
            var clan = service?.Snapshot.Clan;
            bool activeMembership = clan != null && ClanPermissions.CanChat(service.Role);
            bool available = foreground && ChatPageAvailable && activeMembership && service.Online;
            clanVoiceLobby.SetClanContext(available ? clan.Id : null);
            UpdateChatContentVisibility(activeMembership);
        }

        private void UpdateChatContentVisibility(bool activeMembership)
        {
            bool visible = activeMembership && clanVoiceLobby?.IsOpen != true;
            if (chatMessagesObject != null) chatMessagesObject.SetActive(visible);
            if (chatComposerObject != null) chatComposerObject.SetActive(visible);
            if (TypingLabel != null) TypingLabel.gameObject.SetActive(visible);
        }

        private void OnDisable()
        {
            if (clanVoiceLobby != null) clanVoiceLobby.SetClanContext(null);
        }
        private void OperationCompleted(ClanOperation operation)
        {
            if (operation == ClanOperation.Settings) { FormPanel.SetActive(false); if (detailsOpen) RenderDetails(); }
        }
        private void OnDestroy()
        {
            Unbind();
            if (overlayHost == null) return;
            if (Application.isPlaying) Destroy(overlayHost);
            else DestroyImmediate(overlayHost);
        }
        private void LateUpdate()
        {
            UpdateClanVoice();
            if (detailsLayoutFrames > 0 && MembersPanel != null && MembersPanel.activeInHierarchy)
            {
                detailsLayoutFrames--; RebuildDetailsLayout();
                // Keep the top in view until the loaded clan has finished its layout passes.
                if (detailsLayoutFrames == 0 && CurrentDetails?.Clan != null) detailsScrollToTop = false;
            }
            if (AllianceAccessPanel != null && AllianceAccessPanel.activeSelf)
            {
                HideAllianceContent();
                AllianceAccessPanel.transform.SetAsLastSibling();
            }
            if (service != null && detailsOpen && previewDetails && pendingPreviewId != null && service.Online && !service.Busy)
            {
                string id = pendingPreviewId;
                pendingPreviewId = null;
                _ = service.ShowDetails(id);
            }
            RefreshChatLayout(); SyncNativeInputs();
            if (service != null && RequestsPanel != null && RequestsPanel.activeSelf && RequestRows != null &&
                Mathf.Abs(RequestRows.rect.width - requestListWidth) > .1f) RenderRequests();
            if (Time.unscaledTime < nextTimeRefresh) return;
            nextTimeRefresh = Time.unscaledTime + 15;
            foreach (var pair in messageTimes)
                if (pair.Key != null && pair.Key.Timestamp != null && pair.Value.Delivery == ClanDelivery.Confirmed)
                    pair.Key.Timestamp.text = ChatMessageUI.GetRelativeTime(DateTime.UtcNow - pair.Value.SentAt.ToUniversalTime());
        }
        private void OnRectTransformDimensionsChange()
        {
            if (MessageScroll == null) return;
            if (!adjustChatScroll && messageSignature != null && MessageRows != null)
            { savedScrollPosition = MessageRows.anchoredPosition.y; scrollToBottom = !IsChatAwayFromLatest(); }
            adjustChatScroll = true;
        }
        public void RefreshChatLayout(bool force = false)
        {
            if ((!adjustChatScroll && !force) || !ChatVisible) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(MessageRows);
            if (MessageRows.rect.height <= MessageScroll.viewport.rect.height)
                MessageRows.anchoredPosition = new Vector2(MessageRows.anchoredPosition.x, 0);
            else if (scrollToBottom) MessageScroll.verticalNormalizedPosition = 0;
            else MessageRows.anchoredPosition = new Vector2(MessageRows.anchoredPosition.x,
                Mathf.Clamp(savedScrollPosition, 0, MessageRows.rect.height - MessageScroll.viewport.rect.height));
            adjustChatScroll = false;
        }
        private bool IsChatAwayFromLatest()
        {
            float remaining = MessageScroll.verticalNormalizedPosition *
                Mathf.Max(0, MessageRows.rect.height - MessageScroll.viewport.rect.height);
            return remaining > Mathf.Max(24f, MessageScroll.viewport.rect.height * .03f);
        }
        private void Wire()
        {
            var composer = SendButton.GetComponentInParent<ChatComposerView>(true);
            if (composer != null && clanVoiceLobby != null)
                composer.BindVoiceChat(() =>
                {
                    if (FooterMenu.Instance?.CurrentTab == 4 && ChatVisible) clanVoiceLobby.OpenMenu();
                });
            chatComposerObject = composer != null ? composer.gameObject : SendButton.transform.parent.gameObject;
            var messagesPanel = clanVoiceLobby != null ? ChatPanel.transform.Find("GlobalChatScrollView") : null;
            chatMessagesObject = messagesPanel != null ? messagesPanel.gameObject : MessageScroll?.gameObject;
            if (composer != null) composer.BindSticker((message, completed) => {
                scrollAfterOwnSend = true;
                bool success = service != null && service.Send(message);
                if (!success) scrollAfterOwnSend = false;
                completed?.Invoke(success);
            });
            if (composer != null) composer.BindScroll(
                () => ChatVisible && IsChatAwayFromLatest(),
                () => { scrollToBottom = true; adjustChatScroll = true; RefreshChatLayout(true); });
            if (composer != null) composer.BindFriendlyMatch(() => {
                var target = service;
                if (target == null || !target.CanChat || !ChatPhoneAccess.RequestSendPermission()) return null;
                string clanId = target.Snapshot.Clan.Id, account = target.AccountId;
                return code => {
                    if (target.AccountId != account || target.Snapshot.Clan?.Id != clanId || !target.CanChat)
                    { FriendlyMatchUIManager.Instance?.ShowChatActionNotice("میز ساخته شد، اما عضویت اتحاد تغییر کرده است؛ دعوت ارسال نشد."); return; }
                    scrollAfterOwnSend = true;
                    if (!target.Send("[INVITE]:" + code))
                    {
                        scrollAfterOwnSend = false;
                        FriendlyMatchUIManager.Instance?.ShowChatActionNotice("میز ساخته شد، اما دعوت ارسال نشد. کد میز: " + code);
                    }
                };
            });
            if (MemberRowPrefab != null)
            {
                var previous = MemberTemplate;
                MemberTemplate = Instantiate(MemberRowPrefab, previous.transform.parent, false);
                MemberTemplate.gameObject.SetActive(false);
                previous.gameObject.SetActive(false);
            }
            if (Status != null) Status.gameObject.SetActive(false);
            SendButton.transform.parent.SetAsLastSibling();
            SendButton.transform.SetAsLastSibling();
            if (SendButton.targetGraphic != null) SendButton.targetGraphic.raycastTarget = true;
            foreach (var group in SendButton.GetComponentsInParent<CanvasGroup>())
            { group.interactable = true; group.blocksRaycasts = true; }

            // Decorative surfaces must not intercept the tabs behind the content.
            foreach (var graphic in GetComponentsInChildren<Graphic>(true))
                if (graphic.GetComponentInParent<Selectable>(true) == null &&
                    (graphic is TMP_Text || graphic.GetComponentInParent<ScrollRect>(true) == null))
                    graphic.raycastTarget = false;
            // A decorative overlay must never be the only clickable graphic of a tab.
            foreach (var tab in new[] { ExploreTab, ChatTab, CreateButton })
                if (tab.targetGraphic != null) tab.targetGraphic.raycastTarget = true;
            foreach (var shade in new[] { ExploreDarkOverlay, ChatDarkOverlay, CreateDarkOverlay })
                if (shade != null && shade.TryGetComponent<Graphic>(out var graphic)) graphic.raycastTarget = false;
            foreach (var panel in new[] { ExplorePanel, ChatPanel, CreatePanel })
                if (panel != null && panel.TryGetComponent<Graphic>(out var graphic)) graphic.raycastTarget = false;
            var touchBlocker = ChatPanel.transform.Find("BGTouchablePanel");
            if (touchBlocker != null) touchBlocker.gameObject.SetActive(false);
            if (GlobalMessagePrefab != null)
            {
                var chat = Instantiate(GlobalMessagePrefab, MessageTemplate != null ? MessageTemplate.transform.parent : MemberTemplate.transform.parent, false);
                chat.gameObject.SetActive(false);
                var row = chat.gameObject.AddComponent<ClanListItemView>();
                chat.BindClanRow(row);
                var layout = chat.GetComponent<LayoutElement>();
                if (layout == null) layout = chat.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = 200; layout.preferredHeight = 200;
                MessageTemplate = OwnMessageTemplate = row;
            }
            if (ContextMenuPrefab != null)
            {
                var popupParent = ContextPanel != null ? ContextPanel.transform.parent : MembersPanel.transform.parent;
                var popup = memberPopup = Instantiate(ContextMenuPrefab, popupParent, false);
                if (OptionsMenuPrefab != null) optionsPopup = Instantiate(OptionsMenuPrefab, popupParent, false);
                if (ContextPanel != null) ContextPanel.SetActive(false);
                ContextPanel = popup.gameObject;
                ContextBox = popup.Box; ContextTitle = popup.Title;
                CloseContext = popup.Close; ContextActionTemplate = popup.ActionTemplate;
            }
            if (DesignedLayout)
            {
                SettingsSaveButton.onClick.AddListener(() => SaveDesignedSettings(false));
                if (ChangeNameButton != null) ChangeNameButton.onClick.AddListener(() => SaveDesignedSettings(true));
                SettingsCloseButton.onClick.AddListener(() => FormPanel.SetActive(false));
                if (SettingsOptionsButton != null) SettingsOptionsButton.onClick.AddListener(OpenSettingsOptions);
                if (SettingsVisibilityPrevious != null) SettingsVisibilityPrevious.onClick.AddListener(() => StepSettingsVisibility(-1));
                if (SettingsVisibilityNext != null) SettingsVisibilityNext.onClick.AddListener(() => StepSettingsVisibility(1));
                if (SettingsMinimumPrevious != null) SettingsMinimumPrevious.onClick.AddListener(() => StepSettingsMinimum(-100));
                if (SettingsMinimumNext != null) SettingsMinimumNext.onClick.AddListener(() => StepSettingsMinimum(100));
                if (CloseBlacklist != null) CloseBlacklist.onClick.AddListener(() => { AutoPanelAnimator.ClosePopup(BlacklistPanel); blacklist = false; });
                WireMinimum(CreateMinimumToggles, value => createMinimum = value);
                WireMinimum(SettingsMinimumToggles, value => settingsMinimum = value);
                for (int i = 0; i < CreateVisibilityToggles.Length; i++)
                {
                    int index = i;
                    CreateVisibilityToggles[i].onValueChanged.AddListener(on => { if (on) createVisibility = (ClanVisibility)index; });
                }
            }
            ExploreTab.onClick.AddListener(() => ShowPage(0));
            ChatTab.onClick.AddListener(() => ShowPage(1));
            MembersTab.onClick.AddListener(OpenOwnDetails);
            var bannerButton = ClanBanner.GetComponent<Button>();
            if (bannerButton == null) bannerButton = ClanBanner.AddComponent<Button>();
            bannerButton.targetGraphic = ClanBanner.GetComponent<Graphic>();
            if (bannerButton.targetGraphic != null) bannerButton.targetGraphic.raycastTarget = true;
            bannerButton.onClick.AddListener(OpenOwnDetails);
            SettingsTab.onClick.AddListener(() => OpenForm(true));
            CloseDetails.onClick.AddListener(CloseDetailsWindow);
            if (InformationTab != null) InformationTab.onClick.AddListener(() => { blacklist = false; RenderDetails(); });
            if (BlacklistTab != null) BlacklistTab.onClick.AddListener(() => {
                blacklist = true;
                if (BlacklistPanel != null) { AutoPanelAnimator.OpenPopup(BlacklistPanel); BlacklistPanel.transform.SetAsLastSibling(); }
                RenderDetails();
            });
            MoreButton.onClick.AddListener(OpenClanMenu);
            if (ShareClanButton != null) ShareClanButton.onClick.AddListener(() => ClanInviteRequested?.Invoke(CurrentDetails?.Clan?.Tag));
            CloseContext.onClick.AddListener(() => AutoPanelAnimator.ClosePopup(ContextPanel));
            CloseConfirmation.onClick.AddListener(() => { confirmed = null; AutoPanelAnimator.ClosePopup(ConfirmationPanel); });
            if (VisibilityPrevious != null) VisibilityPrevious.onClick.AddListener(() => StepVisibility(-1));
            if (VisibilityNext != null) VisibilityNext.onClick.AddListener(() => StepVisibility(1));
            if (MinimumPrevious != null) MinimumPrevious.onClick.AddListener(() => StepMinimum(-100));
            if (MinimumNext != null) MinimumNext.onClick.AddListener(() => StepMinimum(100));
            if (ChooseEmblem != null) ChooseEmblem.onClick.AddListener(() =>
            {
                var choices = Enumerable.Range(0, 6).Select(index => new ClanListItemView.ItemAction { Label = "نماد " + (index + 1), Enabled = true,
                    Invoke = () => { selectedEmblem = index; EmblemLabel.text = "نماد " + (index + 1); } });
                ShowContext("انتخاب نماد", choices, (RectTransform)ChooseEmblem.transform);
            });
            SearchButton.onClick.AddListener(() => { if (service != null) _ = service.Search(SearchInput.text, 1); });
            SearchInput.onSubmit.AddListener(value => { if (service != null) _ = service.Search(SearchInput.text, 1); });
            CreateButton.onClick.AddListener(() => OpenForm(false));
            JoinButton.onClick.AddListener(JoinPreview);
            var requestsNotification = GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(x => x.name == "ClanRequestsnotif");
            if (requestsNotification != null)
            {
                if (RequestsBadge != null && RequestsBadge != requestsNotification.gameObject) RequestsBadge.SetActive(false);
                RequestsBadge = requestsNotification.gameObject;
                RequestsCount = RequestsBadge.GetComponentInChildren<TMP_Text>(true);
                foreach (var graphic in RequestsBadge.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                RequestsBadge.SetActive(false);
            }
            // The designed notification belongs to a different button than the
            // scene's RequestsClanBTN. Its inactive ancestors used to hide it.
            if (RequestsBadge != null && RequestsButton != null &&
                !RequestsBadge.transform.IsChildOf(RequestsButton.transform))
            {
                var template = RequestsBadge;
                RequestsBadge = Instantiate(template, RequestsButton.transform, false);
                RequestsBadge.name = "ClanRequestsnotif";
                var badgeRect = (RectTransform)RequestsBadge.transform;
                badgeRect.anchorMin = new Vector2(.80f, .65f);
                badgeRect.anchorMax = new Vector2(1.05f, 1.15f);
                badgeRect.offsetMin = badgeRect.offsetMax = Vector2.zero;
                badgeRect.localScale = Vector3.one;
                RequestsCount = RequestsBadge.GetComponentInChildren<TMP_Text>(true);
                template.SetActive(false);
            }
            if (RequestsPanel != null) RequestsPanel.SetActive(false);
            if (RequestRows != null && RequestRows.TryGetComponent<VerticalLayoutGroup>(out var requestLayout))
            {
                requestLayout.childControlWidth = true;
                requestLayout.childControlHeight = true;
                requestLayout.childForceExpandHeight = false;
                requestLayout.childScaleWidth = false;
            }
            if (PendingMembershipText != null) PendingMembershipText.gameObject.SetActive(false);
            if (CancelMembershipRequest != null)
            {
                CancelMembershipRequest.gameObject.SetActive(false);
                CancelMembershipRequest.onClick.RemoveListener(ConfirmCancelMembershipRequest);
                CancelMembershipRequest.onClick.AddListener(ConfirmCancelMembershipRequest);
            }
            if (CloseRequests != null) CloseRequests.onClick.AddListener(() => AutoPanelAnimator.ClosePopup(RequestsPanel));
            if (RequestsButton != null) RequestsButton.onClick.AddListener(() => {
                if (previewDetails || !service.Snapshot.Exists || !ClanPermissions.CanManage(service.Role)) return;
                AutoPanelAnimator.OpenPopup(RequestsPanel); RequestsPanel.transform.SetAsLastSibling();
                RenderRequests();
                _ = service.RefreshDetails();
            });
            SendButton.enabled = true;
            var sendGroup = SendButton.GetComponent<CanvasGroup>();
            if (sendGroup == null) sendGroup = SendButton.gameObject.AddComponent<CanvasGroup>();
            sendGroup.ignoreParentGroups = true;
            sendGroup.interactable = true; sendGroup.blocksRaycasts = true;
            // Only the button background needs to receive pointer events.
            foreach (var graphic in SendButton.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == SendButton.targetGraphic;
            SendButton.onClick.RemoveListener(Send);
            SendButton.onClick.AddListener(Send);
            MessageInput.onValueChanged.AddListener(_ => { if (!string.IsNullOrWhiteSpace(ReadDraft())) service?.SendTyping(); });
            if (MobileMessageInput != null) MobileMessageInput.OnReturnPressed += Send;
            if (RefreshMembers != null) RefreshMembers.onClick.AddListener(() => { if (service != null) _ = service.RefreshDetails(); });
            SaveButton.onClick.AddListener(SaveForm);
            if (CancelForm != null) CancelForm.onClick.AddListener(() => { FormPanel.SetActive(false); if (detailsOpen) RenderDetails(); else ShowPage(service.Snapshot.Exists ? 1 : 0); });
            LeaveButton.onClick.AddListener(() => Confirm("مطمئنی می‌خواهی از اتحاد خارج بشی؟",
                () => Execute(new ClanCommand { Operation = ClanOperation.Leave })));
            ConfirmButton.onClick.AddListener(() => { var action = confirmed; confirmed = null; AutoPanelAnimator.ClosePopup(ConfirmationPanel); action?.Invoke(); });
            CancelConfirmation.onClick.AddListener(() => { confirmed = null; AutoPanelAnimator.ClosePopup(ConfirmationPanel); });
        }
        private static string ReadInput(TMP_InputField input)
        {
            var mobile = input.GetComponent<MobileInputField>();
            return Application.isPlaying && mobile != null ? mobile.Text : input.text;
        }
        private static void WriteInput(TMP_InputField input, string value)
        {
            input.text = value;
            var mobile = input.GetComponent<MobileInputField>();
            if (mobile != null) mobile.Text = value;
        }
        private string ReadDraft()
        {
            return MobileMessageInput != null ? MobileMessageInput.Text : MessageInput.text;
        }
        private void SetDraft(string value)
        {
            if (MobileMessageInput != null) MobileMessageInput.Text = value;
            else MessageInput.text = value;
        }
        public void ShowNotice(string message)
        {
            if (Status != null) { Status.text = message; Status.gameObject.SetActive(!string.IsNullOrWhiteSpace(message)); }
            else if (FormPanel.activeSelf && SettingsNotice != null) { SettingsNotice.gameObject.SetActive(false); }
            else if (detailsOpen && DetailsNotice != null) { DetailsNotice.text = message; DetailsNotice.gameObject.SetActive(true); }
            else GameLog.Log(message, this);
        }
        public void SetForeground(bool value)
        {
            if (foreground == value) return;
            foreground = value;
            if (!value)
            {
                detailsOpen = false;
                MembersPanel.SetActive(false); FormPanel.SetActive(false);
                if (BlacklistPanel != null) BlacklistPanel.SetActive(false);
                if (RequestsPanel != null) RequestsPanel.SetActive(false);
                ContextPanel.SetActive(false); ConfirmationPanel.SetActive(false);
                confirmed = null;
            }
            UpdateClanVoice();
            SyncNativeInputs();
        }
        private void SyncNativeInputs()
        {
            if (!Application.isPlaying) return;
            foreach (var input in nativeInputs)
            {
                if (input == null) continue;
                bool visible = !MobileInputField.NativeViewsSuspended && allianceAccessAllowed && foreground && input.gameObject.activeInHierarchy;
                if (clanVoiceLobby?.IsOpen == true || (RequestsPanel != null && RequestsPanel.activeSelf)) visible = false;
                else if (ContextPanel.activeSelf || (MessageContextMenuUI.Instance != null && MessageContextMenuUI.Instance.IsOpen)) visible = false;
                else if (ConfirmationPanel.activeSelf) visible &= input.transform.IsChildOf(ConfirmationPanel.transform);
                else if (FormPanel.activeSelf) visible &= input.transform.IsChildOf(FormPanel.transform);
                else if (detailsOpen) visible = false;
                if (nativeVisibility.TryGetValue(input, out bool previous) && previous == visible && input.Visible == visible) continue;
                nativeVisibility[input] = visible;
                if (!visible) input.SetFocus(false);
                input.SetVisible(visible);
            }
        }
        private void Send()
        {
            if (service == null || !foreground || !ChatVisible) return;
            if (!ChatPhoneAccess.RequestSendPermission())
            {
                if (MessageInput != null) MessageInput.DeactivateInputField();
                if (MobileMessageInput != null) MobileMessageInput.SetFocus(false);
                return;
            }
            var sender = service;
            var clanId = sender.Snapshot.Clan?.Id;
            if (MobileMessageInput == null) Submit(ReadDraft());
            else MobileMessageInput.ReadForSubmit(Submit);

            void Submit(string draft)
            {
                if (this == null || service != sender || !foreground || !ChatVisible ||
                    sender.Snapshot.Clan?.Id != clanId) return;
                SendDraft(draft);
            }
        }
        private void SendDraft(string draft)
        {
            scrollAfterOwnSend = true;
            if (service.Send(draft))
            {
                if (MobileMessageInput != null) MobileMessageInput.ClearSubmittedText(draft);
                else SetDraft("");
            }
            else { scrollAfterOwnSend = false; GameLog.LogWarning("Clan send rejected: " + service.Notice, this); }
        }
        private async void Execute(ClanCommand command)
        {
            bool creating = command.Operation == ClanOperation.Create;
            if (creating) GameLog.Log("[AllianceCreate] Confirmed. fee=" + command.QuotedCost +
                " coin=" + CurrencyManager.Coin + " cash=" + CurrencyManager.Cash +
                " busy=" + (service != null && service.Busy), this);
            if (service == null || !allianceAccessAllowed) return;
            if (service.Busy)
            {
                if (creating) Confirm("درخواست قبلی در حال انجام است؛ پس از پایان، ساخت اتحاد دوباره تأیید شود.", null);
                return;
            }
            if (creating && command.LocalAccountId != service.AccountId)
            { Confirm("حساب کاربری تغییر کرده است؛ ساخت اتحاد دوباره تأیید شود.", null); return; }
            if (command.Operation == ClanOperation.Create && CurrencyManager.Coin < command.QuotedCost &&
                !string.IsNullOrWhiteSpace(command.Name) && command.Name.Trim().Length >= 2)
            {
                ShowCreateCoinShortage(command);
                return;
            }
            await service.Execute(command);
            if (this == null || service == null || command.Operation != ClanOperation.Create) return;
            if (command.LocalAccountId != service.AccountId) return;
            GameLog.Log("[AllianceCreate] Completed. code=" + (ClanAccessClient.LastCreateCode ?? "none") +
                " notice=" + service.Notice, this);
            if (ClanAccessClient.LastCreateCode == "InsufficientCoin")
            {
                if (ClanAccessClient.LastCreateCoinBalance.HasValue || CurrencyManager.Coin < command.QuotedCost)
                {
                    ShowCreateCoinShortage(command, ClanAccessClient.LastCreateCoinBalance, ClanAccessClient.LastCreateCashBalance);
                    return;
                }
                CurrencyManager.Refresh(() => {
                    if (this == null || !allianceAccessAllowed || service == null || command.LocalAccountId != service.AccountId) return;
                    if (CurrencyManager.Coin >= command.QuotedCost)
                    { ShowNotice("موجودی به‌روز شد؛ ساخت اتحاد دوباره تأیید شود."); return; }
                    ShowCreateCoinShortage(command);
                });
            }
            else if (ClanAccessClient.LastCreateCode == "PriceChanged")
            {
                await ClanAccessClient.Refresh(System.Threading.CancellationToken.None);
                if (this != null) Confirm("هزینهٔ ساخت تغییر کرده است؛ ساخت اتحاد دوباره تأیید شود.", null);
            }
            else
            {
                CurrencyManager.Refresh();
                if (!service.Snapshot.Exists && !string.IsNullOrWhiteSpace(service.Notice))
                    Confirm(service.Notice, null);
            }
        }
        private void ShowCreateCoinShortage(ClanCommand command, int? coins = null, int? cashBalance = null)
        {
            GameLog.Log("[AllianceCreate] Opening currency popup. fee=" + command.QuotedCost +
                " manager=" + (NotEnoughCurrencyManager.Instance != null), this);
            if (NotEnoughCurrencyManager.Instance == null)
            {
                Confirm("پنل کمبود موجودی در صحنه تنظیم نشده است.", null);
                return;
            }
            // The currency modal must not be covered by the alliance windows.
            ConfirmationPanel.SetActive(false);
            ContextPanel.SetActive(false);
            NotEnoughCurrencyManager.Instance.HandleCoinShortage(command.QuotedCost,
                cash => CurrencyManager.ExchangeCashForCoin(cash,
                    () => {
                        if (this == null || service == null || command.LocalAccountId != service.AccountId) return;
                        Execute(command);
                    },
                    error => { if (this != null) ShowNotice(error); }),
                () => { if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked(); }, coins, cashBalance);
        }
        private void Confirm(string text, Action action, bool report = false)
        {
            ContextPanel.SetActive(false);
            confirmed = action; ConfirmationText.text = text;
            // Informational notices have only the existing close control.
            ConfirmButton.gameObject.SetActive(action != null);
            CancelConfirmation.gameObject.SetActive(action != null);
            if (ReportReason != null) { ReportReason.gameObject.SetActive(report); ReportReason.text = report ? "محتوای نامناسب" : ""; }
            AutoPanelAnimator.OpenPopup(ConfirmationPanel); ConfirmationPanel.transform.SetAsLastSibling();
        }
        private void JoinPreview()
        {
            if (PreviewBlocksMe())
            {
                Confirm("شما در لیست سیاه این اتحاد هستید و اجازهٔ ورود یا درخواست عضویت ندارید.", null);
                return;
            }
            if (PreviewNeedsMoreTrophies())
            {
                Confirm("کاپ کافی برای پیوستن ندارید. حداقل کاپ موردنیاز: " +
                    service.Preview.Clan.MinimumScore.ToString("N0", CultureInfo.InvariantCulture), null);
                return;
            }
            if (!CanJoinPreview()) return;
            string id = service.Preview.Clan.Id;
            bool request = service.Preview.Clan.Visibility == ClanVisibility.Private;
            Confirm(request ? "درخواست عضویت در این اتحاد ارسال شود؟" : "مطمئنی می‌خواهی به این اتحاد بپیوندی؟",
                () => { if (CanJoinPreview() && service.Preview.Clan.Id == id)
                    Execute(new ClanCommand { Operation = ClanOperation.Join, TargetId = id }); });
        }
        private void OpenForm(bool settings)
        {
            if (service == null) return;
            if (!settings && service.Snapshot.Exists) return;
            if (!settings && ProgressManager.UsesAccountProgression && ProgressManager.CurrentLevel < ProgressManager.ClanCreateLevel)
            {
                if (createLevelNotice != null) createLevelNotice.CheckFeatureAccess(ProgressManager.ClanCreateLevel);
                else ShowNotice(ClanAccessClient.ErrorText("CreateLevelRequired"));
                return;
            }
            if (settings && (!service.Snapshot.Exists || !ClanPermissions.CanManage(service.Role) || service.Busy)) return;
            editing = settings;
            if (DesignedLayout && settings)
            {
                var current = service.Snapshot.Clan;
                if (SettingsName != null) SettingsName.text = current.Name;
                if (SettingsClanName != null) SettingsClanName.text = current.Name;
                WriteInput(SettingsDescription, current.Description);
                settingsMinimum = current.MinimumScore; settingsVisibility = current.Visibility; selectedEmblem = current.EmblemIndex;
                SelectMinimum(SettingsMinimumToggles, settingsMinimum);
                RefreshSettingsSelections();
                AutoPanelAnimator.OpenPopup(FormPanel); FormPanel.transform.SetAsLastSibling();
                return;
            }
            var clan = settings ? service.Snapshot.Clan : null;
            WriteInput(NameInput, clan?.Name ?? ""); WriteInput(DescriptionInput, clan?.Description ?? "");
            createMinimum = clan?.MinimumScore ?? 0;
            createVisibility = clan?.Visibility ?? ClanVisibility.Public;
            if (MinimumInput != null) MinimumInput.text = createMinimum.ToString(CultureInfo.InvariantCulture);
            if (VisibilityInput != null) VisibilityInput.value = (int)createVisibility;
            if (FormTitle != null) FormTitle.text = settings ? "تنظیمات اتحاد" : "ساخت اتحاد";
            if (!DesignedLayout) SaveButton.GetComponentInChildren<TMP_Text>().text = settings ? "ذخیره" : "ایجاد اتحاد";
            if (FormBanner != null) FormBanner.gameObject.SetActive(!settings);
            if (EmblemRow != null) EmblemRow.SetActive(settings);
            selectedEmblem = clan?.EmblemIndex ?? 0;
            if (EmblemLabel != null) EmblemLabel.text = "نماد " + (selectedEmblem + 1);
            if (DesignedLayout)
            {
                SelectMinimum(CreateMinimumToggles, 0);
                for (int i = 0; i < CreateVisibilityToggles.Length; i++) CreateVisibilityToggles[i].SetIsOnWithoutNotify(i == 0);
                ShowPage(3);
                RefreshCreateSelections();
                return;
            }
            if (settings)
            {
                FormFields.SetParent(FormPanel.transform.GetChild(0), false);
                FormFields.anchorMin = Vector2.zero; FormFields.anchorMax = Vector2.one;
                FormFields.offsetMin = new Vector2(48, 24); FormFields.offsetMax = new Vector2(-48, -150);
                AutoPanelAnimator.OpenPopup(FormPanel); FormPanel.transform.SetAsLastSibling();
            }
            else
            {
                FormFields.SetParent(CreatePanel.transform, false);
                FormFields.anchorMin = Vector2.zero; FormFields.anchorMax = Vector2.one;
                FormFields.offsetMin = new Vector2(70, 32); FormFields.offsetMax = new Vector2(-70, -36);
                ShowPage(3);
            }
        }
        private static readonly double[] MinimumOptions = { 0, 500, 1000, 2000 };
        private static void WireMinimum(Toggle[] toggles, Action<double> changed)
        {
            for (int i = 0; i < toggles.Length; i++)
            {
                double value = MinimumOptions[i];
                var toggle = toggles[i];
                toggle.onValueChanged.AddListener(on =>
                {
                    if (!on) return;
                    if (toggle.group != null) toggle.group.allowSwitchOff = false;
                    changed(value);
                });
            }
        }
        private static void SelectMinimum(Toggle[] toggles, double value)
        {
            // Keep non-preset server values until the player explicitly selects a preset.
            if (toggles.Length > 0 && toggles[0].group != null)
                toggles[0].group.allowSwitchOff = !MinimumOptions.Contains(value);
            for (int i = 0; i < toggles.Length; i++) toggles[i].SetIsOnWithoutNotify(value == MinimumOptions[i]);
        }
        private void OpenSettingsOptions()
        {
            var actions = new List<ClanListItemView.ItemAction>();
            foreach (ClanVisibility visibility in Enum.GetValues(typeof(ClanVisibility)))
            {
                var selected = visibility;
                actions.Add(new ClanListItemView.ItemAction { Label = (settingsVisibility == selected ? "✓ " : "") + VisibilityName(selected), Enabled = true,
                    Invoke = () => settingsVisibility = selected });
            }
            for (int i = 0; i < 6; i++)
            {
                int emblem = i;
                actions.Add(new ClanListItemView.ItemAction { Label = "نماد " + (i + 1), Enabled = true, Invoke = () => selectedEmblem = emblem });
            }
            ShowContext("نوع و نماد اتحاد", actions, (RectTransform)SettingsOptionsButton.transform);
        }
        private void SaveDesignedSettings(bool nameOnly)
        {
            var clan = service?.Snapshot.Clan;
            if (clan == null || !service.Online || service.Busy || !ClanPermissions.CanManage(service.Role)) return;
            var command = new ClanCommand { Operation = ClanOperation.Settings,
                Name = nameOnly ? SettingsName.text : clan.Name,
                Description = nameOnly ? clan.Description : ReadInput(SettingsDescription),
                MinimumScore = nameOnly ? clan.MinimumScore : settingsMinimum,
                Visibility = nameOnly ? clan.Visibility : settingsVisibility,
                EmblemIndex = nameOnly ? clan.EmblemIndex : selectedEmblem };
            Confirm(nameOnly ? "نام اتحاد تغییر داده شود؟" : "تنظیمات جدید ذخیره شود؟", () => Execute(command));
        }
        private async void SaveForm()
        {
            if (service == null || service.Busy || !allianceAccessAllowed) return;
            if (!editing)
            {
                await ClanAccessClient.Refresh(System.Threading.CancellationToken.None);
                if (this == null) return;
                SetAllianceAccess(ClanAccessClient.Allowed, ClanAccessClient.Message);
                if (!allianceAccessAllowed) return;
            }
            double minimum = createMinimum;
            if (!DesignedLayout && !double.TryParse(MinimumInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out minimum))
            { ShowNotice("حداقل امتیاز را با عدد وارد کنید."); return; }
            var command = new ClanCommand { Operation = editing ? ClanOperation.Settings : ClanOperation.Create,
                LocalAccountId = service.AccountId,
                QuotedCost = ClanAccessClient.CreateCostCoin,
                Name = ReadInput(NameInput).Trim(), Description = ReadInput(DescriptionInput).Trim(), MinimumScore = minimum,
                Visibility = DesignedLayout ? createVisibility : (ClanVisibility)VisibilityInput.value, EmblemIndex = selectedEmblem };
            Confirm(editing ? "تنظیمات جدید ذخیره شود؟" : "مطمئنی می‌خواهی اتحاد ایجاد کنی؟", () => Execute(command));
        }
        public void ShowPage(int value)
        {
            bool hasClan = service != null && service.Snapshot.Exists;
            if (hasClan && value == 3) value = 1;
            else if (!hasClan && value == 1) value = 0;
            if (value == 2) { OpenOwnDetails(); return; }
            page = value;
            detailsOpen = false; MembersPanel.SetActive(false); FormPanel.SetActive(false); ContextPanel.SetActive(false);
            if (BlacklistPanel != null) BlacklistPanel.SetActive(false);
            if (RequestsPanel != null) RequestsPanel.SetActive(false);
            CreatePanel.SetActive(page == 3);
            ClanBanner.SetActive(service != null && service.Snapshot.Exists && page == 1);
            ExplorePanel.SetActive(page == 0); ChatPanel.SetActive(page == 1);
            RefreshTabOverlays();
            ExploreTab.transform.SetAsFirstSibling();
            ChatTab.transform.SetAsFirstSibling();
            CreateButton.transform.SetAsFirstSibling();
            Render();
        }
        private void RefreshTabOverlays()
        {
            if (ExploreDarkOverlay != null) ExploreDarkOverlay.SetActive(page != 0);
            if (ChatDarkOverlay != null) ChatDarkOverlay.SetActive(page != 1);
            if (CreateDarkOverlay != null) CreateDarkOverlay.SetActive(page != 3);
        }

        [SerializeField] private TMP_Text PendingMembershipText;
        [SerializeField] private Button CancelMembershipRequest;

        private void RenderPendingMembership(bool pending)
        {
            if (PendingMembershipText == null || CancelMembershipRequest == null) return;
            bool show = pending && page == 1;
            PendingMembershipText.gameObject.SetActive(show);
            CancelMembershipRequest.gameObject.SetActive(show);
            if (ConfirmationPanel.activeSelf) ConfirmationPanel.transform.SetAsLastSibling();
            CancelMembershipRequest.interactable = service.Online && !service.Busy;
        }

        private void ConfirmCancelMembershipRequest()
        {
            if (service == null || service.Role != ClanRole.Pending) return;
            string requestedClan = service.Snapshot.Clan?.Id;
            Confirm("درخواست عضویت لغو شود؟", () =>
            {
                if (service.Role == ClanRole.Pending && service.Snapshot.Clan?.Id == requestedClan)
                    Execute(new ClanCommand { Operation = ClanOperation.Leave });
            });
        }

        private void Render()
        {
            if (service == null) return;
            var clan = service.Snapshot.Clan;
            string id = clan?.Id;
            if (id != boundClan || (clan != null && page == 3) || (clan == null && page == 1))
            {
                if (RequestsPanel != null) RequestsPanel.SetActive(false);
                boundClan = id; ConfirmationPanel.SetActive(false); confirmed = null; SetDraft("");
                page = clan != null ? 1 : 0;
                ExplorePanel.SetActive(page == 0); ChatPanel.SetActive(page == 1);
                RefreshTabOverlays();
                detailsOpen = false; MembersPanel.SetActive(false); FormPanel.SetActive(false); CreatePanel.SetActive(false); ContextPanel.SetActive(false);
                searchSignature = messageSignature = memberSignature = null;
            }
            Title.text = clan?.Name ?? "اتحاد";
            bool pendingMembership = clan != null && service.Role == ClanRole.Pending;
            bool activeMembership = clan != null && ClanPermissions.CanChat(service.Role);
            ChatPanel.SetActive(page == 1);
            if (clanVoiceLobby == null) UpdateChatContentVisibility(activeMembership);
            ClanBanner.SetActive(clan != null && page == 1);
            if (BannerEmblem != null) BannerEmblem.text = "نماد " + ((clan?.EmblemIndex ?? 0) + 1);
            BannerScore.text = clan?.TotalScore.ToString("N0", CultureInfo.InvariantCulture) ?? "";
            ChatTab.gameObject.SetActive(clan != null);
            ExploreTab.gameObject.SetActive(true);
            CreateButton.gameObject.SetActive(clan == null);
            Connection.text = service.Online ? (clan == null ? "" : "آنلاین‌ها: " + service.Snapshot.Members.Count(x => x.Online) + "/" + clan.MemberCount) : "اتصال قطع است";
            if (Status != null) { Status.text = service.Notice; Status.gameObject.SetActive(!string.IsNullOrWhiteSpace(service.Notice)); }
            if (Unread != null) { Unread.text = service.UnreadCount > 0 ? service.UnreadCount + " پیام نخوانده" : ""; if (DesignedLayout) Unread.gameObject.SetActive(false); }
            if (DesignedLayout && BannerEmblem != null) BannerEmblem.gameObject.SetActive(false);
            ChatTab.interactable = clan != null; MembersTab.interactable = clan != null;
            SettingsTab.interactable = clan != null && ClanPermissions.CanManage(service.Role) && !service.Busy;
            SearchButton.interactable = service.Online && !service.Busy;
            CreateButton.interactable = clan == null;
            SendButton.interactable = true; // Send() validates pending messages without disabling pointer input.
            MessageInput.interactable = true;
            MessageInput.readOnly = false;
            if (MobileMessageInput != null) MobileMessageInput.SetReadonly(false);
            if (RefreshMembers != null) RefreshMembers.interactable = clan != null && service.Online && !service.Busy;
            SaveButton.interactable = service.Online && !service.Busy && (editing || clan == null);
            if (DesignedLayout)
            {
                bool manage = service.Online && !service.Busy && clan != null && ClanPermissions.CanManage(service.Role);
                SettingsSaveButton.interactable = manage;
                if (ChangeNameButton != null) ChangeNameButton.interactable = manage;
                if (SettingsOptionsButton != null) SettingsOptionsButton.interactable = manage;
                foreach (var button in new[] { SettingsVisibilityPrevious, SettingsVisibilityNext, SettingsMinimumPrevious, SettingsMinimumNext })
                    if (button != null) button.interactable = manage;
                if (SettingsNotice != null) SettingsNotice.gameObject.SetActive(false);
                if (DetailsNotice != null) { DetailsNotice.text = service.Notice; DetailsNotice.gameObject.SetActive(!string.IsNullOrWhiteSpace(service.Notice)); }
            }
            LeaveButton.gameObject.SetActive(clan != null);
            LeaveButton.interactable = service.Online && !service.Busy;
            TypingLabel.text = string.IsNullOrEmpty(service.TypingText) ? "" : service.TypingText + " درحال نوشتن ...";
            if (page == 1)
            {
                ChatPanel.transform.SetAsLastSibling();
                SendButton.transform.parent.SetAsLastSibling();
                SendButton.transform.SetAsLastSibling();
            }
            UpdateClanVoice();
            if (clanVoiceLobby?.IsOpen == true) clanVoiceLobby.BringToFront();
            if (page == 0) RenderSearch();
            if (page == 1 && activeMembership) RenderMessages();
            if (detailsOpen) RenderDetails();
            RenderRequests();
            RenderPendingMembership(pendingMembership);
        }
        private void RenderSearch()
        {
            if (previewDetails && service.Preview?.Clan != null && service.Preview.Clan.Id == previewId) RenderDetails();
            // Request state changes even when the result IDs stay the same (including an empty list).
            if (SearchEmptyLabel != null)
            {
                SearchEmptyLabel.text = !service.Online ? "برای دیدن اتحاد‌ها به سرور متصل شوید."
                    : service.Busy ? "در حال دریافت اتحاد‌ها…"
                    : !string.IsNullOrWhiteSpace(service.Notice) ? service.Notice
                    : "نام اتحاد را جستجو کنید یا از دکمهٔ ساخت اتحاد، اتحاد خودتان را بسازید.";
                SearchEmptyLabel.gameObject.SetActive(service.SearchResults.Count == 0);
            }
            string signature = string.Join("|", service.SearchResults.Select(x => x.Id + ":" + x.Name + ":" + x.MemberCount + ":" + x.TotalScore + ":" + x.ScorePending + ":" + x.ScoreUnavailable));
            if (signature == searchSignature) return; searchSignature = signature;
            // Trophy updates must not disable a row between pointer-down and pointer-up.
            int index = 0;
            foreach (var clan in service.SearchResults)
            {
                var row = Item(searchItems, index++, SearchTemplate, SearchRows);
                row.Set(clan.Name, row.MemberCount != null ? "#" + clan.Tag : clan.MemberCount + "/" + clan.Capacity + " عضو\n" + clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture) + " امتیاز");
                if (row.Tag != null) row.Tag.text = "#" + clan.Tag;
                if (row.Score != null) row.Score.text = clan.ScorePending ? "…" : clan.ScoreUnavailable ? "—" : clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                if (row.MemberCount != null) row.MemberCount.text = clan.MemberCount + "/" + (clan.Capacity > 0 ? clan.Capacity.ToString() : "-");
                string selected = clan.Id;
                row.Clicked = _ => OpenPreview(selected);
            }
            for (int i = index; i < searchItems.Count; i++) searchItems[i].gameObject.SetActive(false);
        }
        private ClanListItemView goldenPassGiftTemplate;
        private ClanListItemView GoldenPassGiftTemplate
        {
            get
            {
                if (goldenPassGiftTemplate == null)
                {
                    var prefab = Resources.Load<GameObject>(ClanGoldenPassGiftMessageView.ResourceName);
                    if (prefab != null) goldenPassGiftTemplate = prefab.GetComponent<ClanListItemView>();
                }
                return goldenPassGiftTemplate;
            }
        }
        private void RenderMessages()
        {
            string signature = string.Join("|", service.Messages.Concat(service.Outgoing).Select(x =>
                x.Id + ":" + x.Body + ":" + x.SenderName + ":" + x.Type + ":" + x.Avatar + ":" + x.Delivery + ":" +
                x.GiftId + ":" + x.GiftCoins + ":" + ClanAccessClient.IsGiftClaimed(x.GiftId) + ":" + ClanAccessClient.IsGiftClaiming(x.GiftId) + ":" + ClanAccessClient.IsGiftExpired(x.GiftId)));
            signature += ":" + service.Role + ":" + service.Online;
            if (signature == messageSignature) return;
            scrollToBottom = messageSignature == null || scrollAfterOwnSend || !IsChatAwayFromLatest();
            scrollAfterOwnSend = false;
            savedScrollPosition = MessageRows.anchoredPosition.y;
            messageSignature = signature;
            BeginList(messageItems); messageTimes.Clear(); int index = 0;
            foreach (var message in service.Messages.Concat(service.Outgoing))
            {
                var template = message.HasGoldenPassGift && GoldenPassGiftTemplate != null ? GoldenPassGiftTemplate
                    : OwnMessageTemplate != null && message.SenderId == service.AccountId ? OwnMessageTemplate : MessageTemplate;
                var row = Item(messageItems, index++, template, MessageRows);
                row.LayoutChanged = () => adjustChatScroll = true;
                string author = message.System ? "رویداد اتحاد" : message.SenderName ??
                    (message.SenderId == service.AccountId ? "شما" : "عضو اتحاد");
                string delivery = message.Delivery == ClanDelivery.Pending ? "در انتظار تأیید" :
                    message.Delivery == ClanDelivery.Unknown ? "وضعیت ارسال نامشخص" : ChatMessageUI.GetRelativeTime(DateTime.UtcNow - message.SentAt.ToUniversalTime());
                row.Set(author, message.Body ?? "", message.SenderId == service.AccountId, message.Type == "golden" || message.HasGoldenPassGift);
                if (row.ChatStyle != null) row.ChatStyle.SetClanAvatar(message.Avatar);
                row.Clicked = item =>
                {
                    if (MessageContextMenuUI.Instance != null)
                        MessageContextMenuUI.Instance.OpenActions(item.HeadingText, item.MenuActions, (RectTransform)item.transform);
                };
                row.AddAction("نمایش پروفایل", () => ProfileRequested?.Invoke(message.SenderId), !string.IsNullOrEmpty(message.SenderId));
                messageTimes[row] = message;
                if (row.Timestamp != null) row.Timestamp.text = delivery;
                if (message.HasGoldenPassGift)
                {
                    int rewardCoins = message.GiftCoins > 0 ? message.GiftCoins : ClanAccessClient.GoldenPassClanGiftCoin;
                    bool isBuyer = (!string.IsNullOrEmpty(message.GiftBuyerId) && message.GiftBuyerId == service.AccountId) ||
                                   message.SenderId == service.AccountId;
                    bool claimed = ClanAccessClient.IsGiftClaimed(message.GiftId);
                    bool claiming = ClanAccessClient.IsGiftClaiming(message.GiftId);
                    bool expired = ClanAccessClient.IsGiftExpired(message.GiftId);
                    bool canClaim = service.Online && service.CanChat && !isBuyer && !claimed && !claiming && !expired;
                    string giftLabel = isBuyer ? "هدیهٔ اشتراک طلایی شما"
                        : claimed ? "دریافت شد"
                        : claiming ? "در حال دریافت…"
                        : expired ? "مهلت جایزه تمام شد"
                        : "دریافت جایزه (" + rewardCoins.ToString("N0", CultureInfo.InvariantCulture) + " سکه)";
                    var currentMessage = message;
                    var giftView = row.GetComponent<ClanGoldenPassGiftMessageView>();
                    if (giftView != null)
                        giftView.Bind(rewardCoins, giftLabel, canClaim, spawnPos => ClaimGoldenPassGift(currentMessage, spawnPos));
                    else
                        row.AddAction(giftLabel, () => ClaimGoldenPassGift(currentMessage, row.transform.position), canClaim);
                }
                else if (message.Body != null && message.Body.StartsWith("[INVITE]:", StringComparison.Ordinal))
                {
                    string code = message.Body.Substring(9).Trim();
                    if (code.Length > 0 && code.Length <= 32 && code.All(x => char.IsLetterOrDigit(x) || x == '-'))
                    {
                        bool canJoin = service.CanChat && message.SenderId != service.AccountId;
                        if (row.ChatStyle == null || !row.ChatStyle.SetClanInvite(canJoin, () => GameInviteRequested?.Invoke(code)))
                        {
                            row.Body.text = "دعوت به میز دوستانه • کد " + code;
                            row.AddAction("پیوستن به بازی دوستانه", () => GameInviteRequested?.Invoke(code), canJoin);
                        }
                    }
                }
                if (message.Delivery == ClanDelivery.Unknown)
                {
                    row.AddAction("بازگردانی متن", () => { SetDraft(message.Body); service.DismissDraft(message.Id); });
                    row.AddAction("بستن", () => service.DismissDraft(message.Id));
                }
                else if (message.Delivery == ClanDelivery.Confirmed && service.Online && !message.HasGoldenPassGift)
                {
                    row.AddAction("گزارش", () => RequestReport(ClanOperation.ReportMessage, message.Id));
                    if (message.SenderId == service.AccountId || ClanPermissions.CanManage(service.Role))
                        row.AddAction("حذف", () => Confirm("این پیام حذف شود؟",
                            () => Execute(new ClanCommand { Operation = ClanOperation.DeleteMessage, TargetId = message.Id })));
                }
            }
            adjustChatScroll = true;
        }
        private async void ClaimGoldenPassGift(ClanMessage message, Vector3 spawnPosition)
        {
            if (service == null || message == null || !message.HasGoldenPassGift) return;
            if (!service.Online || !service.CanChat)
            {
                ShowNotice("برای دریافت جایزه باید عضو فعال اتحاد و آنلاین باشید.");
                return;
            }
            if (ClanAccessClient.IsGiftClaimed(message.GiftId) || ClanAccessClient.IsGiftClaiming(message.GiftId))
                return;

            var claimTask = ClanAccessClient.ClaimGoldenPassGift(message.GiftId, System.Threading.CancellationToken.None);
            messageSignature = null;
            RenderMessages();
            var result = await claimTask;
            if (this == null || service == null) return;

            CurrencyManager.Refresh();
            if (result.Success)
            {
                int rewardCoins = result.Value > 0 ? result.Value : (message.GiftCoins > 0 ? message.GiftCoins : ClanAccessClient.GoldenPassClanGiftCoin);
                if (CurrencyVFXManager.Instance != null)
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(spawnPosition, rewardCoins, CurrencyVFXManager.CurrencyType.Coin, CurrencyVFXManager.AnimStyle.Burst);
                ShowNotice("جایزهٔ " + rewardCoins.ToString("N0", CultureInfo.InvariantCulture) + " سکه دریافت شد!");
            }
            else if (!string.IsNullOrWhiteSpace(result.Error))
            {
                ShowNotice(result.Error);
            }

            messageSignature = null;
            if (page == 1 && service.Snapshot.Exists && ClanPermissions.CanChat(service.Role))
                RenderMessages();
        }
        private ClanSnapshot CurrentDetails => previewDetails ? (service?.Preview?.Clan?.Id == previewId ? service.Preview : null) : service?.Snapshot;
        public void OpenOwnDetails()
        {
            if (service == null || !service.Snapshot.Exists) return;
            previewDetails = false; detailsOpen = true; blacklist = false; detailsScrollToTop = true;
            pendingPreviewId = null;
            memberSignature = null;
            AutoPanelAnimator.OpenPopup(MembersPanel); MembersPanel.transform.SetAsLastSibling(); RenderDetails();
            if (service.Online && !service.Busy) _ = service.RefreshDetails();
        }
        public void OpenPreview(string id)
        {
            if (service == null) return;
            if (service.Snapshot.Clan?.Id == id) { OpenOwnDetails(); return; }
            previewDetails = true; previewId = id; detailsOpen = true; blacklist = false; detailsScrollToTop = true;
            pendingPreviewId = id;
            AutoPanelAnimator.OpenPopup(MembersPanel); MembersPanel.transform.SetAsLastSibling();
            DetailText.text = "در حال دریافت اطلاعات…";
            BeginList(memberItems); BeginList(onlineItems); BeginList(blockedItems);
            memberSignature = null;
            // Open immediately, then load once any in-flight request has finished.
            RenderDetails();
        }
        private void CloseDetailsWindow()
        { pendingPreviewId = null; detailsOpen = false; AutoPanelAnimator.ClosePopup(MembersPanel); AutoPanelAnimator.ClosePopup(ContextPanel); if (BlacklistPanel != null) AutoPanelAnimator.ClosePopup(BlacklistPanel);
            if (RequestsPanel != null) AutoPanelAnimator.ClosePopup(RequestsPanel); }
        private void StepMinimum(int delta)
        {
            if (DesignedLayout)
            {
                createMinimum = Math.Max(0, createMinimum + delta);
                RefreshCreateSelections();
                return;
            }
            if (!double.TryParse(MinimumInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) value = 0;
            MinimumInput.text = Math.Max(0, value + delta).ToString(CultureInfo.InvariantCulture);
        }
        private void StepVisibility(int delta)
        {
            if (!DesignedLayout) { VisibilityInput.value = (VisibilityInput.value + delta + 3) % 3; return; }
            createVisibility = (ClanVisibility)(((int)createVisibility + delta + 3) % 3);
            RefreshCreateSelections();
        }
        private void RefreshCreateSelections()
        {
            if (CreateVisibilityLabel != null) CreateVisibilityLabel.text = VisibilityName(createVisibility);
            if (CreateMinimumLabel != null) CreateMinimumLabel.text = createMinimum.ToString("N0", CultureInfo.InvariantCulture);
        }
        private void StepSettingsVisibility(int delta)
        {
            settingsVisibility = (ClanVisibility)(((int)settingsVisibility + delta + 3) % 3);
            RefreshSettingsSelections();
        }
        private void StepSettingsMinimum(int delta)
        {
            settingsMinimum = Math.Max(0, settingsMinimum + delta);
            RefreshSettingsSelections();
        }
        private void RefreshSettingsSelections()
        {
            if (SettingsVisibilityLabel != null) SettingsVisibilityLabel.text = VisibilityName(settingsVisibility);
            if (SettingsMinimumLabel != null) SettingsMinimumLabel.text = settingsMinimum.ToString("N0", CultureInfo.InvariantCulture);
        }
        private void RenderDetails()
        {
            var snapshot = CurrentDetails;
            bool own = !previewDetails;
            if (!ScenePanels) { InformationBody.SetActive(!blacklist); BlacklistBody.SetActive(blacklist); }
            if (!ScenePanels && DetailsMemberScroll != null)
                DetailsMemberScroll.content = (RectTransform)(blacklist ? BlacklistBody : InformationBody).transform;
            if (BlacklistTab != null) BlacklistTab.gameObject.SetActive(own && ClanPermissions.CanManage(service.Role));
            SettingsTab.gameObject.SetActive(own && ClanPermissions.CanManage(service.Role));
            LeaveButton.gameObject.SetActive(own); JoinButton.gameObject.SetActive(!own && (CanJoinPreview() || PreviewBlocksMe() || PreviewNeedsMoreTrophies()));
            if (ShareClanButton != null) ShareClanButton.gameObject.SetActive(own);
            if (RefreshMembers != null) RefreshMembers.gameObject.SetActive(own);
            bool pending = service.Snapshot.Exists && service.Role == ClanRole.Pending && service.Snapshot.Clan.Id == snapshot?.Clan?.Id;
            if (PendingJoinIndicator != null) PendingJoinIndicator.SetActive(pending);
            if (pending) JoinButton.gameObject.SetActive(false);
            if (DetailsLoading != null) DetailsLoading.SetActive(snapshot?.Clan == null && (service.Busy || pendingPreviewId != null));
            if (BlacklistLoading != null) BlacklistLoading.SetActive(blacklist && service.Busy);
            if (snapshot?.Clan == null)
            {
                DetailName.text = DetailTag.text = DetailScore.text = "";
                if (StatMembers != null) StatMembers.text = "";
                if (StatType != null) StatType.text = "";
                if (StatMinimum != null) StatMinimum.text = "";
                DetailText.text = string.IsNullOrEmpty(service.Notice) ? "در حال دریافت اطلاعات…" : service.Notice;
                if (StatsText != null) StatsText.text = ""; JoinButton.interactable = false;
                return;
            }
            var clan = snapshot.Clan;
            if (DetailEmblem != null) DetailEmblem.text = "نماد " + (clan.EmblemIndex + 1);
            DetailName.text = clan.Name; DetailTag.text = "#" + clan.Tag;
            DetailScore.text = clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
            DetailText.text = clan.Description;
            if (StatsText != null) StatsText.text = DesignedLayout ? "اعضا: " + clan.MemberCount + " • " + VisibilityName(clan.Visibility) + " • حداقل کاپ: " + clan.MinimumScore : "عملکرد";
            if (StatMembers != null) StatMembers.text = (ScenePanels ? "" : "اعضا\n") + clan.MemberCount + "/" + (clan.Capacity > 0 ? clan.Capacity.ToString() : "-");
            if (StatType != null) StatType.text = (ScenePanels ? "" : "نوع اتحاد\n") + VisibilityName(clan.Visibility);
            if (StatMinimum != null) StatMinimum.text = (ScenePanels ? "" : "حداقل امتیاز\n") + clan.MinimumScore;
            JoinButton.interactable = service.Online && !service.Busy && (CanJoinPreview() || PreviewBlocksMe() || PreviewNeedsMoreTrophies());
            RenderMemberLists(snapshot, own);
            if (DetailsEmptyLabel != null) DetailsEmptyLabel.gameObject.SetActive(!snapshot.Members.Any(x => ClanPermissions.CanChat(x.Role)));
            RebuildDetailsLayout();
            detailsLayoutFrames = 2; // again after enable/aspect fitters settle
        }
        private int detailsLayoutFrames;
        private bool detailsScrollToTop;
        // The member list has its own ContentSizeFitter inside the details content's layout group.
        // Unity lays out the parent before the nested list resizes, so new rows overlap the sections above
        // and the scroll is too short until a later pass. Rebuild inner first, then outer.
        private void RebuildDetailsLayout()
        {
            var content = DetailsMemberScroll != null ? DetailsMemberScroll.content : null;
            if (content == null || !content.gameObject.activeInHierarchy) return;
            Canvas.ForceUpdateCanvases();
            if (MemberRows != null) LayoutRebuilder.ForceRebuildLayoutImmediate(MemberRows);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (MemberRows != null) LayoutRebuilder.ForceRebuildLayoutImmediate(MemberRows);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (detailsScrollToTop) { DetailsMemberScroll.StopMovement(); DetailsMemberScroll.verticalNormalizedPosition = 1; }
        }
        private bool CanJoinPreview()
        {
            var snapshot = service?.Preview;
            if (!previewDetails || snapshot?.Clan?.Id != previewId || service == null || !service.Online) return false;
            return ClanPermissions.CanRequestJoin(snapshot?.Clan, service == null || service.Snapshot.Exists,
                snapshot != null && (snapshot.Blocked.Any(x => x.Id == service.AccountId) ||
                    snapshot.Members.Any(x => x.Id == service.AccountId && x.Role != ClanRole.Exited)),
                ProgressManager.Trophy);
        }

        private bool PreviewBlocksMe() => previewDetails && service?.Preview?.Clan != null && service.Preview.Clan.Id == previewId &&
            service.Preview.Blocked.Any(x => x.Id == service.AccountId);

        private bool PreviewNeedsMoreTrophies() => previewDetails && service?.Preview?.Clan != null &&
            service.Preview.Clan.Id == previewId && !service.Snapshot.Exists &&
            ProgressManager.Trophy < service.Preview.Clan.MinimumScore;

        private void RenderRequests()
        {
            bool allowed = service.Snapshot.Exists && ClanPermissions.CanManage(service.Role);
            if (RequestsButton != null) RequestsButton.gameObject.SetActive(allowed && !previewDetails);
            var pending = allowed ? service.Snapshot.Members.Where(x => x.Role == ClanRole.Pending).ToArray() : Array.Empty<ClanMember>();
            if (RequestsCount != null) RequestsCount.text = pending.Length.ToString(CultureInfo.InvariantCulture);
            if (RequestsBadge != null) RequestsBadge.SetActive(allowed && pending.Length > 0);
            if (RequestsPanel == null || RequestsButton == null) return;
            if (!allowed) { RequestsPanel.SetActive(false); return; }
            if (!RequestsPanel.activeSelf || RequestRows == null || RequestItemPrefab == null) return;
            foreach (var row in requestItems.Values) row.SetActive(false);
            foreach (var member in pending)
            {
                if (!requestItems.TryGetValue(member.Id, out var row))
                {
                    row = Instantiate(RequestItemPrefab, RequestRows, false);
                    requestItems.Add(member.Id, row);
                    var layout = row.GetComponent<LayoutElement>() ?? row.AddComponent<LayoutElement>();
                    layout.flexibleHeight = 0;
                    // The parent owns sizing; preserve the authored aspect without two layout drivers.
                    var fitter = row.GetComponent<AspectRatioFitter>();
                    if (fitter != null) fitter.enabled = false;
                    string id = member.Id;
                    row.transform.Find("AcceptBTN").GetComponent<Button>().onClick.AddListener(() => DecideRequest(id, true));
                    row.transform.Find("RejectBTN").GetComponent<Button>().onClick.AddListener(() => DecideRequest(id, false));
                }
                row.SetActive(true);
                var authoredAspect = RequestItemPrefab.GetComponent<AspectRatioFitter>();
                row.GetComponent<LayoutElement>().preferredHeight = authoredAspect != null && authoredAspect.aspectRatio > 0
                    ? Mathf.Max(1, RequestRows.rect.width / authoredAspect.aspectRatio) : 180;
                var nameLabel = row.transform.Find("PlayerName").GetComponent<RTLTMPro.RTLTextMeshPro>();
                nameLabel.Farsi = nameLabel.ForceFix = nameLabel.FixTags = true;
                nameLabel.text = member.Name;
                string avatar = "Avatar01";
                int? level = ProfileManager.GetRemoteLevel(null);
                if (!string.IsNullOrEmpty(member.Avatar))
                {
                    try {
                        var data = Tetra.Data.FlexData.Parse(member.Avatar);
                        avatar = data["Appearance"]["Selected"].asStringDef("Avatar01");
                        level = ProfileManager.GetRemoteLevel(data);
                    } catch (Exception) { /* Missing appearance does not block reviewing a request. */ }
                }
                var database = MemberRowPrefab != null ? MemberRowPrefab.AvatarDatabase : null;
                if (database == null && MemberTemplate != null) database = MemberTemplate.AvatarDatabase;
                if (database != null)
                    row.transform.Find("ProfileIMG/ProfileIMG2ndBG/AvatarImage").GetComponent<Image>().sprite =
                        database.GetSprite(avatar) ?? database.GetSprite("Avatar01");
                row.transform.Find("ProfileIMG/Level/LevelNumberTXT").GetComponent<TMP_Text>().text = level?.ToString() ?? "—";
                if (row.TryGetComponent<ProfileButton>(out var profile))
                    profile.SetLeaderboardRow(new Tetra.LeaderboardRow { AccountId = member.Id, Nickname = member.Name, AvatarFlexData = member.Avatar });
                bool full = service.Snapshot.Clan.Capacity > 0 && service.Snapshot.Clan.MemberCount >= service.Snapshot.Clan.Capacity;
                row.transform.Find("AcceptBTN").GetComponent<Button>().interactable = service.Online && !service.Busy && !full;
                row.transform.Find("RejectBTN").GetComponent<Button>().interactable = service.Online && !service.Busy;
            }
            if (requestsEmpty == null)
            {
                requestsEmpty = new GameObject("RequestsEmpty", typeof(RectTransform), typeof(RTLTMPro.RTLTextMeshPro), typeof(LayoutElement)).GetComponent<TMP_Text>();
                requestsEmpty.transform.SetParent(RequestRows, false);
                requestsEmpty.font = Font != null ? Font : MemberTemplate.Heading.font;
                var rtlEmpty = (RTLTMPro.RTLTextMeshPro)requestsEmpty;
                rtlEmpty.Farsi = rtlEmpty.ForceFix = rtlEmpty.FixTags = true;
                requestsEmpty.fontSize = 36; requestsEmpty.color = Color.white;
                requestsEmpty.alignment = TextAlignmentOptions.Center; requestsEmpty.raycastTarget = false;
                requestsEmpty.GetComponent<LayoutElement>().preferredHeight = 100;
            }
            requestsEmpty.text = service.Busy ? "در حال دریافت درخواست‌ها ..." : "درخواستی برای عضویت وجود ندارد.";
            requestsEmpty.gameObject.SetActive(pending.Length == 0);
            requestListWidth = RequestRows.rect.width;
        }

        private async void DecideRequest(string id, bool accept)
        {
            if (service == null || service.Busy || !ClanPermissions.CanManage(service.Role) ||
                !service.Snapshot.Members.Any(x => x.Id == id && x.Role == ClanRole.Pending)) return;
            string clan = service.Snapshot.Clan.Id;
            await service.Execute(new ClanCommand { Operation = accept ? ClanOperation.ChangeRole : ClanOperation.Kick,
                TargetId = id, Role = ClanRole.Member });
            if (this != null && service?.Snapshot.Clan?.Id == clan) await service.RefreshDetails();
        }

        private void RenderMemberLists(ClanSnapshot snapshot, bool own)
        {
            string signature = string.Join("|", snapshot.Members.Select(x => x.Id + ":" + x.Name + ":" + x.Role + ":" + x.Online + ":" + x.InGame + ":" + x.Trophy + ":" + x.Avatar));
            signature += "#" + string.Join("|", snapshot.Blocked.Select(x => x.Id)) + service.Role + service.Online + own + snapshot.Clan.Id;
            if (signature == memberSignature) return;
            BeginList(memberItems); BeginList(onlineItems); BeginList(blockedItems);
            int index = 0, onlineIndex = 0, blockedIndex = 0;
            foreach (var member in snapshot.Members.Where(x => ClanPermissions.CanChat(x.Role)).OrderByDescending(x => x.Online).ThenByDescending(x => x.Trophy).ThenBy(x => x.Name))
            {
                var row = Item(memberItems, index++, MemberTemplate, MemberRows);
                ConfigureMember(row, member, own, index);
                if (member.Online && OnlineRows != null) ConfigureMember(Item(onlineItems, onlineIndex++, MemberTemplate, OnlineRows), member, own, onlineIndex);
            }
            if (OnlineRows != null && onlineIndex == 0) Item(onlineItems, 0, MemberTemplate, OnlineRows).Set("هیچ عضوی آنلاین نیست", "");
            foreach (var member in snapshot.Blocked)
            {
                var row = Item(blockedItems, blockedIndex++, MemberTemplate, BlacklistRows);
                row.Set(member.Name, "مسدود"); row.Clicked = ShowItemMenu;
                row.UseContextMenu = true;
                row.AddAction("نمایش پروفایل", () => ProfileRequested?.Invoke(member.Id));
                if (row.TryGetComponent<LeaderboardRowUI>(out var blockedProfile))
                    blockedProfile.Setup(new Tetra.LeaderboardRow { AccountId = member.Id, Rank = blockedIndex,
                        Score = (int)member.Trophy, Nickname = member.Name, AvatarFlexData = member.Avatar });
                if (own && service.Online && ClanPermissions.CanManage(service.Role)) MemberAction(row, "حذف از لیست سیاه", member, ClanOperation.Unblock);
            }
            if (blockedIndex == 0 && blacklistEmptyText == null)
            {
                blacklistEmptyText = ClanPlaceholderBuilder.Label(BlacklistRows, "لیست سیاه خالی است", Font, 32, 0);
                blacklistEmptyText.name = "BlacklistEmptyText";
                blacklistEmptyText.font = Font != null ? Font : MemberTemplate.Heading.font;
                blacklistEmptyText.color = Color.white;
                blacklistEmptyText.alignment = TextAlignmentOptions.Center;
                blacklistEmptyText.rectTransform.sizeDelta = new Vector2(0, 80);
                blacklistEmptyText.GetComponent<LayoutElement>().preferredHeight = 80;
            }
            if (blacklistEmptyText != null) blacklistEmptyText.gameObject.SetActive(blockedIndex == 0);
            memberSignature = signature;
        }
        private void ConfigureMember(ClanListItemView row, ClanMember member, bool own, int rank)
        {
            row.Set(member.Name, RoleName(member.Role) + " • " + (member.InGame ? "در بازی" : member.Online ? "آنلاین" : "آفلاین"), member.Id == service.AccountId);
            if (row.RoleLabel != null) row.RoleLabel.text = RoleName(member.Role);
            if (row.TryGetComponent<LeaderboardRowUI>(out var leaderboard))
                leaderboard.Setup(new Tetra.LeaderboardRow { Rank = rank, AccountId = member.Id,
                    Nickname = member.Name, Score = (int)member.Trophy, AvatarFlexData = member.Avatar });
            row.UseContextMenu = true;
            row.Clicked = ShowItemMenu;
            row.AddAction("نمایش پروفایل", () => ProfileRequested?.Invoke(member.Id));
            if (!own || !service.Online || member.Id == service.AccountId || !ClanPermissions.CanManage(service.Role)) return;
            MemberAction(row, "اخراج", member, ClanOperation.Kick);
            MemberAction(row, "افزودن به لیست سیاه", member, ClanOperation.Block);
            if (!ClanPermissions.CanModerate(service.Role, member.Role)) return;
            if (member.Role == ClanRole.Pending) MemberAction(row, "تأیید عضویت", member, ClanOperation.ChangeRole, ClanRole.Member);
            else if (service.Role == ClanRole.Owner)
            {
                if (member.Role == ClanRole.Admin)
                    MemberAction(row, "اعطای مالکیت", member, ClanOperation.ChangeRole, ClanRole.Owner);
                MemberAction(row, member.Role == ClanRole.Admin ? "عزل از مدیریت" : "ارتقا به مدیریت", member,
                    ClanOperation.ChangeRole, member.Role == ClanRole.Admin ? ClanRole.Member : ClanRole.Admin);
            }
        }
        private void OpenClanMenu()
        {
            var clan = CurrentDetails?.Clan;
            if (clan == null) return;
            var actions = new List<ClanListItemView.ItemAction>();
            actions.Add(new ClanListItemView.ItemAction { Label = "گزارش تخلف", Enabled = service.Online,
                Invoke = () => RequestReport(ClanOperation.ReportClan, clan.Id) });
            ShowContext("امکانات", actions, (RectTransform)MoreButton.transform);
        }
        // Uses the shared report panel (ReportPlayerPanel / ReportReasonPopup) for clans and clan messages.
        private void RequestReport(ClanOperation operation, string target)
        {
            string title = operation == ClanOperation.ReportClan ? "گزارش اتحاد" : "گزارش پیام";
            ReportReasonPopup.Show(title, async (reason, done) =>
            {
                if (this == null || service == null || !allianceAccessAllowed || service.Busy) { done(false); return; }
                await service.Execute(new ClanCommand { Operation = operation, TargetId = target, Reason = reason });
                done(service != null && service.Notice == "گزارش ثبت شد.");
            },
            operation == ClanOperation.ReportClan ? "لطفا توضیحات خود در مورد گزارش اتحاد مورد نظر را بنویسید." : null,
            operation == ClanOperation.ReportClan ? "توضیحات ..." : null);
        }
        private void ShowItemMenu(ClanListItemView row)
        {
            if (row.MenuActions.Count == 1 && row.MenuActions[0].Label == "نمایش پروفایل")
            { if (row.MenuActions[0].Enabled) row.MenuActions[0].Invoke?.Invoke(); return; }
            if (row.MenuActions.Count > 0) ShowContext(row.HeadingText, row.MenuActions, (RectTransform)row.transform);
        }
        private void ShowContext(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform source)
        {
            var popup = title == "امکانات" || title == "نوع و نماد اتحاد" ? optionsPopup : memberPopup;
            if (popup != null)
            {
                if (ContextPanel != null) ContextPanel.SetActive(false);
                ContextPanel = popup.gameObject;
                popup.Show(title, actions, source);
                return;
            }
            foreach (var button in contextButtons) button.gameObject.SetActive(false);
            ContextTitle.text = title; int index = 0;
            foreach (var action in actions)
            {
                if (index == contextButtons.Count) contextButtons.Add(Instantiate(ContextActionTemplate, ContextBox, false));
                var button = contextButtons[index++]; button.gameObject.SetActive(true); button.interactable = action.Enabled;
                button.GetComponentInChildren<TMP_Text>().text = action.Label; button.onClick.RemoveAllListeners();
                var invoke = action.Invoke; button.onClick.AddListener(() => { AutoPanelAnimator.ClosePopup(ContextPanel); invoke?.Invoke(); });
            }
            ContextBox.sizeDelta = new Vector2(640, 132 + index * 104);
            AutoPanelAnimator.OpenPopup(ContextPanel); ContextPanel.transform.SetAsLastSibling();
            ContextBox.anchoredPosition = Vector2.zero;
        }
        private void MemberAction(ClanListItemView row, string label, ClanMember member, ClanOperation operation, ClanRole role = ClanRole.Member) =>
            row.AddAction(label, () => Confirm(MemberConfirmation(operation, role, member.Role),
                () => Execute(new ClanCommand { Operation = operation, TargetId = member.Id, Role = role })),
                negative: operation == ClanOperation.Kick || operation == ClanOperation.Block ||
                    (operation == ClanOperation.ChangeRole && role == ClanRole.Member));
        private static string MemberConfirmation(ClanOperation operation, ClanRole role, ClanRole currentRole)
        {
            switch (operation)
            {
                case ClanOperation.Kick: return "از اتحاد اخراج شود؟";
                case ClanOperation.Block: return "به لیست سیاه اضافه شود؟";
                case ClanOperation.Unblock: return "از لیست سیاه حذف شود؟";
                case ClanOperation.ChangeRole:
                    if (currentRole == ClanRole.Pending) return "درخواست عضویت پذیرفته شود؟";
                    if (role == ClanRole.Owner) return "سمت به مالک ارتقا پیدا کند؟";
                    if (role == ClanRole.Admin) return "سمت به مدیریت ارتقا پیدا کند؟";
                    return "سمت به عضو تغییر پیدا کند؟";
                default: return "عملیات انجام شود؟";
            }
        }
        private static void BeginList(List<ClanListItemView> items)
        { foreach (var item in items) item.gameObject.SetActive(false); }
        private static ClanListItemView Item(List<ClanListItemView> items, int index, ClanListItemView template, RectTransform parent)
        {
            if (index == items.Count)
            {
                var created = Instantiate(template, parent, false); created.TemplateSource = template; items.Add(created);
            }
            var item = items[index];
            if (item.TemplateSource != template)
            {
                Destroy(item.gameObject);
                item = items[index] = Instantiate(template, parent, false);
            }
            item.TemplateSource = template;
            item.transform.SetSiblingIndex(index);
            item.gameObject.SetActive(true); return item;
        }
        private static string VisibilityName(ClanVisibility value) => value == ClanVisibility.Public ? "عمومی" : value == ClanVisibility.Private ? "خصوصی" : "بسته";
        private static string RoleName(ClanRole value) => value == ClanRole.Owner ? "مالک" : value == ClanRole.Admin ? "مدیر" : value == ClanRole.Pending ? "در انتظار تأیید" : "عضو";
    }
}
