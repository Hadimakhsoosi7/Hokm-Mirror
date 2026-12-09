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
        private bool serverManagedRoom;
        private bool cancellingManagedConnection;
        private int managedMicRequest;
        private int managedConnectionRequest;
        private int legacyConnectionRequest;
        private bool cancellingClanConnection;
        internal const string ManagedAndroidClass = "com.avringames.hokm.voice.VoiceRoomMicrophone";
        internal bool IsManagedRoom => serverManagedRoom;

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
        internal bool CanConnectToRoom => !isConnectionInProgress && !cancellingClanConnection &&
            (CurrentState == VoiceConnectionState.Disconnected || CurrentState == VoiceConnectionState.Error);

        internal static bool IsClanRoomId(string roomId) =>
            roomId != null && roomId.StartsWith("clan_voice_", StringComparison.OrdinalIgnoreCase);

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
            devsaeed.livekit.LiveKit.OnConnected += OnLegacyConnected;
            devsaeed.livekit.LiveKit.OnDisconnected += OnLegacyDisconnected;
            devsaeed.livekit.LiveKit.onConnectionFailed += OnLegacyConnectionFailed;
        }

        private void OnDisable()
        {
            devsaeed.livekit.LiveKit.OnConnected -= OnLegacyConnected;
            devsaeed.livekit.LiveKit.OnDisconnected -= OnLegacyDisconnected;
            devsaeed.livekit.LiveKit.onConnectionFailed -= OnLegacyConnectionFailed;
        }

        private void OnLegacyConnected()
        {
            if (serverManagedRoom) return;
            if (cancellingClanConnection)
            {
                devsaeed.livekit.LiveKit.Disconnect();
                return;
            }
            if (CurrentState == VoiceConnectionState.ConnectingToLiveKit) HandleLiveKitConnected();
        }

        private void OnLegacyDisconnected()
        {
            if (!serverManagedRoom) HandleLiveKitDisconnected();
        }

        private void OnLegacyConnectionFailed(string reason)
        {
            if (serverManagedRoom) return;
            if (cancellingClanConnection) HandleLiveKitDisconnected();
            else HandleLiveKitError(reason);
        }

        public void ConnectToRoom(string roomName)
        {
#if !UNITY_ANDROID || UNITY_EDITOR
            LogToUI("[Warning] Editor Mode: Native LiveKit won't execute.");
            return;
#endif
            if (!CanConnectToRoom)
            {
                LogToUI("Connection already in progress or already connected.");
                return;
            }

            isConnectionInProgress = true;
            serverManagedRoom = false;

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

        public bool ConnectManagedRoom(string roomName, string serverUrl, string token)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!CanConnectToRoom) return false;

            serverManagedRoom = true;
            cancellingManagedConnection = false;
            isConnectionInProgress = true;
            IsGameplayVoice = false;
            IsMuted = true;
            CurrentRoomName = roomName;
            LastRoomName = roomName;
            try
            {
                int request = ++managedConnectionRequest;
                devsaeed.core.MainThreadDispatcher.Init();
                SetState(VoiceConnectionState.ConnectingToLiveKit);
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var managedRoom = new AndroidJavaClass(ManagedAndroidClass))
                {
                    managedRoom.CallStatic("connect", activity, serverUrl, token, new ManagedConnectionCallback(
                        () => OnManagedCallback(request, HandleLiveKitConnected),
                        () => OnManagedCallback(request, HandleLiveKitDisconnected),
                        reason => OnManagedCallback(request, () => HandleLiveKitError(reason))));
                }
                return true;
            }
            catch (Exception ex)
            {
                ReportError(ex.Message);
                return false;
            }
#else
            return false;
#endif
        }

        public void Disconnect()
        {
            if (CurrentState == VoiceConnectionState.Disconnected) return;

            LogToUI("Disconnecting from LiveKit...");

            if (serverManagedRoom)
            {
                cancellingManagedConnection = true;
                DisconnectManagedNative();
                if (CurrentState == VoiceConnectionState.Error) HandleLiveKitDisconnected();
                return;
            }

            legacyConnectionRequest++;
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity != null && !string.IsNullOrEmpty(CurrentRoomName))
            {
                entity.RPC("LeaveVoiceRoom", (RPCCallBack cb) =>
                {
                    if (cb.Success) LogToUI("Server notified: left voice room.");
                }, CurrentRoomName);
            }

            if (CurrentState == VoiceConnectionState.Connected ||
                (IsClanRoomId(CurrentRoomName) && CurrentState == VoiceConnectionState.ConnectingToLiveKit))
            {
                cancellingClanConnection = IsClanRoomId(CurrentRoomName);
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
            ReleaseClanRoom(CurrentRoomName);
            isConnectionInProgress = false;
            cancellingClanConnection = false;
            cancellingManagedConnection = false;
            managedMicRequest++;
            CurrentRoomName = string.Empty; 
            LogToUI("Disconnected from Voice Server.");
            SetState(VoiceConnectionState.Disconnected); 

            AudioListener.volume = 1f;
        }

        public void ToggleMicrophone(bool mute)
        {
            if (CurrentState != VoiceConnectionState.Connected) return;
            if (serverManagedRoom)
            {
                SetManagedMicrophone(!mute, null);
                return;
            }

            IsMuted = mute;
            LogToUI($"Microphone Muted: {IsMuted}");
            devsaeed.livekit.LiveKit.SetMicEnable(!IsMuted);
            OnMicrophoneMuted?.Invoke(IsMuted);
        }

        public void SetManagedMicrophone(bool enabled, Action<bool, string> completed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!serverManagedRoom || CurrentState != VoiceConnectionState.Connected)
            {
                completed?.Invoke(false, "disconnected");
                return;
            }

            int request = ++managedMicRequest;
            if (!enabled)
            {
                IsMuted = true;
                OnMicrophoneMuted?.Invoke(true);
            }

            try
            {
                using (var microphone = new AndroidJavaClass(ManagedAndroidClass))
                {
                    microphone.CallStatic("setEnabled", enabled, new ManagedMicCallback((success, reason) =>
                    {
                        if (this == null || request != managedMicRequest ||
                            CurrentState != VoiceConnectionState.Connected) return;

                        bool muted = !enabled || !success;
                        if (muted != IsMuted)
                        {
                            IsMuted = muted;
                            OnMicrophoneMuted?.Invoke(IsMuted);
                        }
                        completed?.Invoke(success, reason);
                    }));
                }
            }
            catch (AndroidJavaException error)
            {
                GameLog.LogWarning("[Voice] Managed microphone: " + error.Message);
                completed?.Invoke(false, "android_bridge");
            }
