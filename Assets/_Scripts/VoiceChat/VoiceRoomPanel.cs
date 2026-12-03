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
        [SerializeField] private TMP_Text roomTitle, status, listTitle, modalTitle, selectedName, requestsEmpty;
        [SerializeField] private Image selectedAvatar, modalAvatar;
        [SerializeField] private AvatarDatabase avatars;

        [Header("Lobby and creation")]
        [SerializeField] private Button create, publicRoom, privateRoom, freeSpeech, approvedSpeech;
        [SerializeField] private Button confirmCreate, cancelCreate, previousRooms, nextRooms, previewEntry;
        [SerializeField] private Slot[] roomSlots;

        [Header("Room")]
        [SerializeField] private GameObject moderation, controls;
        [SerializeField] private RectTransform recentMembers, memberRecentPosition;
        [SerializeField] private CanvasGroup controlsState;
        [SerializeField] private Button requestsEnabled, blacklist, previousRequests, nextRequests, allMembers;
        [SerializeField] private Slot[] requestSlots, recentSlots;
        [SerializeField] private Button selectedProfile, memberMic, promote, kick, requestSpeak, previewSpeech, mic, leave;
        [SerializeField] private Slider volume;

        [Header("Lists and confirmation")]
        [SerializeField] private Slot[] listSlots;
        [SerializeField] private Button back, previousList, nextList;
        [SerializeField] private Button modalPrimary, modalSecondary, modalCancel;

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
        private bool privateOption, permissionOption = true, previewMic;
        private int roomPageIndex, requestPageIndex, listPageIndex, actionSequence, pollSequence;
        private string selectedId, managedRoomId, managedLeaseId;
        private Vector2 managerRecentMin, managerRecentMax;
        private float actionTime, nextPoll, pollExpiry, nextAudioSample, connectExpiry;
        private bool pollInFlight;
        private string confirmationAction, confirmationTarget, pollErrorMessage;
        private bool profileOpen;

        private VoiceRoomPerson Self => room?.Members.FirstOrDefault(person => person.Id == room.SelfId);
        private VoiceRoomPerson Selected => room?.Members.FirstOrDefault(person => person.Id == selectedId);
        private bool IsOwner => Self?.Role == "owner";
        private bool CanManage => IsOwner || Self?.Role == "admin";
        private bool CanManageSelected => CanManage && Selected != null && Selected.Id != room.SelfId &&
            Selected.Role != "owner" && (IsOwner || Selected.Role == "member");
        private bool AudioConnected => preview != null || (!string.IsNullOrEmpty(managedRoomId) &&
            VoiceChatManager.Instance?.CurrentRoomName == managedRoomId &&
            VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected);
        private bool Muted => preview != null ? !previewMic : VoiceChatManager.Instance?.IsMuted != false;

        public void Open(bool usePreview, Action showPremiumRequired)
        {
            if (opened) return;
            if (!layoutInitialized)
            {
                managerRecentMin = recentMembers.anchorMin;
                managerRecentMax = recentMembers.anchorMax;
                layoutInitialized = true;
            }
            opened = true;
            this.showPremiumRequired = showPremiumRequired;
            preview = usePreview ? new VoiceRoomsPreview() : null;
            page = Page.Lobby;
            pollErrorMessage = null;
            status.text = string.Empty;
            volume.SetValueWithoutNotify(PlayerPrefs.GetFloat("SocialVoiceVolume", 1));
            volume.onValueChanged.AddListener(ChangeVolume);
            VoiceChatManager.OnStateChanged += OnVoiceConnection;
            VoiceChatManager.OnMicrophoneMuted += OnMicChanged;
            gameObject.SetActive(true);
            Render();
            Poll();
        }

        public void ShowCreation()
        {
            if (!opened || busy || room != null) return;
            privateOption = false;
            permissionOption = true;
            Show(Page.Create);
        }

        public void Close()
        {
            if (!opened) return;
            opened = false;
            actionSequence++;
            pollSequence++;
            busy = pollInFlight = micPermissionPending = false;
            volume.onValueChanged.RemoveListener(ChangeVolume);
            VoiceChatManager.OnStateChanged -= OnVoiceConnection;
            VoiceChatManager.OnMicrophoneMuted -= OnMicChanged;
            ReleaseRoom();
            room = null;
            rooms = Array.Empty<VoiceRoomSummary>();
            ClearRoomUi();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (opened) Close();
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
                    if (action == "create" && reply.Error == "premium_required") showPremiumRequired?.Invoke();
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
            if (reply.Rooms != null) rooms = reply.Rooms;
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
            if (modal.activeSelf && !ModalTargetExists()) CloseModal();
            if (Self?.CanSpeak != true && (!Muted || micPublishPending))
            {
                micPublishPending = false;
                if (preview != null) previewMic = false;
                else if (AudioConnected) VoiceChatManager.Instance.ToggleMicrophone(true);
            }
        }

        private void ClearRoomUi()
        {
            selectedId = null;
            previewMic = micPermissionPending = micPublishPending = false;
            requestPageIndex = listPageIndex = 0;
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
            listPageIndex = 0;
            Render();
        }

        private void Render()
        {
            if (!opened) return;
            lobby.SetActive(page == Page.Lobby);
            creation.SetActive(page == Page.Create);
            roomPage.SetActive(page == Page.Room);
            fullList.SetActive(page == Page.Members || page == Page.Blocked);
            if (page == Page.Lobby) RenderLobby();
            if (page == Page.Create) RenderCreation();
            if (page == Page.Room && room != null) RenderRoom();
            if (fullList.activeSelf && room != null) RenderFullList();
            if (modal.activeSelf) RenderModal();
        }

        private void RenderLobby()
        {
            var visible = Slice(rooms, roomSlots.Length, ref roomPageIndex);
            for (int i = 0; i < roomSlots.Length; i++)
            {
                var slot = roomSlots[i];
                var item = i < visible.Length ? visible[i] : null;
                slot.root.SetActive(item != null);
                if (item == null) continue;
                slot.title.text = item.Name;
                slot.detail.text = (item.IsPrivate ? "خصوصی" : "عمومی") + $"   {item.Count}/{VoiceRoomsProtocol.Capacity}";
                bool full = item.Count >= VoiceRoomsProtocol.Capacity;
                bool canRequest = item.IsPrivate && item.Entry == "open" && item.RequestsEnabled;
                bool canEnter = item.Entry != "blocked" && item.Entry != "pending" &&
                    (canRequest || ((!item.IsPrivate || item.Entry == "approved") && !full));
                string label = item.Entry switch {
                    "blocked" => "مسدود",
                    "pending" => "در انتظار",
                    _ when canRequest => "درخواست ورود",
                    _ when item.IsPrivate && item.Entry != "approved" => "درخواست بسته",
                    _ when full => "تکمیل ظرفیت",
                    _ => "ورود"
                };
                Bind(slot.primary, label, () => Perform("enter", item.RoomId), canEnter);
            }
            var pending = preview == null ? null : rooms.FirstOrDefault(item => item.Entry == "pending");
            previewEntry.gameObject.SetActive(pending != null);
            Bind(previewEntry, null, () => Perform("previewApproveEntry", pending?.RoomId), pending != null);
            Bind(create, null, ShowCreation);
            PageButtons(previousRooms, nextRooms, rooms.Length, roomSlots.Length, roomPageIndex,
                delta => roomPageIndex += delta);
        }

        private void RenderCreation()
        {
            Choice(publicRoom, "عمومی", !privateOption, () => privateOption = false);
            Choice(privateRoom, "خصوصی", privateOption, () => privateOption = true);
            Choice(freeSpeech, "آزاد", !permissionOption, () => permissionOption = false);
            Choice(approvedSpeech, "با اجازه مدیر", permissionOption, () => permissionOption = true);
            Bind(confirmCreate, null, () => Perform("create"));
            Bind(cancelCreate, null, () => Show(Page.Lobby));
        }

        private void Choice(Button button, string label, bool selected, Action choose) =>
            Bind(button, selected ? label + " (انتخاب‌شده)" : label, () => { choose(); Render(); });

        private void RenderRoom()
        {
            roomTitle.text = $"{room.Name}  |  {(room.IsPrivate ? "خصوصی" : "عمومی")}";
            moderation.SetActive(CanManage);
            controls.SetActive(CanManage);
            recentMembers.anchorMin = CanManage ? managerRecentMin : memberRecentPosition.anchorMin;
            recentMembers.anchorMax = CanManage ? managerRecentMax : memberRecentPosition.anchorMax;
            if (CanManage)
            {
                requestsEnabled.gameObject.SetActive(room.IsPrivate);
                Bind(requestsEnabled, room.RequestsEnabled ? "درخواست ورود روشن" : "درخواست ورود خاموش",
                    () => Perform("setRequests", enabled: !room.RequestsEnabled));
                Bind(blacklist, null, () => Show(Page.Blocked));
                RenderRequests();
                controlsState.alpha = CanManageSelected ? 1f : .45f;
                controlsState.interactable = CanManageSelected;
                controlsState.blocksRaycasts = CanManageSelected;
                var target = Selected;
                selectedName.text = target?.Name ?? "یک عضو را انتخاب کنید";
                SetAvatar(selectedAvatar, target);
                Bind(selectedProfile, null, () => ShowProfile(target), CanManageSelected);
                Bind(memberMic, target?.SpeakRequested == true ? "تأیید صحبت" :
                    target?.CanSpeak == true ? "اجازه روشن" : "اجازه خاموش",
                    () => Perform("setSpeak", target: target.Id, enabled: !target.CanSpeak), CanManageSelected);
                Bind(promote, null, () => Perform("promote", target: target.Id), CanManageSelected && IsOwner && target?.Role == "member");
                Bind(kick, null, () => Confirm("kick", target), CanManageSelected);
            }
            var recentSpeakers = room.Members.Where(person => LastSpoke(person) > 0)
                .OrderByDescending(LastSpoke).ThenByDescending(person => person.JoinedAt).ToArray();
            var recent = (recentSpeakers.Length == 0 ? room.Members.OrderByDescending(person => person.JoinedAt) :
                recentSpeakers.AsEnumerable()).Take(recentSlots.Length).ToArray();
            for (int i = 0; i < recentSlots.Length; i++)
            {
                var person = i < recent.Length ? recent[i] : null;
                var slot = recentSlots[i];
                RenderPerson(slot, person);
                if (person != null) Bind(slot.primary, null, () => SelectPerson(person));
            }
            Bind(allMembers, $"همه اعضا  {room.Members.Length}/{VoiceRoomsProtocol.Capacity}", () => Show(Page.Members));
            bool maySpeak = Self?.CanSpeak == true;
            bool pending = Self?.SpeakRequested == true;
            requestSpeak.gameObject.SetActive(!CanManage && room.RequireSpeakPermission);
            Bind(requestSpeak, maySpeak ? "اجازه صحبت دارید" : pending ? "در انتظار تأیید" : "درخواست صحبت",
                () => Perform("requestSpeak"), !maySpeak && !pending && AudioConnected && Self != null);
            previewSpeech.gameObject.SetActive(preview != null && pending);
            Bind(previewSpeech, null, () => Perform("previewApproveSpeech"), pending);
            Bind(mic, !AudioConnected ? "اتصال صوتی…" : micPublishPending ? "در حال روشن شدن…" :
                Muted ? "میکروفون خاموش" : "میکروفون روشن",
                () => SetMic(Muted), AudioConnected && maySpeak && !micPermissionPending && !micPublishPending);
            Bind(leave, null, LeaveRoom);
        }

        private void RenderRequests()
        {
            requestsEmpty.gameObject.SetActive(room.Requests.Length == 0);
            var visible = Slice(room.Requests, requestSlots.Length, ref requestPageIndex);
            for (int i = 0; i < requestSlots.Length; i++)
            {
                var slot = requestSlots[i];
                var person = i < visible.Length ? visible[i] : null;
                RenderPerson(slot, person, false);
                if (person == null) continue;
                Bind(slot.primary, null, () => Perform("approve", target: person.Id));
                Bind(slot.secondary, null, () => Confirm("reject", person));
            }
            PageButtons(previousRequests, nextRequests, room.Requests.Length, requestSlots.Length, requestPageIndex,
                delta => requestPageIndex += delta);
        }

        private void RenderFullList()
        {
            bool blocked = page == Page.Blocked;
            var people = blocked ? room.Blocked : room.Members;
            listTitle.text = blocked ? "لیست سیاه" : $"همه اعضا    {people.Length}/{VoiceRoomsProtocol.Capacity}";
            var visible = Slice(people, listSlots.Length, ref listPageIndex);
            for (int i = 0; i < listSlots.Length; i++)
            {
                var item = i < visible.Length ? visible[i] : null;
                RenderPerson(listSlots[i], item, !blocked);
                if (item == null) continue;
                if (blocked) Bind(listSlots[i].primary, "رفع مسدودی", () => Perform("unblock", target: item.Id));
                else Bind(listSlots[i].primary, CanManage && item.Id != room.SelfId ? "انتخاب" : "پروفایل", () => SelectPerson(item));
            }
            Bind(back, null, () => Show(Page.Room));
            PageButtons(previousList, nextList, people.Length, listSlots.Length, listPageIndex,
                delta => listPageIndex += delta);
        }

        private void SelectPerson(VoiceRoomPerson person)
        {
            if (CanManage && person.Id != room.SelfId)
            {
                selectedId = person.Id;
                Show(Page.Room);
            }
            else ShowProfile(person);
        }

        private void ShowProfile(VoiceRoomPerson person)
        {
            profileOpen = true;
            confirmationTarget = person.Id;
            modal.SetActive(true);
            RenderModal();
        }

        private void Confirm(string action, VoiceRoomPerson person)
        {
            confirmationAction = action;
            confirmationTarget = person.Id;
            modal.SetActive(true);
            RenderModal();
        }

        private VoiceRoomPerson ModalPerson() => (confirmationAction == "reject" ? room?.Requests : room?.Members)
            ?.FirstOrDefault(person => person.Id == confirmationTarget);

        private bool ModalTargetExists()
        {
            var person = ModalPerson();
            return person != null && (profileOpen || (CanManage && (confirmationAction == "reject" ||
                (person.Id != room.SelfId && person.Role != "owner" && (IsOwner || person.Role == "member")))));
        }

        private void RenderModal()
        {
            var person = ModalPerson();
            if (person == null) { CloseModal(); return; }
            bool eject = confirmationAction == "kick";
            modalTitle.text = profileOpen ? person.Name : (eject ? "اخراج " : "رد درخواست ") + person.Name;
            SetAvatar(modalAvatar, person);
            modalPrimary.gameObject.SetActive(!profileOpen || (preview == null && ProfilePanelUI.Instance != null));
            modalSecondary.gameObject.SetActive(!profileOpen);
            if (profileOpen)
            {
                Bind(modalPrimary, "نمایش پروفایل", () =>
                {
                    CloseModal();
                    if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.OpenProfileFromNetwork(person.Id);
                });
            }
            else
            {
                Bind(modalPrimary, eject ? "فقط اخراج" : "فقط رد درخواست", () => SubmitConfirmation(false));
                Bind(modalSecondary, eject ? "اخراج و مسدودسازی" : "رد و مسدودسازی", () => SubmitConfirmation(true));
            }
            Bind(modalCancel, profileOpen ? "بستن" : "لغو", CloseModal, allowWhileBusy: true);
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
            modal.SetActive(false);
            profileOpen = false;
            confirmationAction = confirmationTarget = null;
        }

        private void SetMic(bool enabled)
        {
            if (room == null || !AudioConnected || (enabled && Self?.CanSpeak != true)) return;
            if (preview != null) { previewMic = enabled; Render(); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (enabled && !Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (micPermissionPending) return;
                micPermissionPending = true;
                string roomId = managedRoomId;
                var events = new PermissionCallbacks();
                events.PermissionGranted += _ => FinishMicPermission(roomId, true);
                events.PermissionDenied += _ => FinishMicPermission(roomId, false);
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

        private void FinishMicPermission(string roomId, bool granted)
        {
            if (this == null || !opened || managedRoomId != roomId) return;
            micPermissionPending = false;
            if (granted) SetMic(true);
            else SetStatus("مجوز میکروفون داده نشد");
            Render();
        }

        private void ChangeVolume(float value)
        {
            PlayerPrefs.SetFloat("SocialVoiceVolume", value);
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            if (room == null || preview != null || !AudioConnected) return;
            foreach (var person in room.Members)
                if (person.Id != room.SelfId) VoiceParticipants.SetPlaybackVolume(person.Identity, volume.value);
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
            ApplyVolume();
            if (changed) Render();
        }

        private long LastSpoke(VoiceRoomPerson person) => localLastSpoke.TryGetValue(person.Id, out long time)
            ? Math.Max(time, person.LastSpokeAt) : person.LastSpokeAt;

        private void RenderPerson(Slot slot, VoiceRoomPerson person, bool showState = true)
        {
            slot.root.SetActive(person != null);
            if (person == null) return;
            slot.title.text = person.Name;
            if (slot.detail != null)
                slot.detail.text = !showState ? string.Empty : person.SpeakRequested && CanManage ? "درخواست صحبت" :
                    speaking.Contains(person.Id) ? "در حال صحبت" : person.Role == "owner" ? "مالک" :
                    person.Role == "admin" ? "مدیر" : person.MicOn ? "میکروفون روشن" : "میکروفون خاموش";
            SetAvatar(slot.avatar, person);
        }

        private void SetAvatar(Image image, VoiceRoomPerson person)
        {
            if (image == null) return;
            image.sprite = person == null || avatars == null ? null :
                avatars.GetSprite(person.Avatar ?? string.Empty) ?? avatars.GetSprite("Avatar01");
            image.color = image.sprite == null ? new Color(.28f, .34f, .42f) : Color.white;
        }

        private void PageButtons(Button previous, Button next, int count, int size, int index, Action<int> change)
        {
            previous.gameObject.SetActive(count > size);
            next.gameObject.SetActive(count > size);
            Bind(previous, null, () => { change(-1); Render(); }, index > 0);
            Bind(next, null, () => { change(1); Render(); }, (index + 1) * size < count);
        }

        private static T[] Slice<T>(T[] items, int size, ref int index)
        {
            index = Mathf.Clamp(index, 0, Mathf.Max(0, (items.Length - 1) / size));
            return items.Skip(index * size).Take(size).ToArray();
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
                if (text != null) text.text = label;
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
