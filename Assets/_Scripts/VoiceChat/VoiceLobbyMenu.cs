using UnityEngine;
using UnityEngine.UI;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine.Android;

namespace Tetra.Voice.UI
{
    public class VoiceLobbyMenu : MonoBehaviour
    {
        [Header("Main References")]
        [SerializeField] private GameObject voicePanel;
        [SerializeField] private Button btnOpen;
        [SerializeField] private SocialFooterUI socialFooter;
        [SerializeField] private GameObject activeVoiceChatCountBadge;
        [SerializeField] private TMP_Text activeVoiceChatCountText;

        [Header("Panel UI References")]
        [SerializeField] private Transform contentContainer;
        [SerializeField] private VoiceRoomItem roomItemPrefab;
        [SerializeField] private Button btnCreateVoiceChat;
        [SerializeField] private Button btnClose;
        [SerializeField] private bool clanScoped;
        [SerializeField] private bool enableManagedRooms;
        [SerializeField] private VoiceRoomPanel managedRoomPrefab;
#if UNITY_EDITOR
        [SerializeField] private bool previewManagedRoomsInEditor = true;
#endif

        [Header("Active Room Panel (UX)")]
        [SerializeField] private GameObject activeRoomPanel;
        [SerializeField] private TextMeshProUGUI txtActivePlayerCount;
        [SerializeField] private Button btnActiveLeave;
        [SerializeField] private Button btnToggleMic;
        [SerializeField] private Image imgMicIcon;
        [SerializeField] private Sprite micOnSprite;
        [SerializeField] private Sprite micOffSprite;

        [Header("Connection Loading")]
        [SerializeField] private GameObject connectingPanel;
        [SerializeField] private TextMeshProUGUI txtConnectingStatus;

        // ==========================================
        // پنل خرید اشتراک طلایی (جدید)
        // ==========================================
        [Header("Premium Settings")]
        [SerializeField] private GameObject premiumPurchasePanel;

        [Header("Debugger")]
        [SerializeField] private TextMeshProUGUI txtDebugLog;

        [Header("Animations")]
        [SerializeField] private AutoPanelAnimator panelAnimator;

        [Header("Admin Tools")]
        [SerializeField] private Button btnNukeRooms;

        private Coroutine _refreshCoroutine;
        private Coroutine _activeRoomRefreshCoroutine;
        private VoiceRoomPanel managedRoomPanel;
        private bool usingManagedRooms;
        private bool UseManagedRooms => !clanScoped && enableManagedRooms && VoiceRoomsProtocol.IsSupportedVersion;
        private bool UseManagedRoomPreview
        {
            get
            {
#if UNITY_EDITOR
                return !clanScoped && enableManagedRooms && previewManagedRoomsInEditor;
#else
                return false;
#endif
            }
        }
        private string clanId;
        private string clanConnectionRoom;
        private int menuSession;
        internal bool IsOpen => voicePanel != null && voicePanel.activeSelf;

        internal void SetClanContext(string id)
        {
            if (clanId == id) return;
            if (IsOpen) CloseMenu();
            clanId = id;
            menuSession++;
            SetActiveVoiceRoomCount(0);
            if (btnOpen != null) btnOpen.gameObject.SetActive(!string.IsNullOrEmpty(clanId));
            if (!string.IsNullOrEmpty(clanId) && isActiveAndEnabled) RefreshVoiceRoomCount();
        }

        internal void SetClanPremiumPanel(GameObject panel) => premiumPurchasePanel = panel;
        internal void BringToFront() => voicePanel.transform.SetAsLastSibling();

        private bool IsCurrentMenu(int session) => IsOpen && session == menuSession;

        private bool OwnsRoom(string roomId) => clanScoped ? clanConnectionRoom != null && clanConnectionRoom == roomId :
            !VoiceChatManager.IsClanRoomId(roomId) && !(roomId?.StartsWith("friendly_") ?? false);

        private const string ENTITY_GROUP = "GameSetup";
        private const string ENTITY_NAME = "LiveKit";

        private List<VoiceRoomItem> _spawnedItems = new List<VoiceRoomItem>();

