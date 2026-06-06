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

        [Header("Debugger")]
        [SerializeField] private TextMeshProUGUI txtDebugLog;

        [Header("Animations")]
        [SerializeField] private AutoPanelAnimator panelAnimator;

        [Header("Admin Tools")]
        [SerializeField] private Button btnNukeRooms;

        private const string ENTITY_GROUP = "GameSetup";
        private const string ENTITY_NAME = "LiveKit";

        private List<VoiceRoomItem> _spawnedItems = new List<VoiceRoomItem>();

        private void Awake()
        {
            if (btnOpen != null) btnOpen.onClick.AddListener(OpenMenu);
            if (btnClose != null) btnClose.onClick.AddListener(CloseMenu);
            if (btnCreateVoiceChat != null) btnCreateVoiceChat.onClick.AddListener(OnCreateRoomClicked);
            if (btnNukeRooms != null) btnNukeRooms.onClick.AddListener(OnNukeRoomsClicked);

            if (txtDebugLog != null) txtDebugLog.text = "Voice Lobby Ready...\n";
        }

        private void OnDestroy()
        {
            if (btnOpen != null) btnOpen.onClick.RemoveListener(OpenMenu);
            if (btnClose != null) btnClose.onClick.RemoveListener(CloseMenu);
            if (btnCreateVoiceChat != null) btnCreateVoiceChat.onClick.RemoveListener(OnCreateRoomClicked);
            if (btnNukeRooms != null) btnNukeRooms.onClick.RemoveListener(OnNukeRoomsClicked);

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnSystemLog -= PrintLogToUI;
        }
        private void OnNukeRoomsClicked()
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null)
            {
                PrintLogToUI("Entity LiveKit not found for Nuke!");
                return;
            }

            // دکمه رو موقتاً غیرفعال می‌کنیم تا اسپم نشه
            btnNukeRooms.interactable = false;
            PrintLogToUI("Sending Nuke request to server...");

            entity.RPC("NukeAllRooms", (RPCCallBack cb) =>
            {
                btnNukeRooms.interactable = true;

                if (cb.Success)
                {
                    PrintLogToUI("All ghost rooms successfully destroyed!");
                    // بعد از موفقیت، لیست روم‌ها رو دوباره می‌گیریم تا UI خالی بشه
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

            FetchActiveVoiceRooms();
        }

        private void CloseMenu()
        {
            if (VoiceChatManager.Instance.CurrentState == VoiceConnectionState.Connected)
            {
                VoiceChatManager.Instance.Disconnect();
            }

            VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
            VoiceChatManager.OnSystemLog -= PrintLogToUI;

            ClearList();

            if (panelAnimator != null)
                panelAnimator.ClosePanel();
            else if (voicePanel != null)
                voicePanel.SetActive(false);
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

        private bool CheckAndRequestMicrophone()
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                PrintLogToUI("Requesting Mic Permission...");
                Permission.RequestUserPermission(Permission.Microphone);
                return false;
            }
#endif
            return true;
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

                    VoiceRoomItem newItem = Instantiate(roomItemPrefab, contentContainer);
                    bool isConnectedToThisRoom = isConnectedToAnyRoom && (roomId == currentRoomId);

                    newItem.Setup(roomId, creatorName, currentPlayers, maxPlayers, isConnectedToAnyRoom, isConnectedToThisRoom, OnJoinRoomClicked, OnLeaveRoomClicked);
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
            if (!CheckAndRequestMicrophone())
            {
                PrintLogToUI("Please allow Microphone access and click again.");
                return;
            }

            VoiceChatManager.Instance.ConnectToRoom(roomId);
        }

        private void OnLeaveRoomClicked(string roomId)
        {
            VoiceChatManager.Instance.Disconnect();
        }

        private void OnCreateRoomClicked()
        {
            if (!CheckAndRequestMicrophone())
            {
                PrintLogToUI("Please allow Microphone access and click again.");
                return;
            }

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

                    // این همون خطایی است که در سرور پرتاب کردیم وقتی کاربر یک روم فعال داره
                    if (cb.Error.Contains("دارید"))
                    {
                        PrintLogToUI("You already have an active room!");
                    }
                }
            });
        }

        private void HandleVoiceStateChanged(VoiceConnectionState state)
        {
            if (voicePanel != null && voicePanel.activeInHierarchy)
            {
                FetchActiveVoiceRooms();
            }
        }
    }
}