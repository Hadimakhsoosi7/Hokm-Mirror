using devsaeed.livekit;
using System;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;
using System.Linq;

namespace Tetra.Voice
{
    public class VoiceChatManager : MonoBehaviour
    {
        public string LastRoomName { get; private set; }
        private bool isConnectionInProgress = false;

        public static VoiceChatManager Instance { get; private set; }

        private const string ENTITY_GROUP = "GameSetup";
        private const string ENTITY_NAME = "LiveKit";

        public static event Action<VoiceConnectionState> OnStateChanged;
        public static event Action<bool> OnMicrophoneMuted;
        public static event Action<string> OnVoiceError;
        public static event Action<string> OnSystemLog;

        public VoiceConnectionState CurrentState { get; private set; } = VoiceConnectionState.Disconnected;
        public bool IsMuted { get; private set; } = true;
        public string CurrentRoomName { get; private set; }

        /// <summary>Voice during a match: it has no paywall and must not silence the game's sounds.</summary>
        public bool IsGameplayVoice { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            devsaeed.livekit.LiveKit.OnConnected += HandleLiveKitConnected;
            devsaeed.livekit.LiveKit.OnDisconnected += HandleLiveKitDisconnected;
            devsaeed.livekit.LiveKit.onConnectionFailed += HandleLiveKitError;
        }

        private void OnDisable()
        {
            devsaeed.livekit.LiveKit.OnConnected -= HandleLiveKitConnected;
            devsaeed.livekit.LiveKit.OnDisconnected -= HandleLiveKitDisconnected;
            devsaeed.livekit.LiveKit.onConnectionFailed -= HandleLiveKitError;
        }

        public void ConnectToRoom(string roomName)
        {
#if !UNITY_ANDROID || UNITY_EDITOR
            LogToUI("[Warning] Editor Mode: Native LiveKit won't execute.");
            return;
#endif
            if (isConnectionInProgress || CurrentState == VoiceConnectionState.Connected || CurrentState == VoiceConnectionState.ConnectingToTetra)
            {
                LogToUI("Connection already in progress or already connected.");
                return;
            }

            isConnectionInProgress = true;

            if (!TetraServer.IsOnline)
            {
                isConnectionInProgress = false;
                ReportError("Tetra Server is Offline!");
                return;
            }

            CurrentRoomName = roomName;
            LastRoomName = roomName;
            SetState(VoiceConnectionState.ConnectingToTetra);

            LogToUI("Requesting voice token.");
            RequestTokenFromTetra(roomName);
        }

        public void Disconnect()
        {
            if (CurrentState == VoiceConnectionState.Disconnected) return;

            LogToUI("Disconnecting from LiveKit...");

            // اول به سرور تترا خبر میدیم که خارج شدیم
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity != null && !string.IsNullOrEmpty(CurrentRoomName))
            {
                entity.RPC("LeaveVoiceRoom", (RPCCallBack cb) =>
                {
                    if (cb.Success) LogToUI("Server notified: left voice room.");
                }, CurrentRoomName);
            }

            if (CurrentState == VoiceConnectionState.Connected)
            {
                devsaeed.livekit.LiveKit.Disconnect();
            }
            else
            {
                isConnectionInProgress = false;
                CurrentRoomName = string.Empty;
                SetState(VoiceConnectionState.Disconnected);
            }
        }

        private void HandleLiveKitDisconnected()
        {
            isConnectionInProgress = false;
            CurrentRoomName = string.Empty; 
            LogToUI("Disconnected from Voice Server.");
            SetState(VoiceConnectionState.Disconnected); 

            AudioListener.volume = 1f;
        }

        public void ToggleMicrophone(bool mute)
        {
            if (CurrentState != VoiceConnectionState.Connected) return;
            IsMuted = mute;
            LogToUI($"Microphone Muted: {IsMuted}");
            devsaeed.livekit.LiveKit.SetMicEnable(!IsMuted);
            OnMicrophoneMuted?.Invoke(IsMuted);
        }