        private void ShowConnectingPanel(string message = "در حال اتصال...")
        {
            if (connectingPanel != null)
                connectingPanel.SetActive(true);

            if (txtConnectingStatus != null)
                txtConnectingStatus.text = message;
        }

        private void HideConnectingPanel()
        {
            if (connectingPanel != null)
                connectingPanel.SetActive(false);
        }

        private void Awake()
        {
            if (btnOpen != null) btnOpen.onClick.AddListener(OpenFromMainMenu);
            if (btnClose != null) btnClose.onClick.AddListener(CloseMenu);
            if (btnCreateVoiceChat != null) btnCreateVoiceChat.onClick.AddListener(OnCreateRoomClicked);
            if (btnNukeRooms != null) btnNukeRooms.onClick.AddListener(OnNukeRoomsClicked);

            if (btnActiveLeave != null) btnActiveLeave.onClick.AddListener(OnActiveLeaveClicked);
            if (btnToggleMic != null) btnToggleMic.onClick.AddListener(OnToggleMicClicked);

            if (txtDebugLog != null) txtDebugLog.text = "Voice Lobby Ready...\n";

            if (activeRoomPanel != null) activeRoomPanel.SetActive(false);

            if (connectingPanel != null)
                connectingPanel.SetActive(false);
        }

        private void Start()
        {
            SetActiveVoiceRoomCount(0);
            InvokeRepeating(nameof(RefreshVoiceRoomCount), 1f, 5f);
            if (!clanScoped && VoiceChatManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(VoiceChatManager.Instance.LastRoomName) &&
                    VoiceChatManager.Instance.LastRoomName.StartsWith("voice_match_"))
                {
                    GameLog.Log("Cleaning up leftover match voice chat in menu...");
                    VoiceChatManager.Instance.ForceHardReset();
                }
            }
        }

        private void Update()
        {
            // Android reports its back button as Escape. The clan lobby has its own close button.
            if (clanScoped || !UnityEngine.Input.GetKeyDown(KeyCode.Escape)) return;
            if (voicePanel == null || !voicePanel.activeInHierarchy) return;

            if (ProfilePanelUI.Instance != null && ProfilePanelUI.Instance.IsOpen)
                ProfilePanelUI.Instance.Close();
            else if (premiumPurchasePanel != null && premiumPurchasePanel.activeInHierarchy)
                AutoPanelAnimator.ClosePopup(premiumPurchasePanel);
            else if (!usingManagedRooms || managedRoomPanel == null || !managedRoomPanel.HandleBack())
                ExitVoice();
        }

        private void ExitVoice()
        {
            if (socialFooter != null) socialFooter.CloseVoice();
            else CloseMenu();
        }

        private void OnDestroy()
        {
            CancelInvoke(nameof(RefreshVoiceRoomCount));
            if (btnOpen != null) btnOpen.onClick.RemoveListener(OpenFromMainMenu);
            if (btnClose != null) btnClose.onClick.RemoveListener(CloseMenu);
            if (btnCreateVoiceChat != null) btnCreateVoiceChat.onClick.RemoveListener(OnCreateRoomClicked);
            if (btnNukeRooms != null) btnNukeRooms.onClick.RemoveListener(OnNukeRoomsClicked);

            if (btnActiveLeave != null) btnActiveLeave.onClick.RemoveListener(OnActiveLeaveClicked);
            if (btnToggleMic != null) btnToggleMic.onClick.RemoveListener(OnToggleMicClicked);

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnSystemLog -= PrintLogToUI;
            VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;
        }

        private void OnActiveLeaveClicked()
        {
            var manager = VoiceChatManager.Instance;
            if (manager != null && OwnsRoom(manager.CurrentRoomName)) manager.Disconnect();
        }

        private void OnToggleMicClicked()
        {
            var manager = VoiceChatManager.Instance;
            if (manager != null && OwnsRoom(manager.CurrentRoomName)) manager.ToggleMicrophone(!manager.IsMuted);
        }

        private void UpdateMicUI(bool isMuted)
        {
            if (imgMicIcon != null)
            {
                imgMicIcon.sprite = isMuted ? micOffSprite : micOnSprite;
            }
        }

