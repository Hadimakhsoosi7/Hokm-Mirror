using UnityEngine;

namespace Tetra.Voice
{
    /// <summary>
    /// Per-player voice data, read from the room the native LiveKit plugin keeps in Bridge.room.
    /// The plugin's C# API has no speaker or per-player mute, but these Java methods are public.
    /// Outside an Android build nobody is speaking and muting does nothing.
    /// </summary>
    public static class VoiceParticipants
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private const string BridgeClass = "dev.saeed.livekit.unityplugin.Bridge";
        private static bool warned;

        private static AndroidJavaObject GetRoom()
        {
            if (VoiceChatManager.Instance?.IsManagedRoom == true)
            {
                using (var managed = new AndroidJavaClass(VoiceChatManager.ManagedAndroidClass))
                    return managed.CallStatic<AndroidJavaObject>("getRoom");
            }

            using (var bridge = new AndroidJavaClass(BridgeClass))
            {
                return bridge.GetStatic<AndroidJavaObject>("room");
            }
        }

        private static AndroidJavaObject FindParticipant(AndroidJavaObject room, string identity)
        {
            return identity == null
                ? room.Call<AndroidJavaObject>("getLocalParticipant")
                : room.Call<AndroidJavaObject>("getParticipantByIdentity", identity);
        }

        private static void WarnOnce(System.Exception error)
        {
            if (warned) return;
            warned = true;
            GameLog.LogWarning("[Voice] Reading the native room failed: " + error.Message);
        }
#endif

        /// <param name="identity">The player's voice identity; null is the local player.</param>
        public static bool IsSpeaking(string identity)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaObject room = GetRoom())
                {
                    if (room == null) return false;

                    using (AndroidJavaObject participant = FindParticipant(room, identity))
                    {
                        return participant != null && participant.Call<bool>("isSpeaking");
                    }
                }
            }
            catch (AndroidJavaException error)
            {
                WarnOnce(error);
            }
#endif
            return false;
        }

        /// <summary>False when the player is not in the voice room. The level is 0 while they are silent.</summary>
        public static bool TryGetLevel(string identity, out float level)
        {
            level = 0f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(identity)) return false;
            try
            {
                using (AndroidJavaObject room = GetRoom())
                using (AndroidJavaObject participant = room == null ? null : FindParticipant(room, identity))
                {
                    if (participant == null) return false;
                    if (participant.Call<bool>("isSpeaking"))
                        level = Mathf.Clamp(participant.Call<float>("getAudioLevel"), 0.01f, 1f);
                    return true;
                }
            }
            catch (AndroidJavaException error)
            {
                WarnOnce(error);
            }
#endif
            return false;
        }

        /// <summary>Starts or stops receiving one remote player's audio on this device only.</summary>
        public static void SetListening(string identity, bool listening)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(identity)) return;

            try
            {
                using (AndroidJavaObject room = GetRoom())
                {
                    if (room == null) return;

                    using (AndroidJavaObject participant = FindParticipant(room, identity))
                    {
                        if (participant == null) return;

                        using (AndroidJavaObject publications = participant.Call<AndroidJavaObject>("getTrackPublications"))
                        using (AndroidJavaObject values = publications.Call<AndroidJavaObject>("values"))
                        using (AndroidJavaObject iterator = values.Call<AndroidJavaObject>("iterator"))
                        {
                            while (iterator.Call<bool>("hasNext"))
                            {
                                using (AndroidJavaObject publication = iterator.Call<AndroidJavaObject>("next"))
                                {
                                    publication.Call("setSubscribed", listening);
                                }
                            }
                        }
                    }
                }
            }
            catch (AndroidJavaException error)
            {
                WarnOnce(error);
            }
#endif
        }

        public static void SetPlaybackVolume(string identity, float volume)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(identity)) return;
            try
            {
                using (var room = GetRoom())
                using (var participant = room == null ? null : FindParticipant(room, identity))
                using (var publications = participant?.Call<AndroidJavaObject>("getTrackPublications"))
                using (var values = publications?.Call<AndroidJavaObject>("values"))
                using (var iterator = values?.Call<AndroidJavaObject>("iterator"))
                {
                    if (iterator == null) return;
                    while (iterator.Call<bool>("hasNext"))
                    {
                        using (var publication = iterator.Call<AndroidJavaObject>("next"))
                        using (var track = publication.Call<AndroidJavaObject>("getTrack"))
                        {
                            // Social room tokens only allow microphone audio publications.
                            track?.Call("setVolume", (double)Mathf.Clamp01(volume));
                        }
                    }
                }
            }
            catch (AndroidJavaException error)
            {
                WarnOnce(error);
            }
#endif
        }
    }
}
