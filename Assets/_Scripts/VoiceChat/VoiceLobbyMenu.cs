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
        private bool UseManagedRooms => enableManagedRooms && VoiceRoomsProtocol.IsSupportedVersion;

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
            if (VoiceChatManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(VoiceChatManager.Instance.LastRoomName) &&
                    VoiceChatManager.Instance.LastRoomName.StartsWith("voice_match_"))
                {
                    GameLog.Log("Cleaning up leftover match voice chat in menu...");
                    VoiceChatManager.Instance.ForceHardReset();
                }
            }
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
            VoiceChatManager.Instance.Disconnect();
        }

        private void OnToggleMicClicked()
        {
            bool isCurrentlyMuted = VoiceChatManager.Instance.IsMuted;
            VoiceChatManager.Instance.ToggleMicrophone(!isCurrentlyMuted);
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
                    PrintLogToUI("All ghost rooms successfully destroyed!");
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
            if (socialFooter != null) socialFooter.OpenVoice();
            else OpenMenu();
        }

        public void OpenMenu()
        {
            try
            {
                if (voicePanel != null) voicePanel.SetActive(true);
                bool preview = false;
#if UNITY_EDITOR
                preview = enableManagedRooms && previewManagedRoomsInEditor;
#endif
                if (preview || UseManagedRooms)
                {
                    usingManagedRooms = true;
                    if (voicePanel != null)
                        foreach (Transform child in voicePanel.transform)
                            if (managedRoomPanel == null || child != managedRoomPanel.transform)
                                child.gameObject.SetActive(false);
                    if (managedRoomPrefab == null || voicePanel == null)
                    {
                        Debug.LogError("[Voice] LiveKitV2 lobby prefab or parent is missing.");
                        return;
                    }
                    if (managedRoomPanel == null) managedRoomPanel = Instantiate(managedRoomPrefab, voicePanel.transform);
                    managedRoomPanel.transform.SetAsLastSibling();
                    managedRoomPanel.Open(preview, ShowPremiumPanel);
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

            if (VoiceChatManager.Instance != null && VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected)
            {
                VoiceChatManager.Instance.Disconnect();
            }

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnSystemLog -= PrintLogToUI;
            VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;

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

                if (VoiceChatManager.Instance.CurrentState != VoiceConnectionState.Connected)
                {
                    FetchActiveVoiceRooms();
                }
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

                callbacks.PermissionGranted += (permissionName) =>
                {
                    PrintLogToUI("Mic Permission Granted!");
                    onSuccess?.Invoke();
                };

                callbacks.PermissionDenied += (permissionName) =>
                {
                    PrintLogToUI("Mic Permission Denied!");
                };

                callbacks.PermissionDeniedAndDontAskAgain += (permissionName) =>
                {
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
            if (!TetraServer.IsOnline || FooterMenu.Instance == null || FooterMenu.Instance.CurrentTab != 3) return;
            if (voicePanel != null && voicePanel.activeInHierarchy) return;
            if (UseManagedRooms)
            {
                VoiceRoomsProtocol.Send(new VoiceRoomCommand { Action = "state" }, reply =>
                {
                    if (this != null) SetActiveVoiceRoomCount(reply.Ok ? reply.Rooms?.Length ?? 0 : 0);
                });
                return;
            }
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null) return;
            entity.RPC("GetActiveRooms", (RPCCallBack cb) =>
            {
                if (this == null || !cb.Success) return;
                try { SetActiveVoiceRoomCount(JArray.Parse(cb.Value).Count); }
                catch (System.Exception ex) { PrintLogToUI("Room count parse error: " + ex.Message); }
            });
        }

        private void FetchActiveVoiceRooms()
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null) return;

            entity.RPC("GetActiveRooms", (RPCCallBack cb) =>
            {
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
            RequestMicrophonePermission(() =>
            {
                ShowConnectingPanel("در حال اتصال به گفتگو...");
                VoiceChatManager.Instance.ConnectToRoom(roomId);
            });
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

            RequestMicrophonePermission(() =>
            {
                Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                if (entity == null) return;

                btnCreateVoiceChat.interactable = false;
                PrintLogToUI("Creating Room on Tetra Server...");

                entity.RPC("CreateVoiceRoom", (RPCCallBack cb) =>
                {
                    btnCreateVoiceChat.interactable = true;

                    if (cb.Success)
                    {
                        string newRoomId = cb.Value;
                        ShowConnectingPanel("در حال ایجاد و اتصال به گفتگو...");
                        PrintLogToUI("Voice room created. Connecting...");
                        VoiceChatManager.Instance.ConnectToRoom(newRoomId);
                    }
                    else
                    {
                        PrintLogToUI($"Create Room Failed: {cb.Error}");
                        if (cb.Error.Contains("دارید") || cb.Error.Contains("محدودیت"))
                        {
                            PrintLogToUI("Server rejected the request: " + cb.Error);
                        }
                    }
                });
            });
        }

        private void HandleVoiceStateChanged(VoiceConnectionState state)
        {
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

                entity.RPC("GetRoomPlayerCount", (RPCCallBack cb) =>
                {
                    if (cb.Success && txtActivePlayerCount != null)
                    {
                        int count = 0;
                        if (int.TryParse(cb.Value, out count))
                        {
                            txtActivePlayerCount.text = $"{count}";
                        }
                    }
                }, VoiceChatManager.Instance.CurrentRoomName);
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