        private void OnNukeRoomsClicked()
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null)
            {
                PrintLogToUI("Entity LiveKit not found for Nuke!");
                return;
            }

            btnNukeRooms.interactable = false;
            PrintLogToUI("Sending Nuke request to server...");

            entity.RPC("NukeAllRooms", (RPCCallBack cb) =>
            {
                btnNukeRooms.interactable = true;
                if (cb.Success)
                {
                    PrintLogToUI("Expired voice rooms cleaned up.");
                    FetchActiveVoiceRooms();
                }
                else
                {
                    PrintLogToUI($"Nuke Failed: {cb.Error}");
                }
            });
        }

        private void OpenFromMainMenu()
        {
            if (clanScoped && string.IsNullOrEmpty(clanId)) return;
            if (socialFooter != null) socialFooter.OpenVoice();
            else OpenMenu();
        }

        public void OpenMenu()
        {
            if (clanScoped && (string.IsNullOrEmpty(clanId) || IsOpen)) return;
            try
            {
                if (voicePanel != null) voicePanel.SetActive(true);
                menuSession++;
                if (clanScoped) BringToFront();
                if (btnCreateVoiceChat != null) btnCreateVoiceChat.interactable = true;
                bool preview = UseManagedRoomPreview;
                if (preview || UseManagedRooms)
                {
                    if (managedRoomPrefab == null || voicePanel == null)
                    {
                        Debug.LogError("[Voice] LiveKitV2 lobby prefab or parent is missing.");
                        return;
                    }

                    usingManagedRooms = true;
                    var backToChat = socialFooter != null ? socialFooter.BackToChatTransform : null;
                    foreach (Transform child in voicePanel.transform)
                    {
                        if (child != backToChat && (managedRoomPanel == null || child != managedRoomPanel.transform))
                            child.gameObject.SetActive(false);
                    }

                    if (managedRoomPanel == null)
                        managedRoomPanel = Instantiate(managedRoomPrefab, voicePanel.transform);
                    managedRoomPanel.transform.SetAsLastSibling();
                    if (backToChat != null && backToChat.parent == voicePanel.transform)
                        backToChat.SetAsLastSibling();
                    managedRoomPanel.Open(preview, ShowPremiumPanel, ExitVoice, backToChat);
                    return;
                }

                if (VoiceChatManager.Instance == null)
                {
                    PrintLogToUI("CRITICAL ERROR: VoiceChatManager.Instance is NULL!");
                    Debug.LogError("VoiceChatManager is completely destroyed!");
                    return;
                }

                VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
                VoiceChatManager.OnStateChanged += HandleVoiceStateChanged;

                VoiceChatManager.OnSystemLog -= PrintLogToUI;
                VoiceChatManager.OnSystemLog += PrintLogToUI;

                VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;
                VoiceChatManager.OnMicrophoneMuted += UpdateMicUI;

                UpdateMicUI(VoiceChatManager.Instance.IsMuted);

                FetchActiveVoiceRooms();

                if (_refreshCoroutine != null) StopCoroutine(_refreshCoroutine);
                _refreshCoroutine = StartCoroutine(AutoRefreshRoomsRoutine());

                HandleVoiceStateChanged(VoiceChatManager.Instance.CurrentState);
            }
            catch (System.Exception ex)
            {
                PrintLogToUI($"UI ERROR: {ex.Message}");
                Debug.LogError($"OpenMenu Crash: {ex.StackTrace}");
            }
        }

        public void CloseMenu()
        {
            if (usingManagedRooms)
            {
                usingManagedRooms = false;
                if (managedRoomPanel != null) managedRoomPanel.Close();
                if (voicePanel != null) voicePanel.SetActive(false);
                return;
            }

            if (_refreshCoroutine != null)
            {
                StopCoroutine(_refreshCoroutine);
                _refreshCoroutine = null;
            }

            var manager = VoiceChatManager.Instance;
            menuSession++;
            if (manager != null && OwnsRoom(manager.CurrentRoomName))
                manager.Disconnect();

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnSystemLog -= PrintLogToUI;
            VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;

            if (clanScoped)
            {
                clanConnectionRoom = null;
                if (_activeRoomRefreshCoroutine != null)
                {
                    StopCoroutine(_activeRoomRefreshCoroutine);
                    _activeRoomRefreshCoroutine = null;
                }
                HideConnectingPanel();
                if (activeRoomPanel != null) activeRoomPanel.SetActive(false);
            }

            ClearList();

            if (panelAnimator != null)
                panelAnimator.ClosePanel();
            else if (voicePanel != null)
                voicePanel.SetActive(false);
        }

        private System.Collections.IEnumerator AutoRefreshRoomsRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(3f);

                FetchActiveVoiceRooms();
            }
        }

        private void PrintLogToUI(string msg)
        {
            if (txtDebugLog != null)
            {
                string[] lines = txtDebugLog.text.Split('\n');
                if (lines.Length > 10)
                {
                    txtDebugLog.text = string.Join("\n", lines, lines.Length - 10, 10);
                }
                txtDebugLog.text += $"\n> {msg}";
            }
        }

        private void RequestMicrophonePermission(System.Action onSuccess)
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                PrintLogToUI("Requesting Mic Permission...");

                var callbacks = new PermissionCallbacks();
                AnalyticsManager.Track("permission_result", new { schema_v = 2, permission = "microphone", origin = "chat", stage = "request", state = "unknown" });
                bool recorded = false;
                void RecordPermission(string state)
                {
                    if (recorded) return;
                    recorded = true;
                    AnalyticsManager.Track("permission_result", new { schema_v = 2, permission = "microphone", origin = "chat", stage = "result", state });
                }

                callbacks.PermissionGranted += (permissionName) =>
                {
                    RecordPermission("granted");
                    PrintLogToUI("Mic Permission Granted!");
                    onSuccess?.Invoke();
                };

                callbacks.PermissionDenied += (permissionName) =>
                {
                    RecordPermission("denied");
                    PrintLogToUI("Mic Permission Denied!");
                };

                callbacks.PermissionDeniedAndDontAskAgain += (permissionName) =>
                {
                    RecordPermission("blocked");
                    PrintLogToUI("Mic Permission Permanently Denied! Please enable it from settings.");
                };

                Permission.RequestUserPermission(Permission.Microphone, callbacks);
            }
            else
            {
                onSuccess?.Invoke();
            }
