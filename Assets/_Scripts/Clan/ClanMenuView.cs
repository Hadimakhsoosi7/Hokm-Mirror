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
        public Button SearchButton, PreviousPage, NextPage, CreateButton, JoinButton;
        public TMP_Text PageLabel, DetailText;
        public RectTransform SearchRows;
        [Header("Chat")]
        public GameObject ChatPanel;
        public RectTransform MessageRows;
        public ScrollRect MessageScroll;
        public TMP_InputField MessageInput;
        public MobileInputField MobileMessageInput;
        public Button SendButton;
        public Button ShareInviteButton;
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
        public TMP_InputField SettingsName, SettingsDescription;
        public Button ChangeNameButton, SettingsSaveButton, SettingsCloseButton, SettingsOptionsButton;
        public Toggle[] CreateMinimumToggles, CreateVisibilityToggles, SettingsMinimumToggles;
        public ClanListItemView OwnMessageTemplate;
        public ScrollRect DetailsMemberScroll;
        public TMP_Text SettingsNotice, DetailsNotice;
        private double settingsMinimum;
        private ClanVisibility settingsVisibility;
        private int selectedEmblem;
        public TMP_Text BannerEmblem, DetailEmblem;
        public TMP_Text DetailName, DetailTag, DetailScore, StatMembers, StatType, StatMinimum;
        public Button CloseDetails, InformationTab, BlacklistTab, MoreButton, ShareClanButton;
        public Button CloseConfirmation, CloseContext, ContextActionTemplate;
        public Button VisibilityPrevious, VisibilityNext, MinimumPrevious, MinimumNext;
        private readonly List<ClanListItemView> onlineItems = new List<ClanListItemView>();
        private readonly List<ClanListItemView> blockedItems = new List<ClanListItemView>();
        private readonly List<Button> contextButtons = new List<Button>();
        private readonly Dictionary<MobileInputField, bool> nativeVisibility = new Dictionary<MobileInputField, bool>();
        private MobileInputField[] nativeInputs = Array.Empty<MobileInputField>();
        private bool detailsOpen, previewDetails, blacklist;
        private string previewId;
        public event Action<string> ProfileRequested;
        public event Action<string> ClanInviteRequested;
        private readonly List<ClanListItemView> messageItems = new List<ClanListItemView>();
        private readonly List<ClanListItemView> memberItems = new List<ClanListItemView>();
        private readonly List<ClanListItemView> searchItems = new List<ClanListItemView>();
        private ClanService service;
        private Action confirmed;
        private int page;
        private bool editing, initialized;
        private string searchSignature, messageSignature, memberSignature;
        private string boundClan;
        private bool foreground = true;
        private bool adjustChatScroll, scrollToBottom = true;
        private float savedScrollPosition;
        public event Action<string> GameInviteRequested;
        public event Action ShareGameInviteRequested;
        public bool ChatVisible => page == 1 && !detailsOpen && !FormPanel.activeSelf && !ConfirmationPanel.activeSelf && ChatPanel != null && ChatPanel.activeInHierarchy;

        public void Bind(ClanService value)
        {
            Unbind(); service = value;
            if (!initialized) { Wire(); initialized = true; }
            nativeInputs = GetComponentsInChildren<MobileInputField>(true);
            service.Changed += Render;
            service.OperationSucceeded += OperationCompleted;
            boundClan = service.Snapshot.Clan?.Id;
            ShowPage(service.Snapshot.Exists ? 1 : 0);
            Render();
            if (!service.Snapshot.Exists && service.Online) _ = service.Search("", 1);
        }
        public void Unbind()
        { if (service != null) { service.Changed -= Render; service.OperationSucceeded -= OperationCompleted; } service = null; }
        private void OperationCompleted(ClanOperation operation)
        {
            if (operation == ClanOperation.Settings) { FormPanel.SetActive(false); if (detailsOpen) RenderDetails(); }
        }
        private void OnDestroy() => Unbind();
        private void LateUpdate() { RefreshChatLayout(); SyncNativeInputs(); }
        private void OnRectTransformDimensionsChange()
        { if (MessageScroll != null) adjustChatScroll = true; }
        public void RefreshChatLayout(bool force = false)
        {
            if ((!adjustChatScroll && !force) || !ChatVisible) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(MessageRows);
            if (MessageRows.rect.height <= MessageScroll.viewport.rect.height)
                MessageRows.anchoredPosition = new Vector2(MessageRows.anchoredPosition.x, 0);
            else MessageScroll.verticalNormalizedPosition = scrollToBottom ? 0 : savedScrollPosition;
            adjustChatScroll = false;
        }
        private void Wire()
        {
            if (DesignedLayout)
            {
                SettingsSaveButton.onClick.AddListener(() => SaveDesignedSettings(false));
                ChangeNameButton.onClick.AddListener(() => SaveDesignedSettings(true));
                SettingsCloseButton.onClick.AddListener(() => FormPanel.SetActive(false));
                SettingsOptionsButton.onClick.AddListener(OpenSettingsOptions);
                WireMinimum(CreateMinimumToggles, value => MinimumInput.text = value.ToString(CultureInfo.InvariantCulture));
                WireMinimum(SettingsMinimumToggles, value => settingsMinimum = value);
                for (int i = 0; i < CreateVisibilityToggles.Length; i++)
                {
                    int index = i;
                    CreateVisibilityToggles[i].onValueChanged.AddListener(on => { if (on) VisibilityInput.value = index; });
                }
            }
            ExploreTab.onClick.AddListener(() => ShowPage(0));
            ChatTab.onClick.AddListener(() => ShowPage(1));
            MembersTab.onClick.AddListener(OpenOwnDetails);
            SettingsTab.onClick.AddListener(() => OpenForm(true));
            CloseDetails.onClick.AddListener(CloseDetailsWindow);
            InformationTab.onClick.AddListener(() => { blacklist = false; RenderDetails(); });
            BlacklistTab.onClick.AddListener(() => { blacklist = true; RenderDetails(); });
            MoreButton.onClick.AddListener(OpenClanMenu);
            ShareClanButton.onClick.AddListener(() => ClanInviteRequested?.Invoke(CurrentDetails?.Clan?.Tag));
            CloseContext.onClick.AddListener(() => ContextPanel.SetActive(false));
            CloseConfirmation.onClick.AddListener(() => { confirmed = null; ConfirmationPanel.SetActive(false); });
            VisibilityPrevious.onClick.AddListener(() => VisibilityInput.value = (VisibilityInput.value + 2) % 3);
            VisibilityNext.onClick.AddListener(() => VisibilityInput.value = (VisibilityInput.value + 1) % 3);
            MinimumPrevious.onClick.AddListener(() => StepMinimum(-100));
            MinimumNext.onClick.AddListener(() => StepMinimum(100));
            ChooseEmblem.onClick.AddListener(() =>
            {
                var choices = Enumerable.Range(0, 6).Select(index => new ClanListItemView.ItemAction { Label = "نماد " + (index + 1), Enabled = true,
                    Invoke = () => { selectedEmblem = index; EmblemLabel.text = "نماد " + (index + 1); } });
                ShowContext("انتخاب نماد", choices, (RectTransform)ChooseEmblem.transform);
            });
            SearchButton.onClick.AddListener(() => { if (service != null) _ = service.Search(SearchInput.text, 1); });
            SearchInput.onSubmit.AddListener(value => { if (service != null) _ = service.Search(SearchInput.text, 1); });
            PreviousPage.onClick.AddListener(() => { if (service != null) _ = service.Search(SearchInput.text, service.SearchPage - 1); });
            NextPage.onClick.AddListener(() => { if (service != null) _ = service.Search(SearchInput.text, service.SearchPage + 1); });
            CreateButton.onClick.AddListener(() => OpenForm(false));
            JoinButton.onClick.AddListener(JoinPreview);
            SendButton.onClick.AddListener(Send);
            ShareInviteButton.onClick.AddListener(() => ShareGameInviteRequested?.Invoke());
            MessageInput.onValueChanged.AddListener(_ => { if (!string.IsNullOrWhiteSpace(ReadDraft())) service?.SendTyping(); });
            if (MobileMessageInput != null) MobileMessageInput.OnReturnPressed += Send;
            RefreshMembers.onClick.AddListener(() => { if (service != null) _ = service.RefreshDetails(); });
            SaveButton.onClick.AddListener(SaveForm);
            CancelForm.onClick.AddListener(() => { FormPanel.SetActive(false); if (detailsOpen) RenderDetails(); else ShowPage(service.Snapshot.Exists ? 1 : 0); });
            LeaveButton.onClick.AddListener(() => Confirm("آیا مطمئنی می‌خواهی از این\nکلن خارج شوی؟",
                () => Execute(new ClanCommand { Operation = ClanOperation.Leave })));
            ConfirmButton.onClick.AddListener(() => { var action = confirmed; confirmed = null; ConfirmationPanel.SetActive(false); action?.Invoke(); });
            CancelConfirmation.onClick.AddListener(() => { confirmed = null; ConfirmationPanel.SetActive(false); });
        }
        private string ReadDraft() => Application.isPlaying && MobileMessageInput != null ? MobileMessageInput.Text : MessageInput.text;
        private void SetDraft(string value)
        { MessageInput.text = value; if (MobileMessageInput != null) MobileMessageInput.Text = value; }
        public void ShowNotice(string message) => Status.text = message;
        public void SetForeground(bool value)
        {
            if (foreground == value) return;
            foreground = value;
            SyncNativeInputs();
        }
        private void SyncNativeInputs()
        {
            if (!Application.isPlaying) return;
            foreach (var input in nativeInputs)
            {
                if (input == null) continue;
                bool visible = foreground && input.gameObject.activeInHierarchy;
                if (ContextPanel.activeSelf) visible = false;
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
        { if (service != null && service.Send(ReadDraft())) SetDraft(""); }
        private void Execute(ClanCommand command) { if (service != null) _ = service.Execute(command); }
        private void Confirm(string text, Action action, bool report = false)
        {
            ContextPanel.SetActive(false);
            confirmed = action; ConfirmationText.text = text; ReportReason.gameObject.SetActive(report);
            ReportReason.text = report ? "محتوای نامناسب" : ""; ConfirmationPanel.SetActive(true); ConfirmationPanel.transform.SetAsLastSibling();
        }
        private void JoinPreview()
        {
            if (service?.Preview?.Clan == null) return;
            string id = service.Preview.Clan.Id;
            Confirm("آیا مطمئنی می‌خواهی به این\nکلن بپیوندی؟",
                () => Execute(new ClanCommand { Operation = ClanOperation.Join, TargetId = id }));
        }
        private void OpenForm(bool settings)
        {
            if (service == null) return;
            if (settings && (!service.Snapshot.Exists || !ClanPermissions.CanManage(service.Role) || service.Busy)) return;
            editing = settings;
            if (DesignedLayout && settings)
            {
                var current = service.Snapshot.Clan;
                SettingsName.text = current.Name; SettingsDescription.text = current.Description;
                settingsMinimum = current.MinimumScore; settingsVisibility = current.Visibility; selectedEmblem = current.EmblemIndex;
                SelectMinimum(SettingsMinimumToggles, settingsMinimum);
                FormPanel.SetActive(true); FormPanel.transform.SetAsLastSibling();
                return;
            }
            var clan = settings ? service.Snapshot.Clan : null;
            NameInput.text = clan?.Name ?? ""; DescriptionInput.text = clan?.Description ?? "";
            MinimumInput.text = (clan?.MinimumScore ?? 0).ToString(CultureInfo.InvariantCulture);
            VisibilityInput.value = (int)(clan?.Visibility ?? ClanVisibility.Public);
            FormTitle.text = settings ? "تنظیمات کلن" : "ساخت کلن";
            if (!DesignedLayout) SaveButton.GetComponentInChildren<TMP_Text>().text = settings ? "ذخیره" : "ایجاد کلن";
            FormBanner.gameObject.SetActive(!settings);
            EmblemRow.SetActive(settings); selectedEmblem = clan?.EmblemIndex ?? 0;
            EmblemLabel.text = "نماد " + (selectedEmblem + 1);
            if (DesignedLayout)
            {
                SelectMinimum(CreateMinimumToggles, 0);
                for (int i = 0; i < CreateVisibilityToggles.Length; i++) CreateVisibilityToggles[i].SetIsOnWithoutNotify(i == 0);
                ShowPage(3);
                return;
            }
            if (settings)
            {
                FormFields.SetParent(FormPanel.transform.GetChild(0), false);
                FormFields.anchorMin = Vector2.zero; FormFields.anchorMax = Vector2.one;
                FormFields.offsetMin = new Vector2(48, 24); FormFields.offsetMax = new Vector2(-48, -150);
                FormPanel.SetActive(true); FormPanel.transform.SetAsLastSibling();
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
                Description = nameOnly ? clan.Description : SettingsDescription.text,
                MinimumScore = nameOnly ? clan.MinimumScore : settingsMinimum,
                Visibility = nameOnly ? clan.Visibility : settingsVisibility,
                EmblemIndex = nameOnly ? clan.EmblemIndex : selectedEmblem };
            Confirm(nameOnly ? "نام اتحاد تغییر کند؟" : "تنظیمات جدید ذخیره شود؟", () => Execute(command));
        }
        private void SaveForm()
        {
            if (!double.TryParse(MinimumInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double minimum))
            { Status.text = "حداقل امتیاز را با عدد وارد کنید."; return; }
            var command = new ClanCommand { Operation = editing ? ClanOperation.Settings : ClanOperation.Create,
                Name = NameInput.text, Description = DescriptionInput.text, MinimumScore = minimum,
                Visibility = (ClanVisibility)VisibilityInput.value, EmblemIndex = selectedEmblem };
            Confirm(editing ? "تنظیمات جدید ذخیره شود؟" : "آیا مطمئنی می‌خواهی\nکلن بسازی؟", () => Execute(command));
        }
        public void ShowPage(int value)
        {
            if (value == 2) { OpenOwnDetails(); return; }
            page = value;
            detailsOpen = false; MembersPanel.SetActive(false); FormPanel.SetActive(false); ContextPanel.SetActive(false);
            CreatePanel.SetActive(page == 3);
            ClanBanner.SetActive(service != null && service.Snapshot.Exists && page == 1);
            ExplorePanel.SetActive(page == 0); ChatPanel.SetActive(page == 1);

            Render();
        }
        private void Render()
        {
            if (service == null) return;
            var clan = service.Snapshot.Clan;
            string id = clan?.Id;
            if (id != boundClan)
            {
                boundClan = id; ConfirmationPanel.SetActive(false); confirmed = null; SetDraft("");
                page = clan != null ? 1 : 0;
                ExplorePanel.SetActive(page == 0); ChatPanel.SetActive(page == 1);
                detailsOpen = false; MembersPanel.SetActive(false); FormPanel.SetActive(false); CreatePanel.SetActive(false); ContextPanel.SetActive(false);
                searchSignature = messageSignature = memberSignature = null;
            }
            Title.text = clan?.Name ?? "کلن";
            ClanBanner.SetActive(clan != null && page == 1);
            BannerEmblem.text = "نماد " + ((clan?.EmblemIndex ?? 0) + 1);
            BannerScore.text = clan?.TotalScore.ToString("N0", CultureInfo.InvariantCulture) ?? "";
            ChatTab.gameObject.SetActive(clan != null);
            CreateButton.gameObject.SetActive(clan == null);
            Connection.text = service.Online ? (clan == null ? "" : "آنلاین‌ها: " + service.Snapshot.Members.Count(x => x.Online) + "/" + clan.MemberCount) : "اتصال قطع است";
            Status.text = service.Notice;
            Unread.text = service.UnreadCount > 0 ? service.UnreadCount + " پیام نخوانده" : "";
            ChatTab.interactable = clan != null; MembersTab.interactable = clan != null;
            SettingsTab.interactable = clan != null && ClanPermissions.CanManage(service.Role) && !service.Busy;
            SearchButton.interactable = CreateButton.interactable = service.Online && !service.Busy;
            CreateButton.gameObject.SetActive(clan == null);
            PreviousPage.interactable = service.Online && !service.Busy && service.SearchPage > 1;
            NextPage.interactable = service.Online && !service.Busy && service.SearchResults.Count == 20;
            SendButton.interactable = service.CanChat && !service.Outgoing.Any(x => x.Delivery == ClanDelivery.Pending);
            MessageInput.interactable = service.CanChat;
            if (MobileMessageInput != null) MobileMessageInput.SetReadonly(!service.CanChat);
            ShareInviteButton.interactable = SendButton.interactable;
            RefreshMembers.interactable = clan != null && service.Online && !service.Busy;
            SaveButton.interactable = service.Online && !service.Busy;
            if (DesignedLayout)
            {
                bool manage = service.Online && !service.Busy && clan != null && ClanPermissions.CanManage(service.Role);
                SettingsSaveButton.interactable = ChangeNameButton.interactable = SettingsOptionsButton.interactable = manage;
                SettingsNotice.text = DetailsNotice.text = service.Notice;
                SettingsNotice.gameObject.SetActive(!string.IsNullOrEmpty(service.Notice));
                DetailsNotice.gameObject.SetActive(!string.IsNullOrEmpty(service.Notice));
            }
            LeaveButton.gameObject.SetActive(clan != null);
            LeaveButton.interactable = service.Online && !service.Busy;
            TypingLabel.text = string.IsNullOrEmpty(service.TypingText) ? "" : service.TypingText + " در حال نوشتن…";
            if (page == 0) RenderSearch();
            if (page == 1) RenderMessages();
            if (detailsOpen) RenderDetails();
        }
        private void RenderSearch()
        {
            PageLabel.text = "صفحهٔ " + service.SearchPage;
            if (previewDetails && service.Preview?.Clan != null && service.Preview.Clan.Id == previewId) RenderDetails();
            string signature = string.Join("|", service.SearchResults.Select(x => x.Id + ":" + x.Name + ":" + x.MemberCount));
            if (signature == searchSignature) return; searchSignature = signature;
            BeginList(searchItems); int index = 0;
            foreach (var clan in service.SearchResults)
            {
                var row = Item(searchItems, index++, SearchTemplate, SearchRows);
                row.Set(clan.Name, row.MemberCount != null ? "#" + clan.Tag : clan.MemberCount + "/" + clan.Capacity + " عضو\n" + clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture) + " امتیاز");
                if (row.Tag != null) row.Tag.text = "#" + clan.Tag;
                if (row.Score != null) row.Score.text = clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                if (row.MemberCount != null) row.MemberCount.text = clan.MemberCount + "/" + (clan.Capacity > 0 ? clan.Capacity.ToString() : "—");
                string selected = clan.Id;
                row.Clicked = _ => OpenPreview(selected);
            }
            if (index == 0) Item(searchItems, index, SearchTemplate, SearchRows).Set("نام کلن را جست‌وجو کنید یا کلن خودتان را بسازید.", "");
        }
        private void RenderMessages()
        {
            string signature = string.Join("|", service.Messages.Concat(service.Outgoing).Select(x => x.Id + ":" + x.Body + ":" + x.SenderName + ":" + x.Delivery));
            signature += ":" + service.Role + ":" + service.Online;
            if (signature == messageSignature) return;
            scrollToBottom = messageSignature == null || MessageScroll.verticalNormalizedPosition <= .08f;
            savedScrollPosition = MessageScroll.verticalNormalizedPosition;
            messageSignature = signature;
            BeginList(messageItems); int index = 0;
            foreach (var message in service.Messages.Concat(service.Outgoing))
            {
                var template = OwnMessageTemplate != null && message.SenderId == service.AccountId ? OwnMessageTemplate : MessageTemplate;
                var row = Item(messageItems, index++, template, MessageRows);
                row.LayoutChanged = () => adjustChatScroll = true;
                string author = message.System ? "رویداد کلن" : message.SenderName ??
                    (message.SenderId == service.AccountId ? "شما" : "عضو کلن");
                string delivery = message.Delivery == ClanDelivery.Pending ? "در انتظار تأیید" :
                    message.Delivery == ClanDelivery.Unknown ? "وضعیت ارسال نامشخص" : message.SentAt.ToString("HH:mm");
                row.Set(author, string.IsNullOrWhiteSpace(message.Body) ? "پیام ویژهٔ کلن" : message.Body, message.SenderId == service.AccountId);
                row.Clicked = ShowItemMenu;
                if (row.Timestamp != null) row.Timestamp.text = delivery;
                if (message.Body != null && message.Body.StartsWith("[INVITE]:", StringComparison.Ordinal))
                {
                    string code = message.Body.Substring(9).Trim();
                    if (code.Length > 0 && code.Length <= 32 && code.All(x => char.IsLetterOrDigit(x) || x == '-'))
                    {
                        row.Body.text = "دعوت به میز دوستانه • کد " + code;
                        if (service.CanChat) row.AddAction("پیوستن به بازی", () => Confirm("به این میز دوستانه بپیوندید؟", () => GameInviteRequested?.Invoke(code)));
                    }
                }
                if (message.Delivery == ClanDelivery.Unknown)
                {
                    row.AddAction("بازگردانی متن", () => { SetDraft(message.Body); service.DismissDraft(message.Id); });
                    row.AddAction("بستن", () => service.DismissDraft(message.Id));
                }
                else if (message.Delivery == ClanDelivery.Confirmed && service.Online)
                {
                    row.AddAction("گزارش", () => Confirm("دلیل گزارش این پیام را وارد کنید.",
                        () => Execute(new ClanCommand { Operation = ClanOperation.ReportMessage, TargetId = message.Id, Reason = ReportReason.text }), true));
                    if (message.SenderId == service.AccountId || ClanPermissions.CanManage(service.Role))
                        row.AddAction("حذف", () => Confirm("این پیام حذف شود؟",
                            () => Execute(new ClanCommand { Operation = ClanOperation.DeleteMessage, TargetId = message.Id })));
                }
            }
            if (service.Messages.Count == 0 && service.Outgoing.Count == 0)
                Item(messageItems, index, MessageTemplate, MessageRows).Set("گفت‌وگوی کلن از اینجا شروع می‌شود.", "");
            adjustChatScroll = true;
        }
        private ClanSnapshot CurrentDetails => previewDetails ? (service?.Preview?.Clan?.Id == previewId ? service.Preview : null) : service?.Snapshot;
        public void OpenOwnDetails()
        {
            if (service == null || !service.Snapshot.Exists) return;
            previewDetails = false; detailsOpen = true; blacklist = false;
            MembersPanel.SetActive(true); MembersPanel.transform.SetAsLastSibling(); RenderDetails();
            if (service.Online && !service.Busy) _ = service.RefreshDetails();
        }
        public void OpenPreview(string id)
        {
            if (service == null) return;
            if (service.Busy) { ShowNotice("لطفاً تا پایان درخواست قبلی صبر کنید."); return; }
            previewDetails = true; previewId = id; detailsOpen = true; blacklist = false;
            MembersPanel.SetActive(true); MembersPanel.transform.SetAsLastSibling();
            DetailText.text = "در حال دریافت اطلاعات…";
            BeginList(memberItems); BeginList(onlineItems); BeginList(blockedItems);
            RenderDetails(); _ = service.ShowDetails(id);
        }
        private void CloseDetailsWindow()
        { detailsOpen = false; MembersPanel.SetActive(false); ContextPanel.SetActive(false); }
        private void StepMinimum(int delta)
        {
            if (!double.TryParse(MinimumInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) value = 0;
            MinimumInput.text = Math.Max(0, value + delta).ToString(CultureInfo.InvariantCulture);
        }
        private void RenderDetails()
        {
            var snapshot = CurrentDetails;
            bool own = !previewDetails;
            InformationBody.SetActive(!blacklist); BlacklistBody.SetActive(blacklist);
            if (DetailsMemberScroll != null)
                DetailsMemberScroll.content = (RectTransform)(blacklist ? BlacklistBody : InformationBody).transform;
            BlacklistTab.gameObject.SetActive(own && ClanPermissions.CanManage(service.Role));
            SettingsTab.gameObject.SetActive(own && ClanPermissions.CanManage(service.Role));
            LeaveButton.gameObject.SetActive(own); JoinButton.gameObject.SetActive(!own);
            ShareClanButton.gameObject.SetActive(own); RefreshMembers.gameObject.SetActive(own);
            if (snapshot?.Clan == null)
            { DetailName.text = ""; DetailTag.text = DetailScore.text = StatMembers.text = StatType.text = StatMinimum.text = ""; DetailText.text = string.IsNullOrEmpty(service.Notice) ? "در حال دریافت اطلاعات…" : service.Notice; StatsText.text = ""; JoinButton.interactable = false; return; }
            var clan = snapshot.Clan;
            DetailEmblem.text = "نماد " + (clan.EmblemIndex + 1);
            DetailName.text = clan.Name; DetailTag.text = "#" + clan.Tag;
            DetailScore.text = clan.TotalScore.ToString("N0", CultureInfo.InvariantCulture) + " امتیاز";
            DetailText.text = clan.Description;
            StatsText.text = DesignedLayout ? "اعضا: " + clan.MemberCount + " • " + VisibilityName(clan.Visibility) + " • حداقل کاپ: " + clan.MinimumScore : "عملکرد";
            StatMembers.text = "اعضا\n" + clan.MemberCount + "/" + (clan.Capacity > 0 ? clan.Capacity.ToString() : "—");
            StatType.text = "نوع کلن\n" + VisibilityName(clan.Visibility);
            StatMinimum.text = "حداقل امتیاز\n" + clan.MinimumScore;
            JoinButton.interactable = service.Online && !service.Busy && !service.Snapshot.Exists && clan.Visibility != ClanVisibility.Closed;
            RenderMemberLists(snapshot, own);
        }
        private void RenderMemberLists(ClanSnapshot snapshot, bool own)
        {
            string signature = string.Join("|", snapshot.Members.Select(x => x.Id + ":" + x.Name + ":" + x.Role + ":" + x.Online + ":" + x.InGame));
            signature += "#" + string.Join("|", snapshot.Blocked.Select(x => x.Id)) + service.Role + service.Online + own + snapshot.Clan.Id;
            if (signature == memberSignature) return; memberSignature = signature;
            BeginList(memberItems); BeginList(onlineItems); BeginList(blockedItems);
            int index = 0, onlineIndex = 0, blockedIndex = 0;
            foreach (var member in snapshot.Members.OrderBy(x => x.Role).ThenBy(x => x.Name))
            {
                var row = Item(memberItems, index++, MemberTemplate, MemberRows);
                ConfigureMember(row, member, own);
                if (member.Online) ConfigureMember(Item(onlineItems, onlineIndex++, MemberTemplate, OnlineRows), member, own);
            }
            if (onlineIndex == 0) Item(onlineItems, 0, MemberTemplate, OnlineRows).Set("هیچ عضوی آنلاین نیست", "");
            foreach (var member in snapshot.Blocked)
            {
                var row = Item(blockedItems, blockedIndex++, MemberTemplate, BlacklistRows);
                row.Set(member.Name, "مسدود"); row.Clicked = ShowItemMenu;
                if (own && service.Online && ClanPermissions.CanManage(service.Role)) MemberAction(row, "رفع مسدودی", member, ClanOperation.Unblock);
            }
            if (blockedIndex == 0) Item(blockedItems, 0, MemberTemplate, BlacklistRows).Set("لیست سیاه خالی است", "");
        }
        private void ConfigureMember(ClanListItemView row, ClanMember member, bool own)
        {
            row.Set(member.Name, RoleName(member.Role) + " • " + (member.InGame ? "در بازی" : member.Online ? "آنلاین" : "آفلاین"), member.Id == service.AccountId);
            row.Clicked = ShowItemMenu;
            row.AddAction("نمایش پروفایل", () => ProfileRequested?.Invoke(member.Id));
            if (!own || !service.Online || member.Id == service.AccountId || !ClanPermissions.CanModerate(service.Role, member.Role)) return;
            if (member.Role == ClanRole.Pending) MemberAction(row, "تأیید عضویت", member, ClanOperation.ChangeRole, ClanRole.Member);
            else if (service.Role == ClanRole.Owner) MemberAction(row, member.Role == ClanRole.Admin ? "عزل از مدیریت" : "ارتقا به مدیر", member,
                ClanOperation.ChangeRole, member.Role == ClanRole.Admin ? ClanRole.Member : ClanRole.Admin);
            MemberAction(row, member.Role == ClanRole.Pending ? "رد درخواست" : "اخراج", member, ClanOperation.Kick);
            MemberAction(row, "مسدودسازی", member, ClanOperation.Block);
        }
        private void OpenClanMenu()
        {
            var clan = CurrentDetails?.Clan;
            if (clan == null) return;
            var actions = new List<ClanListItemView.ItemAction>();
            if (DesignedLayout)
            {
                actions.Add(new ClanListItemView.ItemAction { Label = "دعوت دوستان", Enabled = true, Invoke = () => ClanInviteRequested?.Invoke(clan.Tag) });
                if (!previewDetails)
                    actions.Add(new ClanListItemView.ItemAction { Label = "تازه‌سازی اعضا", Enabled = service.Online && !service.Busy,
                        Invoke = () => { if (service.Online && !service.Busy) _ = service.RefreshDetails(); } });
                if (!previewDetails && ClanPermissions.CanManage(service.Role))
                {
                    actions.Add(new ClanListItemView.ItemAction { Label = "ویرایش اتحاد", Enabled = !service.Busy, Invoke = () => OpenForm(true) });
                    actions.Add(new ClanListItemView.ItemAction { Label = blacklist ? "اعضای اتحاد" : "لیست سیاه", Enabled = true,
                        Invoke = () => { blacklist = !blacklist; RenderDetails(); } });
                }
            }
            actions.Add(new ClanListItemView.ItemAction { Label = "گزارش تخلف", Enabled = service.Online,
                Invoke = () => Confirm("دلیل گزارش کلن را وارد کنید.", () => Execute(new ClanCommand { Operation = ClanOperation.ReportClan, TargetId = clan.Id, Reason = ReportReason.text }), true) });
            ShowContext("امکانات", actions, (RectTransform)MoreButton.transform);
        }
        private void ShowItemMenu(ClanListItemView row)
        { if (row.MenuActions.Count > 0) ShowContext(row.HeadingText, row.MenuActions, (RectTransform)row.transform); }
        private void ShowContext(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform source)
        {
            foreach (var button in contextButtons) button.gameObject.SetActive(false);
            ContextTitle.text = title; int index = 0;
            foreach (var action in actions)
            {
                if (index == contextButtons.Count) contextButtons.Add(Instantiate(ContextActionTemplate, ContextBox, false));
                var button = contextButtons[index++]; button.gameObject.SetActive(true); button.interactable = action.Enabled;
                button.GetComponentInChildren<TMP_Text>().text = action.Label; button.onClick.RemoveAllListeners();
                var invoke = action.Invoke; button.onClick.AddListener(() => { ContextPanel.SetActive(false); invoke?.Invoke(); });
            }
            ContextBox.sizeDelta = new Vector2(400, 68 + index * 100);
            ContextPanel.SetActive(true); ContextPanel.transform.SetAsLastSibling();
            var host = (RectTransform)ContextPanel.transform;
            Vector3 local = host.InverseTransformPoint(source.position);
            float halfHeight = ContextBox.sizeDelta.y * .5f;
            ContextBox.anchoredPosition = new Vector2(Mathf.Clamp(local.x + 180, -host.rect.width * .5f + 220, host.rect.width * .5f - 220),
                Mathf.Clamp(local.y, -host.rect.height * .5f + halfHeight + 40, host.rect.height * .5f - halfHeight - 40));
        }
        private void MemberAction(ClanListItemView row, string label, ClanMember member, ClanOperation operation, ClanRole role = ClanRole.Member) =>
            row.AddAction(label, () => Confirm(label + " برای «" + member.Name + "» انجام شود؟",
                () => Execute(new ClanCommand { Operation = operation, TargetId = member.Id, Role = role })));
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
        private static string RoleName(ClanRole value) => value == ClanRole.Owner ? "مالک" : value == ClanRole.Admin ? "ادمین" : value == ClanRole.Pending ? "در انتظار تأیید" : "عضو";
    }
}
