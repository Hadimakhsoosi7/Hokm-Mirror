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
        private bool cancellingLegacyConnection;
        private const float ConnectionTimeout = 20f;
        private const float DisconnectionTimeout = 5f;
        private float operationDeadline;
        private float? volumeBeforeVoice;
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
        /// <summary>A friendly table is open: every other voice room stays closed until the player leaves it.</summary>
        internal bool IsFriendlyMode { get; private set; }
        internal bool CanConnectToRoom => !IsFriendlyMode && IsIdle;
        private bool IsIdle => !isConnectionInProgress && !cancellingLegacyConnection &&
            !cancellingManagedConnection &&
            (CurrentState == VoiceConnectionState.Disconnected || CurrentState == VoiceConnectionState.Error);

        internal static bool IsClanRoomId(string roomId) =>
            roomId != null && roomId.StartsWith("clan_voice_", StringComparison.OrdinalIgnoreCase);

        private static bool IsLobbyRoomId(string roomId) =>
            IsClanRoomId(roomId) || (roomId != null && roomId.StartsWith("Room_", StringComparison.Ordinal));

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

        private string friendlyRoom;
        private float nextFriendlyAttempt;
        private int friendlyRequest;
        internal bool HasFriendlyRoom => friendlyRoom != null;
        internal bool InFriendlyVoice => friendlyRoom != null && CurrentRoomName == friendlyRoom &&
            CurrentState == VoiceConnectionState.Connected && !cancellingManagedConnection;

        internal void SetFriendlyMode(bool active)
        {
            IsFriendlyMode = active;
            if (!active) SetFriendlyRoom(null);
            else if (!IsIdle && CurrentRoomName != friendlyRoom) Disconnect();
        }

        internal static bool HasMicrophonePermission =>
#if UNITY_ANDROID && !UNITY_EDITOR
            UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#else
            true;
#endif

        internal void SetFriendlyRoom(string room)
        {
            if (string.IsNullOrEmpty(room) || !room.StartsWith("friendly_", StringComparison.Ordinal)) room = null;
            if (friendlyRoom == room) return;
            friendlyRequest++;
            if (friendlyRoom != null && CurrentRoomName == friendlyRoom)
            {
                if (!IsMuted) SetManagedMicrophone(false, null);
                Disconnect();
                IsGameplayVoice = false;
            }
            friendlyRoom = room;
            nextFriendlyAttempt = 0;
            TryFriendlyVoice();
        }

        private void TryFriendlyVoice()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (friendlyRoom == null || !IsIdle || Time.realtimeSinceStartup < nextFriendlyAttempt ||
                !TetraServer.IsOnline || !HasMicrophonePermission) return;

            nextFriendlyAttempt = Time.realtimeSinceStartup + 10f;
            int request = ++friendlyRequest;
            string room = friendlyRoom;
            TryVoiceOperation("Requesting friendly voice", () =>
            {
                var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                if (entity == null) return;
                entity.RPC("GetToken", (RPCCallBack cb) =>
                {
                    if (this == null || request != friendlyRequest || !IsIdle || !cb.Success) return;
                    var address = entity.properties.FirstOrDefault(p => p.name == "serverAddress");
                    if (address != null) ConnectManagedRoom(room, address.AsString, cb.Value);
                }, room);
            });