#else
    onSuccess?.Invoke();
#endif
        }

        private void SetActiveVoiceRoomCount(int count)
        {
            if (activeVoiceChatCountText != null) activeVoiceChatCountText.text = count.ToString();
            if (activeVoiceChatCountBadge != null) activeVoiceChatCountBadge.SetActive(count > 0);
        }

        private void RefreshVoiceRoomCount()
        {
            if (UseManagedRoomPreview || !TetraServer.IsOnline) return;
            if (clanScoped ? string.IsNullOrEmpty(clanId) : FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab != 3) return;
            if (voicePanel != null && voicePanel.activeInHierarchy) return;
            if (UseManagedRooms)
            {
                VoiceRoomsProtocol.Send(new VoiceRoomCommand { Action = "state" }, reply =>
                {
                    if (this != null) SetActiveVoiceRoomCount(reply.Ok ? reply.Rooms?.Length ?? 0 : 0);
                });
                return;
            }
            int session = menuSession;
            RequestRoomList(cb =>
            {
                if (this == null || !cb.Success || (clanScoped && (session != menuSession || IsOpen))) return;
                try { SetActiveVoiceRoomCount(JArray.Parse(cb.Value).Count); }
                catch (System.Exception ex) { PrintLogToUI("Room count parse error: " + ex.Message); }
            });
        }

        private void FetchActiveVoiceRooms()
        {
            int session = menuSession;
            RequestRoomList(cb =>
            {
                if (this == null || !IsCurrentMenu(session)) return;
                if (cb.Success)
                {
                    PopulateList(cb.Value);
                }
                else
                {
                    PrintLogToUI($"Fetch Error: {cb.Error}");
                }
            });
        }

        private void RequestRoomList(System.Action<RPCCallBack> completed)
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null) return;
            if (clanScoped)
            {
                if (!string.IsNullOrEmpty(clanId))
                    entity.RPC("GetClanVoiceRooms", (RPCCallBack cb) => completed(cb), clanId);
            }
            else
                entity.RPC("GetActiveRooms", (RPCCallBack cb) => completed(cb));
        }

        private void PopulateList(string jsonResponse)
        {
            ClearList();
            try
            {
                JArray roomsArray = JArray.Parse(jsonResponse);
                SetActiveVoiceRoomCount(roomsArray.Count);
                bool isConnectedToAnyRoom = VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected;
                string currentRoomId = VoiceChatManager.Instance.CurrentRoomName;

                foreach (JObject roomData in roomsArray)
                {
                    string roomId = roomData["RoomId"].ToString();
                    string creatorName = roomData["CreatorName"].ToString();
                    int currentPlayers = (int)roomData["CurrentPlayers"];
                    int maxPlayers = (int)roomData["MaxPlayers"];
                    string avatarKey = roomData["CreatorAvatarKey"] != null ? roomData["CreatorAvatarKey"].ToString() : "";

                    VoiceRoomItem newItem = Instantiate(roomItemPrefab, contentContainer);
                    bool isConnectedToThisRoom = isConnectedToAnyRoom && (roomId == currentRoomId);

                    if (isConnectedToThisRoom && txtActivePlayerCount != null)
                    {
                        txtActivePlayerCount.text = currentPlayers.ToString();
                    }

                    newItem.Setup(roomId, creatorName, currentPlayers, maxPlayers, isConnectedToAnyRoom, isConnectedToThisRoom, avatarKey, OnJoinRoomClicked);
                    _spawnedItems.Add(newItem);
                }
            }
            catch (System.Exception ex)
            {
                PrintLogToUI($"List Parse Error: {ex.Message}");
            }
        }

        private void ClearList()
        {
            foreach (var item in _spawnedItems)
            {
                if (item != null) Destroy(item.gameObject);
            }
            _spawnedItems.Clear();
        }

        private void OnJoinRoomClicked(string roomId)
        {
            int session = menuSession;
            RequestMicrophonePermission(() =>
            {
                if (this != null && IsCurrentMenu(session))
                    ConnectToRoom(roomId, "در حال اتصال به گفتگو...");
            });
        }

        private void ConnectToRoom(string roomId, string message)
        {
            var manager = VoiceChatManager.Instance;
            if (manager == null || !manager.CanConnectToRoom) return;
            if (clanScoped)
            {
                if (!VoiceChatManager.IsClanRoomId(roomId)) return;
                clanConnectionRoom = roomId;
            }
            ShowConnectingPanel(message);
            manager.ConnectToRoom(roomId);
            if (manager.CurrentRoomName != roomId)
            {
                clanConnectionRoom = null;
                HideConnectingPanel();
            }
        }

        private bool HasCreationAccess()
        {
            bool isFreeEventActive = false;
            try
            {
                isFreeEventActive = TetraServer.ClientFlexData["Events"]["FreeVoiceChat"].asIntDef(0) == 1;
            }
            catch (System.Exception e)
            {
                PrintLogToUI("Event data check skipped: " + e.Message);
            }

            return (GoldenPathManager.Instance != null && GoldenPathManager.Instance.IsPremium) || isFreeEventActive;
        }

        private void OnCreateRoomClicked()
        {
            if (usingManagedRooms || UseManagedRooms)
            {
                if (managedRoomPanel != null) managedRoomPanel.ShowCreation();
                return;
            }

            if (!HasCreationAccess())
            {
                PrintLogToUI("Premium Required to Create Voice Chat!");
                ShowPremiumPanel();
                return; 
            }

            int session = menuSession;
            RequestMicrophonePermission(() =>
            {
                if (this == null || !IsCurrentMenu(session)) return;
                if (VoiceChatManager.Instance?.CanConnectToRoom != true) return;
                Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                if (entity == null) return;

                btnCreateVoiceChat.interactable = false;
                PrintLogToUI("Creating Room on Tetra Server...");

                void OnCreated(RPCCallBack cb)
                {
                    if (this == null || !IsCurrentMenu(session)) return;
                    btnCreateVoiceChat.interactable = true;

                    if (cb.Success)
                    {
                        PrintLogToUI("Voice room created. Connecting...");
                        ConnectToRoom(cb.Value, "در حال ایجاد و اتصال به گفتگو...");
                    }
                    else
                    {
                        PrintLogToUI($"Create Room Failed: {cb.Error}");
                        if (cb.Error != null && (cb.Error.Contains("دارید") || cb.Error.Contains("محدودیت")))
                        {
                            PrintLogToUI("Server rejected the request: " + cb.Error);
                        }
                    }
                }

                if (clanScoped)
                    entity.RPC("CreateClanVoiceRoom", (RPCCallBack cb) => OnCreated(cb), clanId);
                else
                    entity.RPC("CreateVoiceRoom", (RPCCallBack cb) => OnCreated(cb));
            });
        }

        private void HandleVoiceStateChanged(VoiceConnectionState state)
        {
            if (!OwnsRoom(VoiceChatManager.Instance?.CurrentRoomName) &&
                state != VoiceConnectionState.Error && state != VoiceConnectionState.Disconnected)
                state = VoiceConnectionState.Disconnected;

            switch (state)
            {
                case VoiceConnectionState.ConnectingToTetra:
                case VoiceConnectionState.ConnectingToLiveKit:
                    ShowConnectingPanel("در حال اتصال...");
                    break;

                case VoiceConnectionState.Connected:
                    HideConnectingPanel();

                    if (activeRoomPanel != null)
                        activeRoomPanel.SetActive(true);

                    UpdateMicUI(VoiceChatManager.Instance.IsMuted);

                    if (_activeRoomRefreshCoroutine != null)
                        StopCoroutine(_activeRoomRefreshCoroutine);

                    _activeRoomRefreshCoroutine =
                        StartCoroutine(RefreshActiveRoomPlayerCount());
                    break;

                case VoiceConnectionState.Disconnected:
                case VoiceConnectionState.Error:

                    HideConnectingPanel();

                    if (activeRoomPanel != null)
                        activeRoomPanel.SetActive(false);

                    if (_activeRoomRefreshCoroutine != null)
                    {
                        StopCoroutine(_activeRoomRefreshCoroutine);
                        _activeRoomRefreshCoroutine = null;
                    }
                    break;
            }

            if (voicePanel != null && voicePanel.activeInHierarchy)
            {
                FetchActiveVoiceRooms();
            }
        }

        private System.Collections.IEnumerator RefreshActiveRoomPlayerCount()
        {
            while (true)
            {
                yield return new WaitForSeconds(2f); 

                if (VoiceChatManager.Instance.CurrentState != VoiceConnectionState.Connected || string.IsNullOrEmpty(VoiceChatManager.Instance.CurrentRoomName))
                    yield break;

                Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                if (entity == null) continue;

                string roomId = VoiceChatManager.Instance.CurrentRoomName;
                int session = menuSession;
                entity.RPC("GetRoomPlayerCount", (RPCCallBack cb) =>
                {
                    if (this == null || !IsCurrentMenu(session) || VoiceChatManager.Instance?.CurrentRoomName != roomId) return;
                    if ((!cb.Success && clanScoped) || (cb.Success && cb.Value == "0"))
                    {
                        VoiceChatManager.Instance.Disconnect();
                        return;
                    }
                    if (cb.Success && txtActivePlayerCount != null)
                    {
                        int count = 0;
                        if (int.TryParse(cb.Value, out count))
                        {
                            txtActivePlayerCount.text = $"{count}";
                        }
                    }
                }, roomId);
            }
        }

        private void ShowPremiumPanel()
        {
            if (premiumPurchasePanel != null)
            {
                AutoPanelAnimator.OpenPopup(premiumPurchasePanel);
            }
            else
            {
                PrintLogToUI("Premium Panel is not assigned in the inspector!");
            }
        }
    }
}
