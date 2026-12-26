using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Tetra.Voice.UI
{
    public sealed class VoiceRoomPanel : MonoBehaviour
    {
        [Serializable]
        private sealed class Slot
        {
            public GameObject root;
            public TMP_Text title;
            public TMP_Text detail;
            public Image avatar;
            public Button primary;
            public Button secondary;
        }

        [Header("Screens")]
        [SerializeField] private GameObject lobby, creation, roomPage, fullList, modal;
        [SerializeField] private GameObject creationDialog, confirmationDialog;
        [SerializeField] private TMP_Text roomTitle, status, listTitle, modalTitle, selectedName, requestsEmpty;
        [SerializeField] private Image selectedAvatar, modalAvatar;
        [SerializeField] private TMP_Text selectedStatus;
        [SerializeField] private Sprite userPlaceholder;
        [SerializeField] private Shader mutedIconShader;
        private Material mutedIconMaterial;
        private Button[] creationOptions;
        private Vector2 optionSize;
        private RectTransform chatButton, roomLock;
        [SerializeField] private AvatarDatabase avatars;

        [Header("Lobby and creation")]
        [SerializeField] private Button exitLobby;
        [SerializeField] private Button create, publicRoom, privateRoom, freeSpeech, approvedSpeech;
        [SerializeField] private Button confirmCreate, cancelCreate, previewEntry;
        [SerializeField] private ScrollRect roomScroll;
        [SerializeField] private List<Slot> roomSlots;
        [SerializeField] private TMP_Text lobbyMessage;
        [SerializeField] private Sprite unselectedOptionSprite;
        [SerializeField] private Sprite switchOffSprite;

        [Header("Room")]
        [SerializeField] private GameObject moderation, controls;
        [SerializeField] private RectTransform recentMembers, memberRecentPosition;
        [SerializeField] private CanvasGroup controlsState;
        [SerializeField] private Button requestsEnabled, blacklist, allMembers;
        [SerializeField] private ScrollRect requestScroll;
        [SerializeField] private List<Slot> requestSlots;
        [SerializeField] private Slot[] recentSlots;
        [SerializeField] private Button selectedProfile, memberMic, promote, kick, requestSpeak, previewSpeech, mic, leave;

        [Header("Lists and confirmation")]
        [SerializeField] private List<Slot> listSlots;
        [SerializeField] private ScrollRect peopleScroll;
        [SerializeField] private Button back;
        [SerializeField] private Button modalPrimary, modalSecondary, modalProfile, modalClose;

        private enum Page { Lobby, Create, Room, Members, Blocked }

        private readonly Dictionary<Button, UnityAction> listeners = new Dictionary<Button, UnityAction>();
        private readonly Dictionary<string, long> localLastSpoke = new Dictionary<string, long>();
        private readonly HashSet<string> speaking = new HashSet<string>();
        private VoiceRoomsPreview preview;
        private VoiceRoomSummary[] rooms = Array.Empty<VoiceRoomSummary>();
        private VoiceRoomDetails room;
        private Page page;
        private Action showPremiumRequired;
        private bool opened, busy, micPermissionPending, micPublishPending, layoutInitialized;
        private bool privateOption, permissionOption, previewMic;
        private int actionSequence, pollSequence;
        private string selectedId, managedRoomId, managedLeaseId;
        private Vector2 managerRecentMin, managerRecentMax;
        private float actionTime, nextPoll, pollExpiry, nextAudioSample, connectExpiry;
        private bool pollInFlight, roomsLoaded;
        private string confirmationAction, confirmationTarget, pollErrorMessage;
        private VoiceRoomPerson previewProfile;
        private bool ModalOpen => previewProfile != null || confirmationTarget != null;

        private VoiceRoomPerson Self => room?.Members.FirstOrDefault(person => person.Id == room.SelfId);
        private VoiceRoomPerson Selected => room?.Members.FirstOrDefault(person => person.Id == selectedId);
        private bool IsOwner => Self?.Role == "owner";
        private bool CanManage => IsOwner || Self?.Role == "admin";
        private bool CanManagePerson(VoiceRoomPerson person) => CanManage && person != null && person.Id != room.SelfId &&
            person.Role != "owner" && (IsOwner || person.Role == "member");
        private bool CanManageSelected => CanManagePerson(Selected);
        private static readonly Color SpeakingColor = new Color(.48f, 1f, .72f);
        private static readonly Color DetailColor = new Color(.84f, .91f, .97f);
        private bool AudioConnected => preview != null || (!string.IsNullOrEmpty(managedRoomId) &&
            VoiceChatManager.Instance?.CurrentRoomName == managedRoomId &&
            VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected);
        private bool Muted => preview != null ? !previewMic : VoiceChatManager.Instance?.IsMuted != false;

        public void Open(bool usePreview, Action showPremiumRequired, Action exit, RectTransform backToChat = null)
        {
            if (opened) return;
            chatButton = backToChat;
            if (chatButton != null && chatButton.parent == transform.parent)
            {
                chatButton.SetParent(transform, false);
                chatButton.SetSiblingIndex(creation.transform.GetSiblingIndex());
            }
            if (!layoutInitialized)
            {
                mutedIconMaterial = new Material(mutedIconShader);
                creationOptions = new[] { publicRoom, privateRoom, freeSpeech, approvedSpeech };
                AddIconShadow(approvedSpeech.transform.Find("Icon_Approval"));
                AddIconShadow(promote.transform.Find("Icon_Promote"));
                AddIconShadow(memberMic.transform.Find("Icon_Permission"));
                AddIconShadow(kick.transform.Find("Icon_Kick"));
                foreach (var slot in requestSlots)
                {
                    var check = slot.primary.transform.GetChild(0);
                    var bevel = check.gameObject.AddComponent<Shadow>();
                    bevel.effectColor = new Color(.55f, .34f, .12f, 1);
                    bevel.effectDistance = new Vector2(0, -3);
                    AddIconShadow(check);
                    AddIconShadow(slot.secondary.transform.GetChild(0));
                }
                roomLock = (RectTransform)roomTitle.transform.parent.Find("Icon_Lock");
                roomTitle.OnPreRenderText += PositionLock;
                foreach (var image in GetComponentsInChildren<Image>(true))
                    if (image.name.StartsWith("Icon_", StringComparison.Ordinal))
                        image.enabled = image.sprite != null;
                managerRecentMin = recentMembers.anchorMin;
                managerRecentMax = recentMembers.anchorMax;
                layoutInitialized = true;
            }
            opened = true;
            this.showPremiumRequired = showPremiumRequired;
            Bind(exitLobby, null, exit, allowWhileBusy: true);
#if !UNITY_EDITOR
            usePreview = false;
#endif
            preview = usePreview ? new VoiceRoomsPreview() : null;
            page = Page.Lobby;
            ResetScroll(roomScroll);
            roomsLoaded = false;
            pollErrorMessage = null;
            status.text = string.Empty;
            VoiceChatManager.OnStateChanged += OnVoiceConnection;
            VoiceChatManager.OnMicrophoneMuted += OnMicChanged;
            gameObject.SetActive(true);
            Render();
            Poll();
        }

        public void ShowCreation()
        {
            if (!opened || busy || room != null) return;
            if (preview == null && showPremiumRequired != null && VoiceRoomsProtocol.RequiresCreationPass())
            {
                showPremiumRequired();
                return;
            }
            privateOption = false;
            permissionOption = false;
            Show(Page.Create);
        }

        // Steps back one page. Returns false when the lobby itself should be closed.
        internal bool HandleBack()
        {
            if (!opened) return false;
            if (ModalOpen) { CloseModal(); return true; }
            switch (page)
            {
                case Page.Create:
                    if (!busy) Show(Page.Lobby);
                    return true;
                case Page.Members:
                case Page.Blocked:
                    Show(Page.Room);
                    return true;
                case Page.Room:
                    if (!busy) LeaveRoom();
                    return true;
                default:
                    return false;
            }
        }

        public void Close()
        {
            if (!opened) return;
            opened = false;
            actionSequence++;
            pollSequence++;
            busy = pollInFlight = micPermissionPending = false;
            VoiceChatManager.OnStateChanged -= OnVoiceConnection;
            VoiceChatManager.OnMicrophoneMuted -= OnMicChanged;
            ReleaseRoom();
            room = null;
            rooms = Array.Empty<VoiceRoomSummary>();
            ClearRoomUi();
            if (gameObject.activeInHierarchy && chatButton != null && chatButton.parent == transform)
                chatButton.SetParent(transform.parent, false);
            gameObject.SetActive(false);
            creation.SetActive(false);
            modal.SetActive(false);
            roomPage.SetActive(false);
            fullList.SetActive(false);
            lobby.SetActive(false);
        }

        private void OnDisable()
        {
            if (opened) Close();
        }

        private void OnDestroy()
        {
            if (mutedIconMaterial != null) Destroy(mutedIconMaterial);
        }

        private static void AddIconShadow(Transform icon)
        {
            var shadow = icon.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.08f, .035f, .01f, .85f);
            shadow.effectDistance = new Vector2(1.5f, -3f);
        }

        private void Update()
        {
            if (!opened) return;
            float now = Time.unscaledTime;
            if (busy && now >= actionTime)
            {
                actionSequence++;
                busy = false;
                SetStatus("پاسخی از سرور نرسید");
                nextPoll = 0;
                Render();
            }
            if (pollInFlight && now >= pollExpiry)
            {
                pollInFlight = false;
                pollSequence++;
                SetPollError("timeout");
            }
            if (!busy && !pollInFlight && now >= nextPoll) Poll();

            if (managedRoomId != null && connectExpiry > 0 && now >= connectExpiry)
            {
                ReleaseRoom();
                ApplyRoom(null);
                SetStatus("اتصال صوتی برقرار نشد");
                Render();
            }
            if (AudioConnected && now >= nextAudioSample)
            {
                nextAudioSample = now + .5f;
                SampleAudio();
            }
        }

        private void Poll()
        {
            nextPoll = Time.unscaledTime + 2.5f;
            pollExpiry = Time.unscaledTime + 8;
            pollInFlight = true;
            int request = ++pollSequence;
            int generation = actionSequence;
            Send(new VoiceRoomCommand {
                Action = "state", RoomId = managedRoomId, LeaseId = managedLeaseId,
                Speaking = AudioConnected && !Muted && room != null && speaking.Contains(room.SelfId)
            }, reply =>
            {
                if (this == null || !opened || request != pollSequence) return;
                pollInFlight = false;
                if (generation != actionSequence || busy) return;
                if (reply.Ok)
                {
                    if (pollErrorMessage != null && CurrentStatusIsPollError()) SetStatus(string.Empty);
                    pollErrorMessage = null;
                    ApplyReply(reply);
                }
                else if (reply.Error == "room_missing" || reply.Error == "not_member" || reply.Error == "blocked")
                {
                    ApplyRoom(null);
                    SetStatus(ErrorText(reply.Error));
                    Render();
                }
                else if (preview == null) SetPollError(reply.Error);
            });
        }

        private void Perform(string action, string id = null, string target = null, bool enabled = false,
            bool block = false, Action onSuccess = null)
        {
            if (busy || !opened) return;
            if (preview == null && (action == "create" || action == "enter"))
            {
                var voice = VoiceChatManager.Instance;
                if (voice == null || !voice.CanConnectToRoom)
                {
                    SetStatus(voice == null || voice.IsFriendlyMode ? "سرویس صدا در دسترس نیست" : "اتصال قبلی هنوز بسته نشده است");
                    Render();
                    return;
                }
            }
            busy = true;
            actionTime = Time.unscaledTime + 12;
            int generation = ++actionSequence;
            var command = new VoiceRoomCommand {
                Action = action, RoomId = id ?? room?.RoomId, LeaseId = managedLeaseId,
                TargetId = target, Enabled = enabled, Block = block,
                IsPrivate = privateOption, RequireSpeakPermission = permissionOption
            };
            Render();
            Send(command, reply =>
            {
                if (this == null || !opened || generation != actionSequence)
                {
                    if (preview == null && !string.IsNullOrEmpty(reply.Token) && reply.Room != null &&
                        reply.LeaseId != managedLeaseId)
                        SendLeave(reply.Room.RoomId, reply.LeaseId);
                    return;
                }
                busy = false;
                if (!reply.Ok)
                {
                    SetStatus(ErrorText(reply.Error));
                    if (preview == null) GameLog.LogWarning($"[Voice] LiveKitV2 {action}: {reply.Error}");
                    if (action == "create" && reply.Error == "premium_required" && showPremiumRequired != null)
                    {
                        SetStatus(string.Empty);
                        Show(Page.Lobby);
                        showPremiumRequired();
                        return;
                    }
                    Render();
                    return;
                }
                SetStatus(reply.Outcome == "pending" ? "درخواست ورود ارسال شد" : string.Empty);
                ApplyReply(reply);
                onSuccess?.Invoke();
            });
        }

        private void Send(VoiceRoomCommand command, Action<VoiceRoomReply> completed)
        {
            if (preview != null) completed(preview.Execute(command));
            else VoiceRoomsProtocol.Send(command, completed);
        }

        private static void SendLeave(string id, string leaseId)
        {
            if (!string.IsNullOrEmpty(leaseId))
                VoiceRoomsProtocol.Send(new VoiceRoomCommand { Action = "leave", RoomId = id, LeaseId = leaseId }, _ => { });
        }

        private void ApplyReply(VoiceRoomReply reply)
        {
            if (reply.Rooms != null)
            {
                rooms = reply.Rooms;
                roomsLoaded = true;
            }
            var snapshot = reply.Room;
            if (preview == null && !string.IsNullOrEmpty(reply.Token) && snapshot != null)
            {
                var voice = VoiceChatManager.Instance;
                managedRoomId = snapshot.RoomId;
                managedLeaseId = reply.LeaseId;
                connectExpiry = Time.unscaledTime + 20;
                if (voice == null || string.IsNullOrEmpty(reply.ServerUrl) || string.IsNullOrEmpty(managedLeaseId) ||
                    !voice.ConnectManagedRoom(snapshot.RoomId, reply.ServerUrl, reply.Token))
                {
                    if (managedRoomId != null) ReleaseRoom();
                    snapshot = null;
                    SetStatus("اتصال صوتی برقرار نشد");
                }
            }

            // A state reply may contain a server-side reservation from an earlier client instance.
            if (preview == null && snapshot != null && snapshot.RoomId != managedRoomId) snapshot = null;
            ApplyRoom(snapshot);
            Render();
        }

        private void ApplyRoom(VoiceRoomDetails snapshot)
        {
            bool hadRoom = room != null;
            if (snapshot == null)
            {
                if (hadRoom || managedRoomId != null)
                {
                    // A late state or action reply must not outlive this membership.
                    actionSequence++;
                    pollSequence++;
                    busy = pollInFlight = false;
                    ReleaseRoom();
                    ClearRoomUi();
                    page = Page.Lobby;
                }
                room = null;
                return;
            }

            snapshot.Members ??= Array.Empty<VoiceRoomPerson>();
            snapshot.Requests ??= Array.Empty<VoiceRoomPerson>();
            snapshot.Blocked ??= Array.Empty<VoiceRoomPerson>();
            if (!hadRoom || room.RoomId != snapshot.RoomId)
            {
                ClearRoomUi();
                page = Page.Room;
            }
            room = snapshot;

            if (!CanManage && page == Page.Blocked) page = Page.Room;
            if (Selected == null) selectedId = null;
            if (ModalOpen && !ModalTargetExists()) CloseModal();
            if (Self?.CanSpeak != true)
            {
                micPermissionPending = false;
                if (Muted && !micPublishPending) return;
                micPublishPending = false;
                if (preview != null) previewMic = false;
                else if (AudioConnected) VoiceChatManager.Instance.ToggleMicrophone(true);
            }
        }

        private void ClearRoomUi()
        {
            selectedId = null;
            previewMic = micPermissionPending = micPublishPending = false;
            ResetScroll(requestScroll);
            localLastSpoke.Clear();
            speaking.Clear();
            CloseModal();
        }

        private void ReleaseRoom()
        {
            var id = managedRoomId;
            var lease = managedLeaseId;
            managedRoomId = null;
            managedLeaseId = null;
            connectExpiry = 0;
            if (id == null) return;
            SendLeave(id, lease);
            if (VoiceChatManager.Instance?.CurrentRoomName == id)
                VoiceChatManager.Instance.Disconnect();
        }

        private void LeaveRoom()
        {
            if (preview != null)
                ApplyReply(preview.Execute(new VoiceRoomCommand { Action = "leave", RoomId = room.RoomId }));
            else
                ApplyRoom(null);
            SetStatus(string.Empty);
            nextPoll = 0;
            Render();
        }

        private void OnVoiceConnection(VoiceConnectionState state)
        {
            if (managedRoomId == null) return;
            if (state == VoiceConnectionState.Connected)
            {
                connectExpiry = 0;
                SetStatus(string.Empty);
            }
            else if (state == VoiceConnectionState.Error || state == VoiceConnectionState.Disconnected)
            {
                ReleaseRoom();
                ApplyRoom(null);
                nextPoll = 0;
                SetStatus("اتصال صوتی قطع شد");
            }
            Render();
        }

        private void OnMicChanged(bool _) => Render();

        private void Show(Page next)
        {
            page = next;
            if (next == Page.Members || next == Page.Blocked) ResetScroll(peopleScroll);
            Render();
        }

        private void PositionLock(TMP_TextInfo info)
        {
            if (!roomLock.gameObject.activeSelf || info.characterCount == 0) return;
            float right = 0, top = float.MinValue, bottom = float.MaxValue;
            for (int i = 0; i < info.characterCount; i++)
            {
                var glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;
                right = Mathf.Max(right, glyph.topRight.x);
                top = Mathf.Max(top, glyph.topRight.y);
                bottom = Mathf.Min(bottom, glyph.bottomLeft.y);
            }
            if (top < bottom) return;
            var center = roomTitle.rectTransform.localPosition;
            roomLock.anchoredPosition = new Vector2(center.x + right + 42f, center.y + (top + bottom) * .5f);
        }

        private void UpdateLobbyButtons()
        {
            bool visible = room == null && !ModalOpen && (page == Page.Lobby || page == Page.Create);
            exitLobby.gameObject.SetActive(visible);
            if (chatButton != null) chatButton.gameObject.SetActive(!opened || visible);
        }

        private static void SetPanelVisible(GameObject panel, bool visible, GameObject dialog = null)
        {
            // ClosePanel keeps the object active until its exit tween finishes.
            var group = panel.GetComponent<CanvasGroup>();
            if (visible == (panel.activeSelf && group.interactable)) return;
            if (visible)
            {
                if (panel.activeSelf) panel.SetActive(false);
                if (dialog != null) dialog.SetActive(true);
                panel.SetActive(true);
                return;
            }

            if (dialog != null) AutoPanelAnimator.ClosePopup(dialog);
            AutoPanelAnimator.ClosePopup(panel);
            if (dialog != null) group.blocksRaycasts = true;
        }

        private void Render()
        {
            if (!opened) return;
            UpdateLobbyButtons();
            bool showingList = page == Page.Members || page == Page.Blocked;
            SetPanelVisible(lobby, page == Page.Lobby || page == Page.Create);
            SetPanelVisible(creation, page == Page.Create, creationDialog);
            SetPanelVisible(roomPage, page == Page.Room);
            SetPanelVisible(fullList, showingList);
            if (page == Page.Lobby) RenderLobby();
            else status.gameObject.SetActive(true);
            if (page == Page.Create) RenderCreation();
            if (page == Page.Room && room != null) RenderRoom();
            if (showingList && room != null) RenderFullList();
            if (ModalOpen) RenderModal();
        }

        private static void ResetScroll(ScrollRect scroll)
        {
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
        }

        private void LayoutRows(ScrollRect scroll, List<Slot> slots, int count, float visibleRows, float inset)
        {
            var content = scroll.content;
            while (slots.Count < count)
            {
                var row = Instantiate(slots[0].root, content);
                slots.Add(new Slot {
                    root = row,
                    title = row.transform.Find("Name").GetComponent<TMP_Text>(),
                    detail = row.transform.Find(scroll == roomScroll ? "Capacity" : "Activity")?.GetComponent<TMP_Text>(),
                    avatar = row.transform.Find("ProfileIMG/ProfileIMG2ndBG/Avatar").GetComponent<Image>(),
                    primary = row.transform.Find(scroll == roomScroll ? "Enter" : scroll == requestScroll ? "Approve" : "Action").GetComponent<Button>(),
                    secondary = row.transform.Find("Reject")?.GetComponent<Button>()
                });
            }

            float rows = Mathf.Max(visibleRows, count);
            content.anchorMin = new Vector2(0, 1f - rows / visibleRows);
            for (int i = 0; i < count; i++)
            {
                var rect = (RectTransform)slots[i].root.transform;
                rect.anchorMin = new Vector2(inset, 1f - (i + .95f) / rows);
                rect.anchorMax = new Vector2(1f - inset, 1f - (i + .05f) / rows);
            }
        }

        private void RenderLobby()
        {
            bool showLobbyMessage = rooms.Length == 0;
            lobbyMessage.gameObject.SetActive(showLobbyMessage);
            lobbyMessage.text = pollErrorMessage ?? (roomsLoaded ? "فعلاً اتاق فعالی نیست" : "در حال دریافت اتاق‌ها…");
            status.gameObject.SetActive(!showLobbyMessage || pollErrorMessage == null);
            var pending = preview == null ? null : rooms.FirstOrDefault(item => item.Entry == "pending");
            float bottom = pending != null ? .16f : string.IsNullOrEmpty(status.text) ? 0f : .055f;
            roomScroll.viewport.anchorMin = new Vector2(0, bottom);
            LayoutRows(roomScroll, roomSlots, rooms.Length, (.803f - bottom) / .133f, .043f);
            for (int i = 0; i < roomSlots.Count; i++)
            {
                var slot = roomSlots[i];
                var item = i < rooms.Length ? rooms[i] : null;
                slot.root.SetActive(item != null);
                if (item == null) continue;
                slot.title.text = DisplayName(item.Name);
                SetAvatarKey(slot.avatar, item.CreatorAvatarKey);
                Bind(slot.root.GetComponent<Button>(), null, () => ShowProfile(new VoiceRoomPerson {
                    Id = item.CreatorId, Name = item.Name, Avatar = item.CreatorAvatarKey
                }), !string.IsNullOrEmpty(item.CreatorId));
                string privacy = item.IsPrivate ? "خصوصی" : "عمومی";
                slot.detail.text = PersianDigits($"{privacy}  ·  {item.Count} از {VoiceRoomsProtocol.Capacity} نفر");
                bool full = item.Count >= VoiceRoomsProtocol.Capacity;
                bool canRequest = item.IsPrivate && item.Entry == "open" && item.RequestsEnabled;
                bool canEnter = item.Entry != "blocked" && item.Entry != "pending" &&
                    (canRequest || ((!item.IsPrivate || item.Entry == "approved") && !full));
                string label = item.Entry switch {
                    "blocked" => "مسدود",
                    "pending" => "در انتظار",
                    _ when canRequest => "درخواست",
                    _ when item.IsPrivate && item.Entry != "approved" => "بسته",
                    _ when full => "تکمیل",
                    _ => "ورود"
                };
                Bind(slot.primary, label, () => Perform("enter", item.RoomId), canEnter);
                slot.primary.image.overrideSprite = !canEnter ? unselectedOptionSprite : canRequest ? publicRoom.image.sprite : null;
            }
            previewEntry.gameObject.SetActive(pending != null);
            Bind(previewEntry, "تأیید آزمایشی ورود", () => Perform("previewApproveEntry", pending?.RoomId), pending != null);
            Bind(create, null, ShowCreation);
        }

        private void RenderCreation()
        {
            Choice(publicRoom, !privateOption, () => privateOption = false);
            Choice(privateRoom, privateOption, () => privateOption = true);
            Choice(freeSpeech, !permissionOption, () => permissionOption = false);
            Choice(approvedSpeech, permissionOption, () => permissionOption = true);
            Bind(confirmCreate, null, () => Perform("create"));
            Bind(cancelCreate, null, () => Show(Page.Lobby));
        }

        private void LateUpdate()
        {
            if (!opened || page != Page.Create) return;
            var size = ((RectTransform)publicRoom.transform).rect.size;
            if (size == optionSize || size.x <= 0 || size.y <= 0) return;
            optionSize = size;
            float gap = 8f / publicRoom.image.canvas.scaleFactor;
            float iconSize = Mathf.Min(size.y * .48f, size.x * .168f);
            float available = size.x * .9f - gap - iconSize;
            float widest = 1f;
            foreach (var option in creationOptions)
            {
                var label = option.GetComponentInChildren<TMP_Text>();
                label.fontSize = 44f;
                widest = Mathf.Max(widest, label.GetPreferredValues().x);
            }
            float fontSize = Mathf.Min(44f, 44f * available / widest, size.y * .54f);
            foreach (var option in creationOptions)
            {
                var label = option.GetComponentInChildren<TMP_Text>();
                label.fontSize = fontSize;
                float width = label.GetPreferredValues().x;
                var text = label.rectTransform;
                var icon = (RectTransform)option.transform.GetChild(1);
                icon.anchorMin = icon.anchorMax = text.anchorMin = text.anchorMax = Vector2.one * .5f;
                text.sizeDelta = new Vector2(width + 2f, size.y * .86f);
                icon.sizeDelta = Vector2.one * iconSize;
                text.anchoredPosition = Vector2.left * ((gap + iconSize) * .5f);
                icon.anchoredPosition = Vector2.right * ((gap + width) * .5f);
            }
        }

        private void Choice(Button button, bool selected, Action choose)
        {
            button.image.overrideSprite = selected ? null : unselectedOptionSprite;
            Bind(button, null, () => { choose(); Render(); });
        }

        private void RenderRoom()
        {
            roomLock.gameObject.SetActive(room.IsPrivate);
            roomTitle.text = $"{(room.IsPrivate ? "خصوصی" : "عمومی")}  •  {(IsOwner ? "شما" : DisplayName(room.Name))}";
            moderation.SetActive(CanManage);
            controls.SetActive(CanManage);
            recentMembers.anchorMin = CanManage ? managerRecentMin : memberRecentPosition.anchorMin;
            recentMembers.anchorMax = CanManage ? managerRecentMax : memberRecentPosition.anchorMax;
            if (CanManage)
            {
                requestsEnabled.gameObject.SetActive(room.IsPrivate);
                requestsEnabled.transform.Find("Icon_Switch").GetComponent<Image>().overrideSprite =
                    room.RequestsEnabled ? null : switchOffSprite;
                Bind(requestsEnabled, room.RequestsEnabled ? "درخواست‌ها باز" : "درخواست‌ها بسته",
                    () => Perform("setRequests", enabled: !room.RequestsEnabled));
                Bind(blacklist, null, () => Show(Page.Blocked));
                RenderRequests();
                controlsState.alpha = CanManageSelected ? 1f : .83f;
                controlsState.interactable = CanManageSelected;
                controlsState.blocksRaycasts = CanManageSelected;
                var target = CanManageSelected ? Selected : null;
                selectedName.text = target == null ? "عضوی را انتخاب کنید" : DisplayName(target.Name);
                selectedStatus.text = target == null ? "" : target.Role == "admin" ? "مدیر" :
                    target.SpeakRequested ? "درخواست صحبت" : !target.CanSpeak ? "شنونده" :
                    speaking.Contains(target.Id) ? "در حال صحبت" : target.MicOn ? "میکروفون روشن" : "میکروفون خاموش";
                selectedStatus.color = DetailColor;
                LayoutSelectedMember(target != null);
                selectedAvatar.material = target == null ? mutedIconMaterial : null;
                if (target != null) SetAvatar(selectedAvatar, target);
                else
                {
                    selectedAvatar.sprite = userPlaceholder;
                    selectedAvatar.preserveAspect = true;
                    selectedAvatar.color = Color.white;
                }
                Bind(selectedProfile, null, () => ShowProfile(target), CanManageSelected);
                Bind(memberMic, target?.SpeakRequested == true ? "تأیید صحبت" :
                    target?.CanSpeak == true ? "لغو اجازه" : "اجازه صحبت",
                    () => Perform("setSpeak", target: target.Id, enabled: !target.CanSpeak), CanManageSelected);
                Bind(promote, null, () => Perform("promote", target: target.Id), CanManageSelected && IsOwner && target?.Role == "member");
                Bind(kick, null, () => Confirm("kick", target), CanManageSelected);
                StyleAction(memberMic, "Icon_Permission");
                StyleAction(promote, "Icon_Promote");
                StyleAction(kick, "Icon_Kick");
            }
            var recent = room.Members.OrderByDescending(person => speaking.Contains(person.Id))
                .ThenByDescending(LastSpoke).ThenByDescending(person => person.JoinedAt)
                .Take(recentSlots.Length).ToArray();
            for (int i = 0; i < recentSlots.Length; i++)
            {
                var person = i < recent.Length ? recent[i] : null;
                var slot = recentSlots[i];
                RenderPerson(slot, person);
                if (person != null) Bind(slot.primary, null, () => SelectPerson(person), !CanManage || CanManagePerson(person));
            }
            Bind(allMembers, $"همه  {room.Members.Length}/{VoiceRoomsProtocol.Capacity}", () => Show(Page.Members));
            bool maySpeak = Self?.CanSpeak == true;
            bool pending = Self?.SpeakRequested == true;
            requestSpeak.gameObject.SetActive(!CanManage && room.RequireSpeakPermission && !maySpeak);
            Bind(requestSpeak, pending ? "در انتظار تأیید" : "درخواست صحبت",
                () => Perform("requestSpeak"), !maySpeak && !pending && AudioConnected && Self != null);
            previewSpeech.gameObject.SetActive(preview != null && pending);
            Bind(previewSpeech, "تأیید آزمایشی صحبت", () => Perform("previewApproveSpeech"), pending);
            bool micLive = AudioConnected && maySpeak && !Muted && !micPublishPending;
            SetMicIcons(mic.transform, maySpeak, micLive);
            mic.transform.Find("Icon_Locked")?.gameObject.SetActive(!maySpeak);
            mic.image.color = micLive ? SpeakingColor : Color.white;
            Bind(mic, !AudioConnected ? "اتصال…" : micPublishPending || micPermissionPending ? "انتظار…" :
                !maySpeak ? "بسته" : micLive ? "روشن" : "خاموش",
                () => SetMic(Muted), AudioConnected && maySpeak && !micPermissionPending && !micPublishPending);
            Bind(leave, null, LeaveRoom);
        }

        private void LayoutSelectedMember(bool selected)
        {
            var name = selectedName.rectTransform;
            var detail = selectedStatus.rectTransform;
            float gap = selected ? 4f / selectedName.canvas.scaleFactor : 0f;
            float height = ((RectTransform)name.parent).rect.height * .36f;
            float line = selected ? (height - gap) * .5f : height;
            name.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, line);
            name.anchoredPosition = new Vector2(0, selected ? (line + gap) * .5f : 0);
            detail.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, line);
            detail.anchoredPosition = new Vector2(0, -(line + gap) * .5f);
        }

        private void StyleAction(Button button, string iconName)
        {
            bool enabled = button.interactable;
            button.image.overrideSprite = enabled ? null : unselectedOptionSprite;
            var tint = enabled ? Color.white : new Color(.7f, .7f, .7f, .48f);
            button.GetComponentInChildren<TMP_Text>(true).color = tint;
            var icon = button.transform.Find(iconName).GetComponent<Image>();
            icon.material = enabled ? null : mutedIconMaterial;
            icon.color = tint;
            if (icon.TryGetComponent<Shadow>(out var shadow)) shadow.enabled = enabled;
        }

        private void RenderRequests()
        {
            requestsEmpty.gameObject.SetActive(room.Requests.Length == 0);
            LayoutRows(requestScroll, requestSlots, room.Requests.Length, room.Requests.Length <= 2 ? 2f : 2.65f, .021f);
            for (int i = 0; i < requestSlots.Count; i++)
            {
                var slot = requestSlots[i];
                var person = i < room.Requests.Length ? room.Requests[i] : null;
                RenderPerson(slot, person, false);
                if (person == null) continue;
                Bind(slot.root.GetComponent<Button>(), null, () => ShowProfile(person));
                Bind(slot.primary, null, () => Perform("approve", target: person.Id));
                Bind(slot.secondary, null, () => Confirm("reject", person));
            }
        }

        private void RenderFullList()
        {
            bool blocked = page == Page.Blocked;
            var people = blocked ? room.Blocked : room.Members;
            listTitle.text = people.Length == 0 ? (blocked ? "کسی مسدود نیست" : "اتاق خالی است") :
                PersianDigits(blocked ? $"لیست سیاه  ({people.Length})" : $"اعضا  {people.Length}/{VoiceRoomsProtocol.Capacity}");
            LayoutRows(peopleScroll, listSlots, people.Length, 7.5f, .032f);
            for (int i = 0; i < listSlots.Count; i++)
            {
                var item = i < people.Length ? people[i] : null;
                RenderPerson(listSlots[i], item, !blocked);
                if (item == null) continue;
                Bind(listSlots[i].root.GetComponent<Button>(), null, () => ShowProfile(item));
                var action = listSlots[i].primary;
                action.gameObject.SetActive(blocked || item.Id != room.SelfId);
                action.image.overrideSprite = !blocked && CanManagePerson(item) ? publicRoom.image.sprite : null;
                var nameRect = listSlots[i].title.rectTransform;
                nameRect.anchorMin = blocked ? new Vector2(.328f, .12f) : new Vector2(.405f, .48f);
                nameRect.anchorMax = new Vector2(.812f, blocked ? .88f : .916f);
                if (blocked) Bind(listSlots[i].primary, "رفع مسدودی", () => Perform("unblock", target: item.Id));
                else Bind(listSlots[i].primary, CanManagePerson(item) ? "مدیریت" : "پروفایل", () => SelectPerson(item));
            }
            Bind(back, null, () => Show(Page.Room));
        }

        private void SelectPerson(VoiceRoomPerson person)
        {
            if (CanManagePerson(person))
            {
                selectedId = person.Id;
                Show(Page.Room);
            }
            else ShowProfile(person);
        }

        private void ShowProfile(VoiceRoomPerson person)
        {
            if (person == null) return;
            if (preview == null)
            {
                if (ProfilePanelUI.Instance != null)
                    ProfilePanelUI.Instance.OpenProfileFromNetwork(person.Id);
                return;
            }

            // Preview accounts have no server profile.
            previewProfile = person;
            SetPanelVisible(modal, true, confirmationDialog);
            RenderModal();
        }

        private void Confirm(string action, VoiceRoomPerson person)
        {
            confirmationAction = action;
            confirmationTarget = person.Id;
            SetPanelVisible(modal, true, confirmationDialog);
            RenderModal();
        }

        private VoiceRoomPerson ModalPerson() => previewProfile ?? (confirmationAction == "reject" ? room?.Requests : room?.Members)
            ?.FirstOrDefault(person => person.Id == confirmationTarget);

        private bool ModalTargetExists()
        {
            var person = ModalPerson();
            return person != null && (previewProfile != null || (CanManage && (confirmationAction == "reject" ||
                (person.Id != room.SelfId && person.Role != "owner" && (IsOwner || person.Role == "member")))));
        }

        private void RenderModal()
        {
            UpdateLobbyButtons();
            var person = ModalPerson();
            if (person == null) { CloseModal(); return; }
            bool eject = confirmationAction == "kick";
            modalTitle.text = DisplayName(person.Name);
            SetAvatar(modalAvatar, person);
            bool confirming = previewProfile == null;
            modalPrimary.gameObject.SetActive(confirming);
            modalSecondary.gameObject.SetActive(confirming);
            modalProfile.gameObject.SetActive(confirming);
            if (confirming)
            {
                Bind(modalProfile, "نمایش پروفایل", () => ShowProfile(person));
                Bind(modalPrimary, eject ? "فقط اخراج" : "فقط رد درخواست", () => SubmitConfirmation(false));
                Bind(modalSecondary, eject ? "اخراج و مسدودسازی" : "رد و مسدودسازی", () => SubmitConfirmation(true));
            }
            Bind(modalClose, null, CloseModal, allowWhileBusy: true);
        }

        private void SubmitConfirmation(bool block)
        {
            if (!ModalTargetExists()) { CloseModal(); return; }
            string action = confirmationAction;
            string target = confirmationTarget;
            CloseModal();
            Perform(action, target: target, block: block);
        }

        private void CloseModal()
        {
            SetPanelVisible(modal, false, confirmationDialog);
            previewProfile = null;
            confirmationAction = confirmationTarget = null;
            UpdateLobbyButtons();
        }

        private void SetMic(bool enabled)
        {
            var self = Self;
            if (self == null || !AudioConnected || (enabled && !self.CanSpeak)) return;
            if (preview != null)
            {
                previewMic = enabled;
                self.MicOn = enabled;
                if (enabled)
                {
                    speaking.Add(room.SelfId);
                    localLastSpoke[room.SelfId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }
                else speaking.Remove(room.SelfId);
                Render();
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (enabled && !Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (micPermissionPending) return;
                micPermissionPending = true;
                string lease = managedLeaseId;
                var events = new PermissionCallbacks();
                events.PermissionGranted += _ => FinishMicPermission(lease, true);
                events.PermissionDenied += _ => FinishMicPermission(lease, false);
                Permission.RequestUserPermission(Permission.Microphone, events);
                Render();
                return;
            }
#endif
            string currentLease = managedLeaseId;
            if (!enabled) VoiceChatManager.Instance.ToggleMicrophone(true);
            Perform("setOwnMic", enabled: enabled, onSuccess: () =>
            {
                if (!enabled || currentLease != managedLeaseId || !AudioConnected || Self?.CanSpeak != true)
                    return;

                micPublishPending = true;
                Render();
                VoiceChatManager.Instance.SetManagedMicrophone(true, (published, reason) =>
                {
                    if (this == null || !opened || currentLease != managedLeaseId) return;
                    micPublishPending = false;
                    if (!published)
                    {
                        string message = reason == "permission_timeout" ? "اجازهٔ انتشار میکروفون از LiveKit نرسید" :
                            reason == "publish_timeout" ? "LiveKit به انتشار میکروفون پاسخ نداد" :
                            "میکروفون به اتاق وصل نشد";
                        GameLog.LogWarning("[Voice] Managed microphone publication: " + reason);
                        SetStatus(message);
                        Perform("setOwnMic", enabled: false, onSuccess: () => SetStatus(message));
                    }
                    Render();
                });
            });
        }

        private void FinishMicPermission(string lease, bool granted)
        {
            if (this == null || !opened || !micPermissionPending || managedLeaseId != lease) return;
            micPermissionPending = false;
            if (!granted) SetStatus("مجوز میکروفون داده نشد");
            else if (!busy && AudioConnected && Self?.CanSpeak == true) SetMic(true);
            Render();
        }

        private void SampleAudio()
        {
            if (room == null || preview != null) return;
            bool changed = false;
            long time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach (var person in room.Members)
            {
                bool active = person.Id == room.SelfId ? VoiceParticipants.IsSpeaking(null) :
                    !string.IsNullOrEmpty(person.Identity) && VoiceParticipants.IsSpeaking(person.Identity);
                if (active)
                {
                    localLastSpoke[person.Id] = time;
                    changed |= speaking.Add(person.Id);
                }
                else changed |= speaking.Remove(person.Id);
            }
            if (changed) Render();
        }

        private long LastSpoke(VoiceRoomPerson person) => localLastSpoke.TryGetValue(person.Id, out long time)
            ? Math.Max(time, person.LastSpokeAt) : person.LastSpokeAt;

        private static string PersianDigits(string text)
        {
            // These RTL labels lay out Persian digits right to left, including the fraction separator.
            char[] result = null;
            int start = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\0';
                if (c >= '٠' && c <= '٩') c = (char)('0' + c - '٠');
                if (c >= '0' && c <= '9') c = (char)('۰' + c - '0');
                if (c >= '۰' && c <= '۹')
                {
                    result ??= text.ToCharArray();
                    if (start < 0) start = i;
                    result[i] = c;
                }
                else if (start >= 0)
                {
                    if (c == '/' && i + 1 < text.Length && char.IsDigit(text[i + 1])) continue;
                    if (i - start > 1) Array.Reverse(result, start, i - start);
                    start = -1;
                }
            }
            return result == null ? text : new string(result);
        }

        private static string DisplayName(string name) => string.IsNullOrWhiteSpace(name) ? "بدون نام" :
            PersianDigits(name.Trim().Replace('\n', ' ').Replace('\r', ' '));

        private static void SetMicIcons(Transform parent, bool visible, bool on)
        {
            parent.Find("Icon_MicOn")?.gameObject.SetActive(visible && on);
            parent.Find("Icon_MicOff")?.gameObject.SetActive(visible && !on);
        }

        private void RenderPerson(Slot slot, VoiceRoomPerson person, bool showState = true)
        {
            slot.root.SetActive(person != null);
            if (person == null) return;
            slot.title.text = DisplayName(person.Name);
            bool active = showState && speaking.Contains(person.Id);
            slot.title.color = active ? SpeakingColor : Color.white;
            if (slot.detail != null)
            {
                bool self = person.Id == room.SelfId;
                string role = self ? "شما" : person.Role == "owner" ? "مالک" : person.Role == "admin" ? "مدیر" : "";
                bool micOn = self ? AudioConnected && !Muted && person.CanSpeak : person.MicOn;
                bool recent = slot.root.transform.parent == recentMembers;
                SetMicIcons(recent ? slot.avatar.transform.parent.parent : slot.root.transform, showState, active || micOn);
                if (recent)
                    slot.root.GetComponent<Image>().color = CanManage && selectedId == person.Id
                        ? new Color(1f, .84f, .45f, .95f) : new Color(1f, 1f, 1f, .09f);
                slot.detail.color = active ? SpeakingColor : DetailColor;
                if (role.Length == 0) role = person.CanSpeak ? "عضو" : "شنونده";
                slot.detail.text = !showState ? "" : active ? "در حال صحبت" :
                    person.SpeakRequested && CanManage ? "درخواست صحبت" : role;
            }
            SetAvatar(slot.avatar, person);
        }

        private void SetAvatar(Image image, VoiceRoomPerson person) =>
            SetAvatarKey(image, person?.Avatar, person != null);

        private void SetAvatarKey(Image image, string key, bool hasPerson = true)
        {
            if (image == null) return;
            image.sprite = !hasPerson || avatars == null ? null :
                (string.IsNullOrWhiteSpace(key) ? null : avatars.GetSprite(key)) ?? avatars.GetSprite("Avatar01");
            image.preserveAspect = true;
            image.color = image.sprite == null ? new Color(.28f, .34f, .42f) : Color.white;
        }

        private void Bind(Button button, string label, Action click, bool allowed = true, bool allowWhileBusy = false)
        {
            if (listeners.TryGetValue(button, out var previous)) button.onClick.RemoveListener(previous);
            UnityAction listener = () => click();
            listeners[button] = listener;
            button.onClick.AddListener(listener);
            button.interactable = allowed && (!busy || allowWhileBusy);
            if (label != null)
            {
                var text = button.GetComponentInChildren<TMP_Text>(true);
                if (text != null) text.text = PersianDigits(label);
            }
        }

        private void SetStatus(string message) => status.text = message;

        private void SetPollError(string error)
        {
            string message = ErrorText(error);
            if (pollErrorMessage != message)
                GameLog.LogWarning($"[Voice] LiveKitV2 state: {error}");
            pollErrorMessage = message;
            SetStatus(message);
            if (page == Page.Lobby) RenderLobby();
        }

        private bool CurrentStatusIsPollError() => status is RTLTMPro.RTLTextMeshPro rtl
            ? rtl.OriginalText == pollErrorMessage : status.text == pollErrorMessage;

        private static string ErrorText(string error) => error switch
        {
            "offline" => "ارتباط با سرور قطع است",
            "timeout" => "پاسخی از سرور ویس چت نرسید",
            "rpc_rejected" => "تترا درخواست ویس چت جدید را نپذیرفت",
            "empty_reply" => "پاسخ سرویس ویس چت خالی است",
            "invalid_reply" => "پاسخ سرویس ویس چت معتبر نیست",
            "disabled" => "ویس چت جدید در سرور غیرفعال است",
            "not_configured" => "تنظیمات ویس چت سرور کامل نیست",
            "livekit_auth_failed" => "کلیدهای LiveKit در سرور پذیرفته نشدند",
            "livekit_api_key_unknown" => "شناسهٔ کلید در سرور LiveKit شناخته نشد",
            "livekit_header_rejected" => "هدر احراز هویت LiveKit پذیرفته نشد",
            "livekit_token_time_invalid" => "زمان اعتبار توکن LiveKit درست نیست",
            "livekit_signature_invalid" => "امضای توکن LiveKit معتبر نیست",
            "livekit_permissions_denied" => "دسترسی مدیریتی LiveKit پذیرفته نشد",
            "livekit_http_401" => "LiveKit احراز هویت را رد کرد (۴۰۱)",
            "livekit_http_403" => "LiveKit دسترسی را رد کرد (۴۰۳)",
            "livekit_unreachable" => "تترا به سرور صدای LiveKit دسترسی ندارد",
            "unavailable" => "سرویس ویس چت جدید در دسترس نیست",
            "unsupported_client" => "نسخهٔ بازی برای ویس چت پشتیبانی نمی‌شود",
            "full" => "ظرفیت اتاق تکمیل است",
            "blocked" => "دسترسی شما به این اتاق مسدود است",
            "requests_closed" => "درخواست ورود بسته است",
            "room_missing" => "این اتاق بسته شده است",
            "not_member" => "دیگر در این اتاق نیستید",
            "forbidden" => "اجازه انجام این کار را ندارید",
            "request_missing" => "این درخواست دیگر در انتظار نیست",
            "member_missing" => "این عضو دیگر در اتاق نیست",
            "premium_required" => "ساخت اتاق به اشتراک نیاز دارد",
            "already_in_room" => "ابتدا از اتاق فعلی خارج شوید",
            _ => "عملیات انجام نشد"
        };
    }
}
