using System;
using UnityEngine;
namespace devsaeed.livekit
{
    public static class LiveKit
    {
        private const string JAVA_CLASS = "dev.saeed.livekit.unityplugin.Bridge";

        public static event Action OnConnected;
        public static event Action<Room> connectedToRoom;
        public static event Action OnDisconnected;
        public static event Action<string> onConnectionFailed;
        public static event Action<Participant> onParticipantConnected;
        public static event Action<Participant> onParticipantDisconnected;
        static bool isInit = false;

        private static void Init()
        {
            if (isInit)
                return;
            core.MainThreadDispatcher.Init();
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass toastHelper = new AndroidJavaClass(JAVA_CLASS))
            {
                var callback = new EventCallbackHandler();
                callback.onEventData += onEventData;
                toastHelper.CallStatic("init", activity, callback);//, new EventCallback()
            }
#endif
            isInit = true;
        }

        public static void Connect(string serverUrl, string token)
        {
            Init();
#if UNITY_ANDROID  && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);

            using (AndroidJavaClass bridge = new AndroidJavaClass(JAVA_CLASS))
            {
                bridge.CallStatic("joinRoom", serverUrl, token);
            }
#endif
        }
        /*
        public static void Toast(string text)
        {
            Init();
            using (AndroidJavaClass bridge = new AndroidJavaClass(JAVA_CLASS))
            {
                bridge.CallStatic("toast", text);
            }
        }
        */
        public static void Disconnect()
        {
#if UNITY_ANDROID  && !UNITY_EDITOR
            using (AndroidJavaClass bridge = new AndroidJavaClass(JAVA_CLASS))
            {
                bridge.CallStatic("disconnect");
            }
#endif

        }
        public static void SetMicEnable(bool state)
        {
#if UNITY_ANDROID  && !UNITY_EDITOR

            using (AndroidJavaClass bridge = new AndroidJavaClass(JAVA_CLASS))
            {
                bridge.CallStatic("setMicEnabled", state);
            }
#endif

        }
        public static void SetSpeakerEnable(bool state)
        {
#if UNITY_ANDROID  && !UNITY_EDITOR

            using (AndroidJavaClass bridge = new AndroidJavaClass(JAVA_CLASS))
            {
                bridge.CallStatic("setSpeakerEnabled", state);
            }
#endif

        }

        private static void onEventData(string type, string payload)
        {
            core.MainThreadDispatcher.Enqueue(() =>
            {
                OnEventData(type, payload);
            });

        }
        private static void OnEventData(string type, string payload)
        {
            Debug.Log("onEventData " + type + " payload " + payload);
            switch (type)
            {
                case "onConnected":
                    OnConnected?.Invoke();
                    break;
                case "onDisconnected":
                    OnDisconnected?.Invoke();
                    break;
                case "connectedToRoom":
                    {
                        Room room = new Room();
                        room.roomId = "";
                        connectedToRoom?.Invoke(room);
                        break;
                    }
                case "onConnectionFailed":
                    {
                        onConnectionFailed?.Invoke(payload);
                        break;
                    }
                case "onParticipantConnected":
                    {
                        Participant participant = new Participant();
                        onParticipantConnected?.Invoke(participant);
                        break;
                    }
                case "onParticipantDisconnected":
                    {
                        Participant participant = new Participant();
                        onParticipantDisconnected?.Invoke(participant);
                        break;
                    }
                default:
                    Debug.Log("Unknown event type: " + type);
                    break;
            }
        }
    }
}