#endif
        }

        private void Update()
        {
            TryFriendlyVoice();
            if (operationDeadline <= 0f || Time.realtimeSinceStartup < operationDeadline) return;

            operationDeadline = 0f;
            if (cancellingLegacyConnection || cancellingManagedConnection)
            {
                managedConnectionRequest++;
                HandleLiveKitDisconnected();
            }
            else if (isConnectionInProgress)
            {
                bool wasConnectingToLiveKit = CurrentState == VoiceConnectionState.ConnectingToLiveKit;
                Disconnect();
                if (wasConnectingToLiveKit && CurrentState != VoiceConnectionState.Disconnected)
                    LogToUI("Voice connection timed out. Closing the connection.");
                else
                    ReportError("Voice connection timed out.");
            }
        }

        private void OnLegacyConnected()
        {
            if (serverManagedRoom) return;
            if (cancellingLegacyConnection)
            {
                DisconnectLegacyNative();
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
            if (cancellingLegacyConnection) HandleLiveKitDisconnected();
            else if (CurrentState == VoiceConnectionState.ConnectingToLiveKit ||
                     CurrentState == VoiceConnectionState.Connected)
                HandleLiveKitError(reason);
        }

        public void ConnectToRoom(string roomName)
        {
#if !UNITY_ANDROID || UNITY_EDITOR
            LogToUI("[Warning] Editor Mode: Native LiveKit won't execute.");
            return;
#endif
            if (string.IsNullOrWhiteSpace(roomName)) return;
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
            operationDeadline = Time.realtimeSinceStartup + ConnectionTimeout;
            SetState(VoiceConnectionState.ConnectingToTetra);

            LogToUI("Requesting voice token.");
            if (CurrentState == VoiceConnectionState.ConnectingToTetra &&
                !TryVoiceOperation("Requesting voice token", () => RequestTokenFromTetra(roomName)))
                ReportError("Unable to request a voice token.");
        }

        public bool ConnectManagedRoom(string roomName, string serverUrl, string token)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool available = roomName == friendlyRoom ? IsIdle : CanConnectToRoom;
            if (!available || string.IsNullOrWhiteSpace(roomName) ||
                string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(token)) return false;

            serverManagedRoom = true;
            cancellingManagedConnection = false;
            isConnectionInProgress = true;
            IsGameplayVoice = roomName == friendlyRoom;
            IsMuted = true;
            CurrentRoomName = roomName;
            LastRoomName = roomName;
            try
            {
                int request = ++managedConnectionRequest;
                operationDeadline = Time.realtimeSinceStartup + ConnectionTimeout;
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
            if (CurrentState == VoiceConnectionState.Disconnected ||
                cancellingLegacyConnection || cancellingManagedConnection) return;

            LogToUI("Disconnecting from LiveKit...");

            if (serverManagedRoom)
            {
                cancellingManagedConnection = true;
                operationDeadline = Time.realtimeSinceStartup + DisconnectionTimeout;
                DisconnectManagedNative();
                if (CurrentState == VoiceConnectionState.Error) HandleLiveKitDisconnected();
                return;
            }

            legacyConnectionRequest++;
            bool hasNativeConnection = CurrentState == VoiceConnectionState.Connected ||
                CurrentState == VoiceConnectionState.ConnectingToLiveKit;
            cancellingLegacyConnection = true;
            LeaveVoiceRoom(CurrentRoomName);
            if (hasNativeConnection)
            {
                operationDeadline = Time.realtimeSinceStartup + DisconnectionTimeout;
                DisconnectLegacyNative();
            }
            else
            {
                HandleLiveKitDisconnected();
            }
        }

        private void DisconnectLegacyNative()
        {
            if (!TryVoiceOperation("Disconnecting LiveKit", devsaeed.livekit.LiveKit.Disconnect))
                HandleLiveKitDisconnected();
        }

        private void HandleLiveKitDisconnected()
        {
            if (!serverManagedRoom && !cancellingLegacyConnection) ReleaseLobbyRoom(CurrentRoomName);
            operationDeadline = 0f;
            isConnectionInProgress = false;
            cancellingLegacyConnection = false;
            cancellingManagedConnection = false;
            managedMicRequest++;
            if (friendlyRoom != null && CurrentRoomName == friendlyRoom) IsGameplayVoice = false;
            CurrentRoomName = string.Empty;
            IsMuted = true;
            RestoreGameVolume();
            LogToUI("Disconnected from Voice Server.");
            SetState(VoiceConnectionState.Disconnected);
        }

        public void ToggleMicrophone(bool mute)
        {
            if (CurrentState != VoiceConnectionState.Connected) return;
            if (serverManagedRoom)
            {
                SetManagedMicrophone(!mute, null);
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!mute && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                return;
#endif
            if (!TryVoiceOperation("Changing LiveKit microphone", () => devsaeed.livekit.LiveKit.SetMicEnable(!mute)))
            {
                Disconnect();
                return;
            }
            IsMuted = mute;
            LogToUI($"Microphone Muted: {IsMuted}");
            Notify(OnMicrophoneMuted, IsMuted);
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
                Notify(OnMicrophoneMuted, true);
            }

            try
            {
                using (var microphone = new AndroidJavaClass(ManagedAndroidClass))
                {
                    microphone.CallStatic("setEnabled", enabled, new ManagedMicCallback((success, reason) =>
                    {
                        if (this == null || request != managedMicRequest ||
                            CurrentState != VoiceConnectionState.Connected) return;

                        if (!enabled && !success)
                        {
                            // Never leave an unconfirmed live microphone behind a muted UI.
                            Disconnect();
                            completed?.Invoke(false, reason);
                            return;
                        }

                        bool muted = !enabled || !success;
                        if (muted != IsMuted)
                        {
                            IsMuted = muted;
                            Notify(OnMicrophoneMuted, IsMuted);
                        }
                        completed?.Invoke(success, reason);
                    }));
                }
            }
            catch (Exception error)
            {
                GameLog.LogWarning("[Voice] Managed microphone: " + error.Message);
                if (!enabled) Disconnect();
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
            catch (Exception error)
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
                TryVoiceOperation("Managed voice callback", callback);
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
                    if (cb.Success && CurrentRoomName != roomName) ReleaseLobbyRoom(roomName);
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
                if (string.IsNullOrWhiteSpace(token))
                {
                    ReportError("The voice server returned an empty token.");
                    return;
                }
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

                if (!string.IsNullOrEmpty(CurrentRoomName) && !IsLobbyRoomId(CurrentRoomName))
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

            operationDeadline = 0f;
            isConnectionInProgress = false;
            if (!IsGameplayVoice)
            {
                volumeBeforeVoice = AudioListener.volume;
                AudioListener.volume = 0f;
            }

            LogToUI("Connected to voice room.");
            SetState(VoiceConnectionState.Connected);
            if (!serverManagedRoom && CurrentState == VoiceConnectionState.Connected && !cancellingLegacyConnection)
            {
                ToggleMicrophone(false);
                if (CurrentState != VoiceConnectionState.Connected || cancellingLegacyConnection) return;
                if (IsLobbyRoomId(CurrentRoomName))
                {
                    string roomId = CurrentRoomName;
                    int request = legacyConnectionRequest;
                    if (!TryVoiceOperation("Confirming voice room membership", () =>
                    {
                        var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                        if (entity == null)
                        {
                            Disconnect();
                            return;
                        }
                        entity.RPC("JoinVoiceRoom", (RPCCallBack cb) =>
                        {
                            if (!cb.Success && request == legacyConnectionRequest &&
                                CurrentState == VoiceConnectionState.Connected && CurrentRoomName == roomId)
                                Disconnect();
                        }, roomId);
                    }))
                        Disconnect();
                }
            }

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

        private double voiceStartedAt = -1;
        private string analyticsScope;

        private void SetState(VoiceConnectionState newState)
        {
            if (newState != CurrentState)
            {
                if (newState == VoiceConnectionState.Connected && voiceStartedAt < 0)
                {
                    voiceStartedAt = UnityEngine.Time.realtimeSinceStartupAsDouble;
                    // CurrentState still describes the previous state during this transition.
                    analyticsScope = friendlyRoom != null && CurrentRoomName == friendlyRoom && !cancellingManagedConnection ? "friendly" : IsClanRoomId(CurrentRoomName) ? "clan" :
                        IsLobbyRoomId(CurrentRoomName) ? "lobby" : "match";
                    AnalyticsManager.Track("voice_connected", new { schema_v = 2, scope = analyticsScope, origin = "unknown" });
                }
                else if (newState == VoiceConnectionState.Error || newState == VoiceConnectionState.Disconnected)
                {
                    if (voiceStartedAt >= 0)
                    {
                        AnalyticsManager.Track("voice_session", new { schema_v = 2, scope = analyticsScope, action = "leave",
                            duration = AnalyticsManager.DurationBand(UnityEngine.Time.realtimeSinceStartupAsDouble - voiceStartedAt) });
                        voiceStartedAt = -1;
                    }
                    else if (newState == VoiceConnectionState.Error)
                        AnalyticsManager.Track("voice_session", new { schema_v = 2, scope = "other", action = "join_failed", reason = "unknown" });
                }
            }
            CurrentState = newState;
            Notify(OnStateChanged, CurrentState);
        }

        private void ReportError(string errorMsg)
        {
            if (!serverManagedRoom && IsLobbyRoomId(CurrentRoomName))
            {
                ReleaseLobbyRoom(CurrentRoomName);
                CurrentRoomName = string.Empty;
            }
            operationDeadline = 0f;
            isConnectionInProgress = false;
            RestoreGameVolume();
            LogToUI($"[ERROR] {errorMsg}");
            SetState(VoiceConnectionState.Error);
            Notify(OnVoiceError, errorMsg);
        }

        private void LogToUI(string msg)
        {
            GameLog.Log(msg);
            Notify(OnSystemLog, msg);
        }

        private void RestoreGameVolume()
        {
            if (!volumeBeforeVoice.HasValue) return;
            AudioListener.volume = volumeBeforeVoice.Value;
            volumeBeforeVoice = null;
        }

        private static bool TryVoiceOperation(string operation, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception error)
            {
                GameLog.LogWarning($"[Voice] {operation}: {error.GetType().Name}");
                return false;
            }
        }

        private static void Notify<T>(Action<T> listeners, T value)
        {
            if (listeners == null) return;
            foreach (Action<T> listener in listeners.GetInvocationList())
                TryVoiceOperation("Voice event handler", () => listener(value));
        }

        private static void ReleaseLobbyRoom(string roomId)
        {
            if (IsLobbyRoomId(roomId)) LeaveVoiceRoom(roomId);
        }

        private static void LeaveVoiceRoom(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return;
            TryVoiceOperation("Leaving voice room", () =>
            {
                var entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
                entity?.RPC("LeaveVoiceRoom", null, roomId);
            });
        }

        public void ForceHardReset()
        {
            if (friendlyRoom != null)
            {
                friendlyRoom = null;
                friendlyRequest++;
                IsGameplayVoice = false;
            }
            LogToUI("Forcing Hard Reset on Voice Manager...");
            isConnectionInProgress = false; 
            legacyConnectionRequest++;
            cancellingLegacyConnection = false;

            if (!serverManagedRoom) LeaveVoiceRoom(LastRoomName);
            operationDeadline = 0f;

            CurrentRoomName = string.Empty;
            LastRoomName = string.Empty; 
            cancellingManagedConnection = false;
            managedMicRequest++;
            managedConnectionRequest++;
            RestoreGameVolume();
            SetState(VoiceConnectionState.Disconnected);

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
