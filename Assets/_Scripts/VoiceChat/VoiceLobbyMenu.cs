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

        [Header("Panel UI References")]
        [SerializeField] private Transform contentContainer;
        [SerializeField] private VoiceRoomItem roomItemPrefab;
        [SerializeField] private Button btnCreateVoiceChat;
        [SerializeField] private Button btnClose;

        [Header("Active Room Panel (UX)")]
        [SerializeField] private GameObject activeRoomPanel;
        [SerializeField] private TextMeshProUGUI txtActivePlayerCount;
        [SerializeField] private Button btnActiveLeave;
        [SerializeField] private Button btnToggleMic;
        [SerializeField] private Image imgMicIcon;
        [SerializeField] private Sprite micOnSprite;
        [SerializeField] private Sprite micOffSprite;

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

        private const string ENTITY_GROUP = "GameSetup";
        private const string ENTITY_NAME = "LiveKit";

        private List<VoiceRoomItem> _spawnedItems = new List<VoiceRoomItem>();

        private void Awake()
        {
            if (btnOpen != null) btnOpen.onClick.AddListener(OpenMenu);
            if (btnClose != null) btnClose.onClick.AddListener(CloseMenu);
            if (btnCreateVoiceChat != null) btnCreateVoiceChat.onClick.AddListener(OnCreateRoomClicked);
            if (btnNukeRooms != null) btnNukeRooms.onClick.AddListener(OnNukeRoomsClicked);

            if (btnActiveLeave != null) btnActiveLeave.onClick.AddListener(OnActiveLeaveClicked);
            if (btnToggleMic != null) btnToggleMic.onClick.AddListener(OnToggleMicClicked);

            if (txtDebugLog != null) txtDebugLog.text = "Voice Lobby Ready...\n";

            if (activeRoomPanel != null) activeRoomPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (btnOpen != null) btnOpen.onClick.RemoveListener(OpenMenu);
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

        private void OpenMenu()
        {
            if (voicePanel != null) voicePanel.SetActive(true);

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnStateChanged += HandleVoiceStateChanged;

            VoiceChatManager.OnSystemLog -= PrintLogToUI;
            VoiceChatManager.OnSystemLog += PrintLogToUI;

            VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;
            VoiceChatManager.OnMicrophoneMuted += UpdateMicUI;

            UpdateMicUI(VoiceChatManager.Instance.IsMuted);

            FetchActiveVoiceRooms();

            // شروع آپدیت دوره‌ای (مثلاً هر 5 ثانیه)
            if (_refreshCoroutine != null) StopCoroutine(_refreshCoroutine);
            _refreshCoroutine = StartCoroutine(AutoRefreshRoomsRoutine());
        }

        private void CloseMenu()
        {
            // توقف آپدیت دوره‌ای هنگام بسته شدن پنل
            if (_refreshCoroutine != null)
            {
                StopCoroutine(_refreshCoroutine);
                _refreshCoroutine = null;
            }

            if (VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected)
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

        // ==========================================
        // بررسی اشتراک در زمان پیوستن (Join)
        // ==========================================
        private void OnJoinRoomClicked(string roomId)
        {
            RequestMicrophonePermission(() =>
            {
                VoiceChatManager.Instance.ConnectToRoom(roomId);
            });
        }

        // ==========================================
        // بررسی اشتراک در زمان ایجاد (Create)
        // ==========================================
        private void OnCreateRoomClicked()
        {
            if (!GoldenPathManager.Instance.IsPremium)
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
                        PrintLogToUI($"Room {newRoomId} created. Connecting...");
                        VoiceChatManager.Instance.ConnectToRoom(newRoomId);
                    }
                    else
                    {
                        PrintLogToUI($"Create Room Failed: {cb.Error}");
                        if (cb.Error.Contains("دارید"))
                        {
                            PrintLogToUI("You already have an active room!");
                        }
                    }
                });
            });
        }

        private void HandleVoiceStateChanged(VoiceConnectionState state)
        {
            if (state == VoiceConnectionState.Connected)
            {
                if (activeRoomPanel != null) activeRoomPanel.SetActive(true);
                UpdateMicUI(VoiceChatManager.Instance.IsMuted);

                if (_activeRoomRefreshCoroutine != null) StopCoroutine(_activeRoomRefreshCoroutine);
                _activeRoomRefreshCoroutine = StartCoroutine(RefreshActiveRoomPlayerCount());
            }
            else if (state == VoiceConnectionState.Disconnected || state == VoiceConnectionState.Error)
            {
                if (activeRoomPanel != null) activeRoomPanel.SetActive(false);

                if (_activeRoomRefreshCoroutine != null)
                {
                    StopCoroutine(_activeRoomRefreshCoroutine);
                    _activeRoomRefreshCoroutine = null;
                }
            }

            if (voicePanel != null && voicePanel.activeInHierarchy)
            {
                FetchActiveVoiceRooms(); // لیست اتاق‌ها را هم به‌روز می‌کند
            }
        }

        private System.Collections.IEnumerator RefreshActiveRoomPlayerCount()
        {
            while (true)
            {
                yield return new WaitForSeconds(2f); // هر ۲ ثانیه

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

        // ==========================================
        // نمایش پنل خرید اشتراک
        // ==========================================
        private void ShowPremiumPanel()
        {
            if (premiumPurchasePanel != null)
            {
                premiumPurchasePanel.SetActive(true);
            }
            else
            {
                PrintLogToUI("Premium Panel is not assigned in the inspector!");
            }
        }
    }
}