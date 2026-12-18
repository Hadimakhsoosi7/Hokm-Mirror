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

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(ToggleMic);
        Refresh();
    }

    private void OnEnable() => Refresh();
    private void OnDisable() => pending = false;
    private void Update() => Refresh();

    private void Refresh()
    {
        var voice = VoiceChatManager.Instance;
        bool connected = voice != null && voice.InFriendlyVoice;
        if (!connected) pending = false;
        button.image.enabled = connected;
        button.interactable = connected && !pending;
        if (connected) button.image.sprite = voice.IsMuted ? micOff : micOn;
    }

    private void ToggleMic()
    {
        var voice = VoiceChatManager.Instance;
        if (pending || voice == null || !voice.InFriendlyVoice) return;
        bool enable = voice.IsMuted;
        string room = voice.CurrentRoomName;
        pending = true;

        void ChangeMic()
        {
            if (this == null || !isActiveAndEnabled || !pending || voice == null ||
                !voice.InFriendlyVoice || voice.CurrentRoomName != room) return;
            voice.SetManagedMicrophone(enable, (_, _) =>
            {
                if (this != null) pending = false;
            });
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (enable && !Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => ChangeMic();
            callbacks.PermissionDenied += _ => pending = false;
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
            return;
        }
#endif
        ChangeMic();
    }
}
