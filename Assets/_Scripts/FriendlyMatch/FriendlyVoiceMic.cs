using Tetra.Voice;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

[RequireComponent(typeof(Button))]
public sealed class FriendlyVoiceMic : MonoBehaviour
{
    [SerializeField] private Sprite micOn;
    [SerializeField] private Sprite micOff;
    private Button button;
    private bool pending;
    private bool changingMic;
    private bool askedAtStart;

    // A tap before the connection is ready turns the microphone on once connected, but not much later.
    private const float EnableWaitSeconds = 20f;
    private float enableUntil;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(ToggleMic);
        Refresh();
    }

    private void OnEnable() => Refresh();

    private void OnDisable()
    {
        pending = changingMic = false;
        enableUntil = 0f;
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        var voice = VoiceChatManager.Instance;
        // Visible before the connection too: a player without microphone permission joins from here.
        bool available = voice != null && voice.HasFriendlyRoom;
        bool connected = available && voice.InFriendlyVoice;
        // A lost connection never answers a microphone change.
        if (!connected) changingMic = false;
        if (!available) enableUntil = 0f;
        button.image.enabled = available;
        button.interactable = available && !pending && !changingMic;
        if (!available) return;

        button.image.sprite = connected && !voice.IsMuted ? micOn : micOff;
        if (!askedAtStart)
        {
            askedAtStart = true;
            AskAtStart();
        }
        else if (connected && !pending && enableUntil > 0f)
        {
            bool enable = Time.realtimeSinceStartup < enableUntil && voice.IsMuted;
            enableUntil = 0f;
            if (enable) SetMic(voice, true);
        }
    }

    private void AskAtStart()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // Android stops showing the dialog after two refusals. Keep the second one for the player's own tap.
        if (!VoiceChatManager.HasMicrophonePermission &&
            !Permission.ShouldShowRequestPermissionRationale(Permission.Microphone))
            RequestPermission(false);
#endif
    }

    private void ToggleMic()
    {
        var voice = VoiceChatManager.Instance;
        if (pending || changingMic || voice == null || !voice.HasFriendlyRoom) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!VoiceChatManager.HasMicrophonePermission)
        {
            RequestPermission(true);
            return;
        }
#endif
        if (voice.InFriendlyVoice) SetMic(voice, voice.IsMuted);
        else enableUntil = Time.realtimeSinceStartup + EnableWaitSeconds;
    }

    private void SetMic(VoiceChatManager voice, bool enable)
    {
        changingMic = true;
        voice.SetManagedMicrophone(enable, (_, _) =>
        {
            if (this != null) changingMic = false;
        });
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // VoiceChatManager joins the room by itself once the permission is granted.
    private void RequestPermission(bool fromTap)
    {
        pending = true;
        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ =>
        {
            if (this == null) return;
            pending = false;
            if (fromTap) enableUntil = Time.realtimeSinceStartup + EnableWaitSeconds;
        };
        callbacks.PermissionDenied += _ =>
        {
            if (this == null) return;
            pending = false;
            if (!fromTap) return;
            var ui = FindAnyObjectByType<HokmUIManager>();
            if (ui != null) ui.ShowToastMessage("مجوز میکروفون داده نشد");
        };
        callbacks.PermissionRequestDismissed += _ =>
        {
            if (this != null) pending = false;
        };
        Permission.RequestUserPermission(Permission.Microphone, callbacks);
    }
#endif
}