#else
            completed?.Invoke(false, "unsupported_platform");
#endif
        }

        private void DisconnectManagedNative()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var managedRoom = new AndroidJavaClass(ManagedAndroidClass))
                    managedRoom.CallStatic("disconnect");
            }
            catch (AndroidJavaException error)
            {
                GameLog.LogWarning("[Voice] Managed disconnect: " + error.Message);
                if (CurrentState != VoiceConnectionState.Disconnected) HandleLiveKitDisconnected();
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void OnManagedCallback(int request, Action callback)
        {
            if (this != null && serverManagedRoom && request == managedConnectionRequest &&
                CurrentState != VoiceConnectionState.Disconnected)
                callback();
        }

        private sealed class ManagedConnectionCallback : AndroidJavaProxy
        {
            private readonly Action connected, disconnected;
            private readonly Action<string> failed;

            public ManagedConnectionCallback(Action connected, Action disconnected, Action<string> failed)
                : base(ManagedAndroidClass + "$ConnectionCallback")
            {
                this.connected = connected;
                this.disconnected = disconnected;
                this.failed = failed;
            }

            [UnityEngine.Scripting.Preserve]
            public void onConnected() => devsaeed.core.MainThreadDispatcher.Enqueue(connected);

            [UnityEngine.Scripting.Preserve]
            public void onDisconnected() => devsaeed.core.MainThreadDispatcher.Enqueue(disconnected);

            [UnityEngine.Scripting.Preserve]
            public void onFailed(string reason) => devsaeed.core.MainThreadDispatcher.Enqueue(() => failed(reason));
        }

        private sealed class ManagedMicCallback : AndroidJavaProxy
        {
            private readonly Action<bool, string> completed;

            public ManagedMicCallback(Action<bool, string> completed)
                : base(ManagedAndroidClass + "$Callback")
            {
                this.completed = completed;
            }

            [UnityEngine.Scripting.Preserve]
            public void onComplete(bool success, string reason)
            {
                devsaeed.core.MainThreadDispatcher.Enqueue(() => completed(success, reason));
            }
        }
#endif

        private void RequestTokenFromTetra(string roomName)
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            if (entity == null)
            {
                ReportError("Entity LiveKit not found!");
                return;
            }

            int request = ++legacyConnectionRequest;
            entity.RPC("GetToken", (RPCCallBack cb) =>
            {
                if (request != legacyConnectionRequest || CurrentState != VoiceConnectionState.ConnectingToTetra)
                {
                    if (cb.Success && CurrentRoomName != roomName) ReleaseClanRoom(roomName);
                    return;
                }
                OnTokenReceived(cb);
            }, roomName);
        }

        private void OnTokenReceived(RPCCallBack cb)
        {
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

                if (!string.IsNullOrEmpty(CurrentRoomName) && !IsClanRoomId(CurrentRoomName))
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
            if (cancellingManagedConnection)
            {
                DisconnectManagedNative();
                return;
            }

            isConnectionInProgress = false;

            LogToUI("Connected to voice room.");
            SetState(VoiceConnectionState.Connected);
            if (!serverManagedRoom) ToggleMicrophone(false);

            if (!IsGameplayVoice) AudioListener.volume = 0f;
        }

        private void HandleLiveKitError(string errorMsg)
        {
            if (cancellingManagedConnection)
            {
                HandleLiveKitDisconnected();
                return;
            }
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
            if (IsClanRoomId(CurrentRoomName))
            {
                ReleaseClanRoom(CurrentRoomName);
                CurrentRoomName = string.Empty;
            }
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

        private static void ReleaseClanRoom(string roomId)
        {
            if (!IsClanRoomId(roomId)) return;
            var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            entity?.RPC("LeaveVoiceRoom", null, roomId);
        }

        public void ForceHardReset()
        {
            LogToUI("Forcing Hard Reset on Voice Manager...");
            isConnectionInProgress = false; 
            legacyConnectionRequest++;
            cancellingClanConnection = false;

            Entity entity = serverManagedRoom ? null : TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

            if (entity != null && !string.IsNullOrEmpty(LastRoomName))
            {
                entity.RPC("LeaveVoiceRoom", null, LastRoomName);
            }

            CurrentRoomName = string.Empty;
            LastRoomName = string.Empty; 
            cancellingManagedConnection = false;
            managedMicRequest++;
            managedConnectionRequest++;
            SetState(VoiceConnectionState.Disconnected);

            AudioListener.volume = 1f;

            try
            {
                if (serverManagedRoom) DisconnectManagedNative();
                else devsaeed.livekit.LiveKit.Disconnect();
            }
            catch (Exception ex)
            {
                LogToUI($"LiveKit Force Disconnect Warning: {ex.Message}");
            }
        }
    }
}