        private void RequestTokenFromTetra(string roomName)
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null)
            {
                ReportError("Entity LiveKit not found!");
                return;
            }

            // [اصلاح مهم]: الان مستقیماً یک string (roomName) می‌فرستیم تا با کد سرور مطابقت داشته باشد
            entity.RPC("GetToken", OnTokenReceived, roomName);
        }

        private void OnTokenReceived(RPCCallBack cb)
        {
            if (CurrentState == VoiceConnectionState.Disconnected)
            {
                LogToUI("Token received, but connection was already cancelled.");
                isConnectionInProgress = false;
                return;
            }

            if (!cb.Success)
            {
                ReportError($"Tetra RPC Failed: {cb.Error}");
                isConnectionInProgress = false;
                return;
            }

            try
            {
                string token = cb.Value;
                LogToUI("Token received from Tetra.");

                Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                var serverProperty = entity.properties.FirstOrDefault(p => p.name == "serverAddress");
                string dynamicServerUrl = serverProperty != null ? serverProperty.AsString : null;

                if (string.IsNullOrEmpty(dynamicServerUrl))
                {
                    ReportError("LiveKit Server URL is missing in Tetra!");
                    isConnectionInProgress = false;
                    return;
                }

                ConnectToLiveKitNative(dynamicServerUrl, token);

                if (!string.IsNullOrEmpty(CurrentRoomName))
                {
                    entity?.RPC("JoinVoiceRoom", (RPCCallBack joinCb) =>
                    {
                        if (!joinCb.Success)
                            LogToUI($"JoinVoiceRoom failed: {joinCb.Error}");
                        else
                            LogToUI("Server notified: joined voice room.");
                    }, CurrentRoomName);
                }
            }
            catch (Exception ex)
            {
                ReportError($"Token Parsing Error: {ex.Message}");
            }
        }

        private void ConnectToLiveKitNative(string serverUrl, string token)
        {
            SetState(VoiceConnectionState.ConnectingToLiveKit);
            LogToUI("Connecting to voice server.");
            devsaeed.livekit.LiveKit.Connect(serverUrl, token);
        }

        private void HandleLiveKitConnected()
        {
            isConnectionInProgress = false;

            LogToUI("Connected to voice room.");
            SetState(VoiceConnectionState.Connected);
            ToggleMicrophone(false);

            if (!IsGameplayVoice) AudioListener.volume = 0f;
        }

        private void HandleLiveKitError(string errorMsg)
        {
            ReportError($"SDK Error: {errorMsg}");
            isConnectionInProgress = false;
        }

        private void SetState(VoiceConnectionState newState)
        {
            CurrentState = newState;
            OnStateChanged?.Invoke(CurrentState);
        }

        private void ReportError(string errorMsg)
        {
            isConnectionInProgress = false;
            LogToUI($"[ERROR] {errorMsg}");
            SetState(VoiceConnectionState.Error);
            OnVoiceError?.Invoke(errorMsg);
        }

        private void LogToUI(string msg)
        {
            GameLog.Log(msg);
            OnSystemLog?.Invoke(msg);
        }

        public void ForceHardReset()
        {
            LogToUI("Forcing Hard Reset on Voice Manager...");

            isConnectionInProgress = false; 

            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

            if (entity != null && !string.IsNullOrEmpty(LastRoomName))
            {
                entity.RPC("LeaveVoiceRoom", null, LastRoomName);
            }

            CurrentRoomName = string.Empty;
            LastRoomName = string.Empty; 
            SetState(VoiceConnectionState.Disconnected);

            AudioListener.volume = 1f;

            try
            {
                devsaeed.livekit.LiveKit.Disconnect();
            }
            catch (Exception ex)
            {
                LogToUI($"LiveKit Force Disconnect Warning: {ex.Message}");
            }
        }
    }
}
